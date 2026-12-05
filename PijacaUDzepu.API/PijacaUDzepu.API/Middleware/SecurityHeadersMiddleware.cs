namespace PijacaUDzepu.API.Middleware;

// Bezbednosna zaglavlja na svakom odgovoru (agenti SW10): pregledač ne pogađa tip sadržaja, sajt ne može da se
// uokviri na tuđoj strani (clickjacking), adresa strane ne curi drugim sajtovima, a CSP dozvoljava skripte samo sa
// našeg domena (XSS preko ubačenog <script> ne može da se izvrši). Slike mogu sa https (Wikimedia, Unsplash, R2,
// pločice mape), stilovi inline (Ionic i Angular ih ubacuju). HSTS samo van Development-a (Render je uvek https).
public class SecurityHeadersMiddleware
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https:; " +
        "font-src 'self' data:; connect-src 'self'; manifest-src 'self'; object-src 'none'; base-uri 'self'; " +
        "form-action 'self'; frame-ancestors 'none'";

    private readonly RequestDelegate _next;
    private readonly bool _hsts;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment env)
    {
        _next = next;
        _hsts = !env.IsDevelopment();
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=()";
            h["Content-Security-Policy"] = ContentSecurityPolicy;
            if (_hsts) h["Strict-Transport-Security"] = "max-age=31536000";
            return Task.CompletedTask;
        });
        return _next(context);
    }
}
