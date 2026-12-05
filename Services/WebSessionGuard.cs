using System.Collections.Concurrent;
using System.Security.Claims;

namespace DocuSearch.Services;

/// <summary>
/// Bloquea la salida accidental de /web hacia el panel principal mientras la sesión
/// siga en modo Buscador Web. Se limpia al cerrar sesión.
/// </summary>
public sealed class WebSessionGuard
{
    private static readonly TimeSpan Duration = TimeSpan.FromHours(8);
    private readonly ConcurrentDictionary<string, DateTimeOffset> active = new(StringComparer.Ordinal);

    public void Enter(ClaimsPrincipal principal)
    {
        if (UserId(principal) is { } id) active[id] = DateTimeOffset.UtcNow;
    }

    public bool IsBound(ClaimsPrincipal principal) =>
        UserId(principal) is { } id && active.TryGetValue(id, out var at) && DateTimeOffset.UtcNow - at < Duration;

    public void Exit(ClaimsPrincipal principal)
    {
        if (UserId(principal) is { } id) active.TryRemove(id, out _);
    }

    private static string? UserId(ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}
