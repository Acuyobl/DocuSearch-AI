using System.Data.Common;
using DocuSearch.Data;
using DocuSearch.Models;
using Microsoft.EntityFrameworkCore;

namespace DocuSearch.Services;

/// <summary>
/// Interruptor de OpenCode administrado en caliente desde Administración · Motores IA.
/// El valor se guarda en dbo.AppSettings y cada cambio queda en la bitácora.
/// </summary>
public sealed class EngineSwitches(IServiceScopeFactory scopes, ILogger<EngineSwitches> logger)
{
    private async Task<AppDbContext> OpenAsync(AsyncServiceScope scope, CancellationToken cancellationToken) =>
        await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync(cancellationToken);

    public const string OpenCodeKey = "engines.opencode.enabled";

    private readonly SemaphoreSlim gate = new(1, 1);
    private volatile bool openCodeEnabled = true;
    private volatile bool loaded;

    /// <summary>OpenCode está activado (por defecto, se mantiene el comportamiento actual).</summary>
    public bool OpenCodeEnabled => openCodeEnabled;

    public event Action? Changed;

    public async Task EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (loaded) return;
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (loaded) return;
            await using var scope = scopes.CreateAsyncScope();
            await using var db = await OpenAsync(scope, cancellationToken);
            var row = await db.AppSettings.AsNoTracking()
                .FirstOrDefaultAsync(setting => setting.Key == OpenCodeKey, cancellationToken);
            openCodeEnabled = row is null || !string.Equals(row.Value, "false", StringComparison.OrdinalIgnoreCase);
            loaded = true;
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            logger.LogWarning("No se pudo leer el interruptor de OpenCode ({Error}); queda activado.", ex.GetType().Name);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SetOpenCodeAsync(bool enabled, AppUser actor, CancellationToken cancellationToken = default)
    {
        if (!Permissions.CanAdmin(actor))
            throw new UnauthorizedAccessException("Solo la administración general puede activar o desactivar OpenCode.");

        await using var scope = scopes.CreateAsyncScope();
        await using var db = await OpenAsync(scope, cancellationToken);
        var row = await db.AppSettings.FirstOrDefaultAsync(setting => setting.Key == OpenCodeKey, cancellationToken);
        if (row is null)
        {
            row = new AppSetting { Key = OpenCodeKey };
            db.AppSettings.Add(row);
        }
        row.Value = enabled ? "true" : "false";
        row.UpdatedUtc = DateTimeOffset.UtcNow;
        row.UpdatedBy = actor.Email;
        db.Audit.Add(new AuditEvent
        {
            UserName = actor.Name,
            UserRole = actor.Role,
            Action = "CONFIG",
            DocumentCode = "SYSTEM",
            Details = $"Motor OpenCode {(enabled ? "activado" : "desactivado")} desde Administración."
        });
        await db.SaveChangesAsync(cancellationToken);
        openCodeEnabled = enabled;
        loaded = true;
        logger.LogInformation("OpenCode {State} por {User}.", enabled ? "activado" : "desactivado", actor.Email);
        Changed?.Invoke();
    }
}
