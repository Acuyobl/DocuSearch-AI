using DocuSearch.Data;
using DocuSearch.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocuSearch.Services;

/// <summary>
/// Anti-replay TOTP y bloqueo por cuenta guardados en SQL Server, compartidos por todas las
/// instancias. Cada operación es una única sentencia atómica: dos instancias que reciben el mismo
/// código a la vez no pueden aceptarlo ambas, y los fallos concurrentes no se pierden.
/// </summary>
/// <remarks>
/// Antes vivían en <c>IMemoryCache</c>: con dos instancias el mismo código valía una vez en cada
/// una y el bloqueo se contaba por separado. El rate limit por IP de <c>/account/login</c> sigue
/// siendo por instancia.
/// </remarks>
public sealed class LoginThrottle(IDbContextFactory<AppDbContext> factory, IOptions<AuthOptions> options)
{
    private const int MaxKeyLength = 254;

    private static string? Key(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var key = email.Trim().ToLowerInvariant();
        return key.Length <= MaxKeyLength ? key : key[..MaxKeyLength];
    }

    private int MaxFailures => Math.Max(1, options.Value.MaxFailedAttempts);
    private TimeSpan Lockout => TimeSpan.FromMinutes(Math.Max(1, options.Value.LockoutMinutes));
    // Los fallos se cuentan dentro de una ventana que se renueva con cada fallo (como la caché anterior).
    private TimeSpan FailureWindow => Lockout + TimeSpan.FromMinutes(1);
    // Un paso TOTP deja de ser aceptable tras la ventana de tolerancia; basta recordarlo ese tiempo.
    private TimeSpan ReplayMemory => TimeSpan.FromSeconds(Totp.PeriodSeconds * (Math.Clamp(options.Value.TotpWindow, 0, 3) + 2));

    /// <summary>Fin del bloqueo si la cuenta está bloqueada ahora; null si no.</summary>
    public async Task<DateTimeOffset?> LockedUntilAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (Key(email) is not { } key) return null;
        var now = DateTimeOffset.UtcNow;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var until = await db.AuthThrottles.AsNoTracking().Where(row => row.Email == key)
            .Select(row => row.LockedUntilUtc).SingleOrDefaultAsync(cancellationToken);
        return until > now ? until : null;
    }

    public async Task RegisterFailureAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (Key(email) is not { } key) return;
        var now = DateTimeOffset.UtcNow;
        var window = now + FailureWindow;
        DateTimeOffset? lockedUntil = now + Lockout;
        var max = MaxFailures;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        // Los correos inventados también crean filas: se purgan las caducadas en cada fallo.
        await db.AuthThrottles.Where(row => row.ExpiresUtc < now).ExecuteDeleteAsync(cancellationToken);
        await EnsureRowAsync(db, key, window, cancellationToken);
        // En un UPDATE todas las expresiones leen los valores anteriores de la fila: el contador nuevo
        // se calcula igual en Failures y en LockedUntilUtc.
        await db.AuthThrottles.Where(row => row.Email == key).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.LockedUntilUtc, row =>
                (row.FailureWindowUntilUtc > now ? row.Failures + 1 : 1) >= max ? lockedUntil : row.LockedUntilUtc)
            .SetProperty(row => row.Failures, row => row.FailureWindowUntilUtc > now ? row.Failures + 1 : 1)
            .SetProperty(row => row.FailureWindowUntilUtc, window)
            .SetProperty(row => row.ExpiresUtc, row => row.ExpiresUtc > window ? row.ExpiresUtc : window), cancellationToken);
    }

    public async Task ResetAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (Key(email) is not { } key) return;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.AuthThrottles.Where(row => row.Email == key).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.Failures, 0)
            .SetProperty(row => row.LockedUntilUtc, (DateTimeOffset?)null), cancellationToken);
    }

    /// <summary>
    /// Marca <paramref name="step"/> como usado si es posterior al último aceptado. Devuelve false si
    /// ese paso (o uno posterior) ya se usó, en esta instancia o en cualquier otra.
    /// </summary>
    public async Task<bool> TryUseTotpStepAsync(string email, long step, CancellationToken cancellationToken = default)
    {
        if (Key(email) is not { } key) return false;
        var expires = DateTimeOffset.UtcNow + ReplayMemory;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await EnsureRowAsync(db, key, expires, cancellationToken);
        var updated = await db.AuthThrottles.Where(row => row.Email == key && row.LastTotpStep < step)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.LastTotpStep, step)
                .SetProperty(row => row.ExpiresUtc, row => row.ExpiresUtc > expires ? row.ExpiresUtc : expires), cancellationToken);
        return updated == 1;
    }

    /// <summary>Crea la fila del correo si no existe, en una sola sentencia con bloqueo de rango.</summary>
    private static async Task EnsureRowAsync(AppDbContext db, string key, DateTimeOffset expires, CancellationToken cancellationToken)
    {
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO dbo.AuthThrottles (Email, LastTotpStep, Failures, FailureWindowUntilUtc, LockedUntilUtc, ExpiresUtc)
                SELECT {key}, 0, 0, {DateTimeOffset.MinValue}, NULL, {expires}
                WHERE NOT EXISTS (SELECT 1 FROM dbo.AuthThrottles WITH (UPDLOCK, HOLDLOCK) WHERE Email = {key});
                """, cancellationToken);
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // Otra instancia la creó en el mismo instante: la fila ya existe, que es lo que se buscaba.
        }
    }
}
