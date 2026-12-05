using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Helpers;
using PijacaUDzepu.API.Models;
using PijacaUDzepu.API.Services;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? config.GetConnectionString("DefaultConnection");

        var dataSourceBuilder = new Npgsql.NpgsqlDataSourceBuilder(connectionString);
        dataSourceBuilder.EnableDynamicJson();
        // Pod opterećenjem (SO7): najviše 40 veza ka bazi (mali Render server i Neon), čekanje na slobodnu vezu 10 s
        // umesto 15, pa zahtev brže dobije grešku nego da visi. Vrednosti iz DATABASE_URL imaju prednost.
        var csb = dataSourceBuilder.ConnectionStringBuilder;
        if (!(connectionString ?? "").Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase)
            && !(connectionString ?? "").Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
            csb.MaxPoolSize = 40;
        if (!(connectionString ?? "").Contains("Timeout", StringComparison.OrdinalIgnoreCase))
            csb.Timeout = 10;
        var dataSource = dataSourceBuilder.Build();

        // Upit duži od 30 s se prekida (ne drži vezu iz pool-a)
        services.AddDbContext<DataContext>(options =>
            options.UseNpgsql(dataSource, o => o.CommandTimeout(30)));

        services.AddScoped<ITokenService, TokenService>();
        services.AddMemoryCache();
        services.AddSingleton<LoginThrottle>();
        services.AddSingleton<TokenRevocation>();
        // Red za e-mail: jedan radnik, ograničenje po primaocu (EmailQueue, agenti SO4)
        services.AddSingleton<EmailQueue>();
        services.AddHostedService<EmailQueueWorker>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMarketService, MarketService>();
        services.AddScoped<IStallService, StallService>();
        services.AddScoped<IVendorService, VendorService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddHttpContextAccessor();
        services.AddScoped<FrontendUrlResolver>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<ICourierService, CourierService>();
        services.AddScoped<IPushService, PushService>();
        services.AddScoped<ISupportService, SupportService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddHostedService<OrderWatchdog>();
        // Održavanje baze: čišćenje, anonimizacija i arhiva starih porudžbina (DataRetentionService), jednom dnevno
        services.AddScoped<IDataRetentionService, DataRetentionService>();
        services.AddHostedService<DataRetentionWorker>();
        // Arhiva porudžbina samo uz privatni R2 bucket (R2__ArchiveBucket); bez njega stare porudžbine ostaju u bazi
        if (R2ArchiveStorage.IsConfigured(config))
            services.AddSingleton<IArchiveStorage, R2ArchiveStorage>();
        // Slike u Cloudflare R2 kad su podešene R2__* env varijable, inače na lokalnom disku
        if (R2ImageStorage.IsConfigured(config))
            services.AddSingleton<IImageStorage, R2ImageStorage>();
        else
            services.AddSingleton<IImageStorage, LocalImageStorage>();
        // Enumi kao stringovi i u SignalR porukama, kao u REST API-ju (inače klijent dobija brojeve)
        // Poruke klijenta su male (pretplata na kod za praćenje): 8 KB je dovoljno, a ograničava zloupotrebu (SO8)
        services.AddSignalR(o => o.MaximumReceiveMessageSize = 8 * 1024).AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

        return services;
    }

    public static IServiceCollection AddIdentityServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddIdentityCore<User>(opt =>
        {
            opt.Password.RequiredLength = 8;
            opt.Password.RequireNonAlphanumeric = false;
            opt.Password.RequireDigit = false;
            opt.Password.RequireUppercase = false;
            opt.Password.RequireLowercase = true;
            opt.User.RequireUniqueEmail = false;
            // Posle 10 pogrešnih lozinki nalog je zaključan 15 minuta (zaštita od pogađanja)
            opt.Lockout.MaxFailedAccessAttempts = 10;
            opt.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            opt.Lockout.AllowedForNewUsers = true;
        })
        .AddErrorDescriber<SerbianIdentityErrorDescriber>()
        .AddPasswordValidator<CommonPasswordValidator>()
        .AddRoles<Role>()
        .AddRoleManager<RoleManager<Role>>()
        .AddSignInManager<SignInManager<User>>()
        .AddEntityFrameworkStores<DataContext>()
        .AddDefaultTokenProviders();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("TOKEN_KEY") ?? config["TokenKey"]!)),
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    },
                    // Token važi samo dok je nalog aktivan, nezaključan i sa istom lozinkom (SecurityStamp)
                    OnTokenValidated = async context =>
                    {
                        var revocation = context.HttpContext.RequestServices.GetRequiredService<TokenRevocation>();
                        var db = context.HttpContext.RequestServices.GetRequiredService<DataContext>();
                        if (context.Principal == null || !await revocation.IsValid(context.Principal, db))
                            context.Fail("Token više ne važi.");
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy("RequireSuperAdmin", policy => policy.RequireRole("SuperAdmin"))
            .AddPolicy("RequireVendorAdmin", policy => policy.RequireRole("VendorAdmin", "SuperAdmin"))
            .AddPolicy("RequireCustomer", policy => policy.RequireRole("Customer", "SuperAdmin"))
            .AddPolicy("RequireCourier", policy => policy.RequireRole("Courier", "SuperAdmin"));

        return services;
    }
}
