using System.Threading.RateLimiting;
using Microsoft.Extensions.FileProviders;
using PijacaUDzepu.API.DataAccess.SeedData;
using PijacaUDzepu.API.Extensions;
using PijacaUDzepu.API.Helpers;
using PijacaUDzepu.API.Controllers;
using PijacaUDzepu.API.Hubs;
using PijacaUDzepu.API.Middleware;

var builder = WebApplication.CreateBuilder(args);
Features.Load(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            // Pri prijemu samo nazivi ("Courier"), ne brojevi (npr. 7); pri slanju bez pucanja (vidi NamedEnumConverter)
            new NamedEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Neispravan unos (validacioni atributi): uz standardne greške i "message" na jeziku korisnika,
        // kada je poruka naša (npr. dužina lozinke) - klijent prikazuje err.error.message
        options.InvalidModelStateResponseFactory = context =>
        {
            var problem = new Microsoft.AspNetCore.Mvc.ValidationProblemDetails(context.ModelState);
            // I pojedinačne greške po polju na jeziku korisnika; tekst okvira (engleski) zamenjuje opšta poruka (DQ15)
            foreach (var key in problem.Errors.Keys.ToList())
                problem.Errors[key] = problem.Errors[key].Select(m => L.Has(m) ? L.T(m) : L.T("Proverite unete podatke.")).Distinct().ToArray();
            // Klijent prikazuje "message": poznata poruka na jeziku korisnika, inače opšta (nikad engleski tekst okvira)
            var known = context.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(L.Has);
            problem.Extensions["message"] = L.T(known ?? "Proverite unete podatke.");
            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(problem);
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Unesite JWT token"
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddIdentityServices(builder.Configuration);

// Lokalni klijenti i Render rade paralelno; AllowedOrigins (zarezima odvojeno) dodaje još adresa
var allowedOrigins = FrontendUrlResolver.KnownUrls(builder.Configuration)
    .Concat(builder.Configuration["AllowedOrigins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? Array.Empty<string>())
    .ToArray();

// Capacitor mobilna aplikacija (Android: https://localhost, iOS: capacitor://localhost)
allowedOrigins = allowedOrigins
    .Concat(new[] { "https://localhost", "capacitor://localhost" })
    .Distinct()
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// Zaštita forme za podršku od spama: najviše 5 pitanja na 10 minuta po IP adresi.
// Iza Render proxy-ja prava adresa je u X-Forwarded-For.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, token) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new { message = L.T("Previše pokušaja. Sačekajte malo pa pokušajte ponovo.") }, token));
    options.AddPolicy(SupportController.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(RequestIp.Of(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(10)
        }));
    // Prijava, registracija i zaboravljena lozinka: najviše 10 pokušaja u minuti po IP adresi
    options.AddPolicy(AuthController.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(RequestIp.Of(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1)
        }));
});

// Praćenje grešaka (Sentry): uključuje se samo kada je SENTRY_DSN podešen
var sentryDsn = Environment.GetEnvironmentVariable("SENTRY_DSN");
if (!string.IsNullOrWhiteSpace(sentryDsn))
{
    builder.WebHost.UseSentry(o =>
    {
        o.Dsn = sentryDsn;
        o.Environment = builder.Environment.EnvironmentName;
        o.SendDefaultPii = false;
        o.TracesSampleRate = 0;
    });
}

// Kompresija odgovora (Brotli, pa gzip): JS, CSS i JSON su na telefonu 3–5 puta manji.
// Najbrža Brotli stepen jer se sažima pri svakom zahtevu; text/event-stream (SignalR) nije na spisku, pa se ne baferuje.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    options.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes
        .Concat(new[] { "image/svg+xml", "application/manifest+json" });
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);

var app = builder.Build();

// Jezik poruka (L.T) iz Accept-Language; mora pre ExceptionMiddleware-a da bi važio i za njegovu poruku
app.Use((context, next) =>
{
    L.Lang = L.FromHeader(context.Request.Headers.AcceptLanguage);
    return next(context);
});
app.UseMiddleware<ExceptionMiddleware>();
app.UseResponseCompression();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("CorsPolicy");

// Privremena lozinka za web stranicu (SiteLock__User / SiteLock__Password); API i slike ostaju otvoreni
app.UseMiddleware<SiteLockMiddleware>();

app.UseDefaultFiles();
// Keširanje po vrsti fajla (Helpers/StaticCache): heširani fajlovi godinu dana, index.html uvek proveren
var clientFiles = new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = StaticCache.For(ctx.Context.Request.Path.Value ?? "")
};
app.UseStaticFiles(clientFiles);

var resourcesPath = Path.Combine(builder.Environment.WebRootPath, "Resources");
if (Directory.Exists(resourcesPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(resourcesPath),
        RequestPath = "/Resources",
        OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = StaticCache.Immutable
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHub<OrderHub>("/hubs/orders");
app.MapHub<TrackingHub>("/hubs/tracking");
// Nepostojeće API rute vraćaju 404, a ne index.html (inače klijent dobije HTML umesto JSON-a)
app.MapFallback("/api/{**path}", context =>
{
    context.Response.StatusCode = StatusCodes.Status404NotFound;
    return Task.CompletedTask;
});
app.MapFallbackToFile("index.html", clientFiles);

await Seed.SeedData(app.Services, app.Environment.IsDevelopment());

app.Run();

// Za integracione testove (WebApplicationFactory<Program>)
public partial class Program { }
