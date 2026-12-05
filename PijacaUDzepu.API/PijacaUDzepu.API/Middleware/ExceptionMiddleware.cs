using System.Net;
using System.Text.Json;
using PijacaUDzepu.API.Models.Errors;
using PijacaUDzepu.API.Helpers;

namespace PijacaUDzepu.API.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            // Prevelik ili neispravan zahtev (npr. telo preko 1 MB): 413/400 klijentu, bez prijave greške u Sentry (SO6)
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = L.T("Zahtev je prevelik ili neispravan.") }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            // Greška ovde ne stiže do Sentry middleware-a (već je obrađena), pa se šalje ručno; bez SENTRY_DSN ne radi ništa
            Sentry.SentrySdk.CaptureException(ex);

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

            var response = new ErrorResponse
            {
                Status = context.Response.StatusCode,
                Title = "Internal Server Error",
                Errors = _env.IsDevelopment()
                    ? new List<string> { ex.Message, ex.StackTrace ?? "" }
                    : new List<string> { L.T("Došlo je do greške. Pokušajte ponovo.") }
            };

            var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            await context.Response.WriteAsync(json);
        }
    }
}
