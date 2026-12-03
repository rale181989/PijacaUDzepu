using System.Security.Cryptography;
using System.Text;

namespace PijacaUDzepu.API.Middleware;

// Privremena zaštita web stranice dok aplikacija nije u produkciji: pregledač traži korisničko ime i lozinku
// (HTTP Basic Auth, standardni prozor pregledača). Uključuje se samo kada su na serveru podešeni
// SiteLock__User i SiteLock__Password (Render → Environment); bez njih stranica je otvorena kao i ranije.
// API (/api), SignalR (/hubs) i slike (/Resources) ostaju otvoreni: Android aplikacija ima svoj ekran i ne zna za
// ovu lozinku, a pristup podacima i dalje čuva prijava u aplikaciji (JWT).
public class SiteLockMiddleware
{
    private static readonly string[] OpenPaths = { "/api", "/hubs", "/Resources" };

    private readonly RequestDelegate _next;
    private readonly byte[]? _expected;

    public SiteLockMiddleware(RequestDelegate next, IConfiguration config)
    {
        _next = next;
        var user = config["SiteLock:User"];
        var password = config["SiteLock:Password"];
        if (!string.IsNullOrEmpty(user) && !string.IsNullOrEmpty(password))
            _expected = Encoding.UTF8.GetBytes($"{user}:{password}");
    }

    public bool Enabled => _expected != null;

    public async Task InvokeAsync(HttpContext context)
    {
        if (_expected == null || IsOpen(context.Request.Path) || HasValidCredentials(context.Request))
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Basic realm=\"Pijaca u Dzepu\", charset=\"UTF-8\"";
        await context.Response.WriteAsync("Pristup je privremeno zaključan.");
    }

    private static bool IsOpen(PathString path) =>
        OpenPaths.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

    private bool HasValidCredentials(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase)) return false;
        byte[] given;
        try { given = Convert.FromBase64String(header["Basic ".Length..].Trim()); }
        catch (FormatException) { return false; }
        return CryptographicOperations.FixedTimeEquals(given, _expected);
    }
}
