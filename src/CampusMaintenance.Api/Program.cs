using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using CampusMaintenance.Api.BackgroundServices;
using CampusMaintenance.Api.Middlewares;
using CampusMaintenance.Api.Services;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Application.Services;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Infrastructure.Data;
using CampusMaintenance.Infrastructure.Hubs;
using CampusMaintenance.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var keysDirectory = Path.Combine(builder.Environment.ContentRootPath, ".aspnet-keys");
Directory.CreateDirectory(keysDirectory);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));

builder.Services.AddDbContext<CampusMaintenanceDbContext>((sp, options) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var rawDatabaseUrl = cfg["DATABASE_URL"];
    var configuredProvider = (cfg["DatabaseProvider"] ?? "Sqlite").Trim();
    if (!string.IsNullOrWhiteSpace(rawDatabaseUrl)
        && (rawDatabaseUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || rawDatabaseUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
    {
        configuredProvider = "PostgreSQL";
    }

    var connectionString = !string.IsNullOrWhiteSpace(rawDatabaseUrl)
        ? rawDatabaseUrl.Trim()
        : cfg.GetConnectionString("DefaultConnection") ?? "Data Source=campus_maintenance.db";

    if (configuredProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlite(connectionString);
    }
    else if (configuredProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        || configuredProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase)
        || configuredProvider.Equals("Npgsql", StringComparison.OrdinalIgnoreCase))
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        options.UseNpgsql(NormalizePostgresConnectionString(connectionString));
    }
    else
    {
        options.UseSqlServer(connectionString);
    }
});

builder.Services.AddScoped<ICampusMaintenanceDbContext>(sp => sp.GetRequiredService<CampusMaintenanceDbContext>());
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddSingleton<JwtRuntimeOptions>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient(MicrosoftSsoService.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.Configure<MicrosoftAuthOptions>(builder.Configuration.GetSection(MicrosoftAuthOptions.SectionName));
builder.Services.AddSingleton<IMicrosoftSsoService, MicrosoftSsoService>();
builder.Services.AddSingleton<RequestAttachmentStorage>();
builder.Services.AddSingleton<IMaintenanceEmailNotifier, EmailService>();
builder.Services.AddSingleton(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    return new LoginAttemptTracker(
        cfg.GetValue("Security:LoginFailureThreshold", 5),
        cfg.GetValue("Security:LoginAttemptWindowMinutes", 15),
        cfg.GetValue("Security:LoginLockoutMinutes", 15));
});

builder.Services.AddScoped<IEmergencyGuardrailService>(sp =>
{
    var db = sp.GetRequiredService<ICampusMaintenanceDbContext>();
    var hotline = sp.GetRequiredService<IConfiguration>()["EmergencyGuardrail:Hotline"] ?? string.Empty;
    return new EmergencyGuardrailService(db, hotline);
});
builder.Services.AddScoped<MaintenanceRequestService>();

builder.Services.AddSignalR(options => options.EnableDetailedErrors = builder.Environment.IsDevelopment())
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddScoped<INotificationDispatcher, SignalRNotificationDispatcher>();
builder.Services.AddHostedService<StaleResolvedReminderWorker>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtRuntimeOptions, IHostEnvironment>((options, jwtOptions, env) =>
    {
        options.RequireHttpsMetadata = !env.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwtOptions.CreateSigningKey(),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var accessToken = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    ctx.Token = accessToken;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SuperAdminOnly", p => p.RequireRole(UserRole.SuperAdmin.ToString()));
    options.AddPolicy("CoordinatorOrSuperAdmin", p => p.RequireRole(UserRole.Coordinator.ToString(), UserRole.SuperAdmin.ToString()));
    options.AddPolicy("TechnicianOrHigher", p => p.RequireRole(UserRole.Technician.ToString(), UserRole.Coordinator.ToString(), UserRole.SuperAdmin.ToString()));
    options.AddPolicy("StudentOnly", p => p.RequireRole(UserRole.Student.ToString()));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("ClientOrigins", policy =>
{
    if (allowedOrigins.Length > 0) policy.WithOrigins(allowedOrigins);
    else policy.WithOrigins("http://localhost:5080", "http://localhost:5000");
    policy.AllowAnyHeader().AllowAnyMethod().AllowCredentials();
}));

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseRouting();
app.UseCors("ClientOrigins");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseMiddleware<SecurityStampValidationMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHub<MaintenanceHub>("/hubs/maintenance").RequireAuthorization();
app.MapGet("/api/health", () => Results.Ok(new
{
    System = "ICTU Campus Maintenance Requests API",
    Version = "2.0.0",
    Status = "Healthy",
    Environment = app.Environment.EnvironmentName,
    Timestamp = DateTime.UtcNow
}));

if (builder.Configuration.GetValue("Database:InitializeOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CampusMaintenanceDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await db.Database.EnsureCreatedAsync();
    await DbInitializer.SeedAsync(db, hasher, builder.Configuration, logger);
}

app.Run();

static string NormalizePostgresConnectionString(string connectionString)
{
    if (!connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        && !connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        return connectionString;
    }

    var uri = new Uri(connectionString);
    var userInfo = uri.UserInfo.Split(':', 2);
    var username = Uri.UnescapeDataString(userInfo[0]);
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
    var database = uri.AbsolutePath.TrimStart('/');
    var port = uri.Port > 0 ? uri.Port : 5432;

    return $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password};SSL Mode=Prefer;Trust Server Certificate=true";
}

public partial class Program;
