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
        var dataSource = dataSourceBuilder.Build();

        services.AddDbContext<DataContext>(options =>
            options.UseNpgsql(dataSource));

        services.AddScoped<ITokenService, TokenService>();
        services.AddMemoryCache();
        services.AddSingleton<LoginThrottle>();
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
        services.AddSignalR().AddJsonProtocol(options =>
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
