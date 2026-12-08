using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace DocuSearch.Services;

/// <summary>Ejecuta un worker de LangChain/ (opencode_worker.py, langgraph_worker.py) con una petición JSON.</summary>
public interface IPythonWorker
{
    /// <param name="request">Petición; null pide la comprobación <c>--check</c> del script.</param>
    Task<string> RunAsync(string pythonExecutable, string scriptFile, int timeoutSeconds,
        object? request = null, CancellationToken cancellationToken = default);
}

/// <summary>Un proceso Python por petición: paga el arranque y las importaciones cada vez.</summary>
public sealed class ProcessPythonWorker : IPythonWorker
{
    public Task<string> RunAsync(string pythonExecutable, string scriptFile, int timeoutSeconds,
        object? request = null, CancellationToken cancellationToken = default) =>
        LangChainRunner.RunAsync(pythonExecutable, scriptFile, timeoutSeconds, request);
}

public sealed class PythonWorkerOptions
{
    /// <summary>Mantiene un worker Python residente (LangChain/worker_server.py) en lugar de un proceso por petición.</summary>
    public bool Resident { get; set; } = true;
    public int StartupTimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// Worker Python residente: arranca LangChain/worker_server.py la primera vez que se necesita,
/// en loopback, con puerto efímero y un token aleatorio por arranque, y lo reutiliza.
/// Si muere, se relanza en la siguiente petición. Si no puede arrancar (Python o dependencias
/// antiguas), cada petición vuelve al proceso aislado de siempre, así que nunca empeora.
/// Las comprobaciones <c>--check</c> siguen usando un proceso propio: validan el entorno real.
/// </summary>
public sealed class ResidentPythonWorker(IOptions<PythonWorkerOptions> options, ILogger<ResidentPythonWorker> logger)
    : IPythonWorker, IAsyncDisposable
{
    private const int MaxResponseChars = 100_000;
    private readonly ProcessPythonWorker fallback = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private Process? process;
    private HttpClient? client;
    private string? startedWith;

    /// <summary>Puerto del worker vivo, o null si no hay ninguno (diagnóstico y pruebas).</summary>
    public int? Port => client?.BaseAddress?.Port;

    public async Task<string> RunAsync(string pythonExecutable, string scriptFile, int timeoutSeconds,
        object? request = null, CancellationToken cancellationToken = default)
    {
        if (request is null || !options.Value.Resident)
            return await fallback.RunAsync(pythonExecutable, scriptFile, timeoutSeconds, request, cancellationToken);

        HttpClient http;
        try
        {
            http = await EnsureStartedAsync(pythonExecutable, scriptFile, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception
            or TimeoutException or JsonException)
        {
            logger.LogWarning("Worker Python residente no disponible ({Error}); se usa un proceso por petición.", ex.Message);
            return await fallback.RunAsync(pythonExecutable, scriptFile, timeoutSeconds, request, cancellationToken);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
            using var response = await http.PostAsync($"run/{Uri.EscapeDataString(scriptFile)}", content, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            if (body.Length > MaxResponseChars)
                throw new InvalidOperationException("LangChain superó el límite de tamaño de respuesta.");
            if (response.StatusCode == HttpStatusCode.OK) return body;
            var detail = ErrorDetail(body);
            throw new InvalidOperationException(response.StatusCode == HttpStatusCode.ServiceUnavailable
                ? $"LangChain no completó la consulta: {detail} Ejecuta LangChain\\setup.ps1."
                : $"LangChain no completó la consulta ({detail}). Comprueba Python, las dependencias y el servidor OpenCode.");
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException($"LangChain superó el tiempo de espera de {timeoutSeconds} segundos. No se utilizó ningún proveedor remoto.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or ObjectDisposedException)
        {
            // El worker murió durante la petición: se descarta y la siguiente lo relanza.
            // No se reintenta aquí, porque la llamada al modelo pudo llegar a cobrarse.
            // Solo se detiene si sigue siendo el mismo: otra petición pudo relanzarlo ya.
            await StopAsync(http);
            throw new InvalidOperationException("El worker Python residente se detuvo durante la consulta. Vuelve a intentarlo.", ex);
        }
    }

    private async Task<HttpClient> EnsureStartedAsync(string pythonExecutable, string scriptFile, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (client is not null && process is { HasExited: false } && startedWith == pythonExecutable)
                return client;
            await StopCoreAsync();

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var start = LangChainRunner.CreateStartInfo(pythonExecutable, "worker_server.py", [scriptFile]);
            start.Environment["DOCUSEARCH_WORKER_TOKEN"] = token;
            var started = new Process { StartInfo = start, EnableRaisingEvents = true };
            if (!started.Start()) throw new InvalidOperationException("No se pudo iniciar el worker Python residente.");
            process = started;
            _ = DrainErrorsAsync(started);

            using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            startup.CancelAfter(TimeSpan.FromSeconds(options.Value.StartupTimeoutSeconds));
            string? line;
            try { line = await started.StandardOutput.ReadLineAsync(startup.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("El worker Python residente no anunció su puerto a tiempo.");
            }
            if (string.IsNullOrWhiteSpace(line))
                throw new InvalidOperationException("El worker Python residente terminó al arrancar.");
            using var announce = JsonDocument.Parse(line);
            var port = announce.RootElement.GetProperty("port").GetInt32();

            var http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}/"),
                Timeout = Timeout.InfiniteTimeSpan,
                MaxResponseContentBufferSize = MaxResponseChars * 4
            };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client = http;
            startedWith = pythonExecutable;
            logger.LogInformation("Worker Python residente escuchando en 127.0.0.1:{Port}.", port);
            return http;
        }
        catch
        {
            await StopCoreAsync();
            throw;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task DrainErrorsAsync(Process worker)
    {
        try
        {
            while (await worker.StandardError.ReadLineAsync() is { } line)
                if (line.Length > 0) logger.LogWarning("Worker Python: {Line}", line.Length > 500 ? line[..500] : line);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    private static string ErrorDetail(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.TryGetProperty("error", out var error) ? error.GetString() ?? "error" : "error";
        }
        catch (JsonException) { return "respuesta no válida"; }
    }

    private async Task StopAsync(HttpClient? onlyIf = null)
    {
        await gate.WaitAsync();
        try
        {
            if (onlyIf is null || ReferenceEquals(client, onlyIf)) await StopCoreAsync();
        }
        finally { gate.Release(); }
    }

    private Task StopCoreAsync()
    {
        client?.Dispose();
        client = null;
        startedWith = null;
        if (process is { } running)
        {
            try
            {
                // Cerrar stdin basta para que el worker termine; Kill cubre el caso de que esté colgado.
                running.StandardInput.Close();
                if (!running.WaitForExit(2000)) running.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { }
            running.Dispose();
            process = null;
        }
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        gate.Dispose();
    }
}
