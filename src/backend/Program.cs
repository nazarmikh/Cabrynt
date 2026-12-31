using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Identity;
using Project.Services;
using Project.Endpoints;
using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using System.Threading.RateLimiting;



var builder = WebApplication.CreateBuilder(args);

ProductionConfigurationValidator.Validate(builder.Configuration, builder.Environment);

builder.Services.AddCabryntDataProtection(builder.Configuration);
builder.Services.AddCabryntCsrf(builder.Environment);
builder.Services.AddCabryntForwardedHeaders(builder.Configuration);

// Hasher

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// Repositories

builder.Services.AddScoped<IPassengerRepository, PassengerRepository>();
builder.Services.AddScoped<IRideRepository, RideRepository>();
builder.Services.AddScoped<ITicketRepository, TicketRepository>();

// Services

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRideService, RideService>();
builder.Services.AddScoped<IPriceService, PriceService>();
builder.Services.AddScoped<IQuoteService, QuoteService>();
builder.Services.AddScoped<ITicketService, TicketService>();

builder.Services.Configure<RoutingOptions>(
    builder.Configuration.GetSection(RoutingOptions.SectionName));
builder.Services.AddHttpClient<IRouteEstimator, OsrmRouteEstimator>((serviceProvider, client) =>
{
    var routingOptions = serviceProvider
        .GetRequiredService<IOptions<RoutingOptions>>()
        .Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(routingOptions.RequestTimeoutSeconds, 1, 30));
    client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", routingOptions.UserAgent);
});

builder.Services.AddMemoryCache();
builder.Services.Configure<WeatherOptions>(
    builder.Configuration.GetSection(WeatherOptions.SectionName));
builder.Services.AddHttpClient<IQuoteWeatherProvider, OpenMeteoWeatherProvider>((serviceProvider, client) =>
{
    var weatherOptions = serviceProvider
        .GetRequiredService<IOptions<WeatherOptions>>()
        .Value;
    client.BaseAddress = new Uri(weatherOptions.BaseUrl, UriKind.Absolute);
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(weatherOptions.RequestTimeoutSeconds, 1, 30));
});
builder.Services.AddSingleton<IPublicHolidayProvider, PortuguesePublicHolidayProvider>();

builder.Services.Configure<TripDurationModelOptions>(
    builder.Configuration.GetSection(TripDurationModelOptions.SectionName));
builder.Services.AddHttpClient<TripDurationModelArtifactLoader>((serviceProvider, client) =>
{
    var modelOptions = serviceProvider
        .GetRequiredService<IOptions<TripDurationModelOptions>>()
        .Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(modelOptions.DownloadTimeoutSeconds, 1, 60));
});
builder.Services.AddSingleton<ITripDurationFeatureBuilder, TripDurationFeatureBuilder>();
builder.Services.AddSingleton<TripDurationPredictorProvider>();
builder.Services.AddSingleton<ITripDurationPredictor>(serviceProvider =>
    serviceProvider.GetRequiredService<TripDurationPredictorProvider>());
builder.Services.AddSingleton<TripDurationModelStatusProvider>();
builder.Services.AddSingleton<ITripDurationModelStatusProvider>(serviceProvider =>
    serviceProvider.GetRequiredService<TripDurationModelStatusProvider>());
builder.Services.AddHostedService<TripDurationModelInitializationService>();
builder.Services.AddScoped<ITripDurationEstimator, TripDurationEstimator>();


// Enums as a string not index

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});


// Postgres

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(tags: ["ready"]);

// Validation

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestDtoValidator>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var allowedOrigins = CorsOriginConfiguration.GetConfiguredOrigins(builder.Configuration);
        if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment())
        {
            allowedOrigins = ["http://localhost:3000", "http://localhost:3001"];
        }

        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<AuthRateLimitOptions>()
    .Bind(builder.Configuration.GetSection("AuthRateLimits"))
    .Validate(o => o.LoginAttemptsPerAccount > 0 && o.AccountWindowMinutes > 0
        && o.MaxTrackedAccounts > 0 && o.LoginRequestsPerMinute > 0
        && o.RegistrationRequestsPerMinute > 0 && o.GlobalRequestsPerMinute > 0,
        "Authentication rate limits must be positive.")
    .ValidateOnStart();
builder.Services.AddSingleton<AuthAttemptLimiter>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var authLimits = builder.Configuration.GetSection("AuthRateLimits").Get<AuthRateLimitOptions>() ?? new();
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.StartsWithSegments("/api/public/auth")
            ? RateLimitPartition.GetFixedWindowLimiter("auth", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authLimits.GlobalRequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            })
            : RateLimitPartition.GetNoLimiter("other"));
    foreach (var policy in new[] { "auth-login", "auth-register" })
    {
        options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = policy == "auth-login" ? authLimits.LoginRequestsPerMinute : authLimits.RegistrationRequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    }
    options.AddPolicy("model-demo", httpContext =>
    {
        var clientAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            clientAddress,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Cabrynt API",
        Version = "v1",
        Description = "REST endpoints for Cabrynt's Porto ride quotation platform."
    });
});

// Cookie

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Cabrynt.Auth";
        options.Cookie.HttpOnly = true;
        // The deployed frontend and API use different origins.
        options.Cookie.SameSite = builder.Environment.IsDevelopment()
            ? SameSiteMode.Lax
            : SameSiteMode.None;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        options.LoginPath = "/api/public/auth/login";
        options.LogoutPath = "/api/public/auth/logout";
        options.AccessDeniedPath = "/api/public/auth/forbidden";

        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });



builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Admin", p => p.RequireRole("Admin"));
    o.AddPolicy("Passenger", p => p.RequireRole("Passenger"));
});

var app = builder.Build();

if (HostingConfiguration.UsesForwardedHeaders(app.Configuration))
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
    await next(context);
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (HostingConfiguration.ShouldApplyMigrations(app.Configuration, app.Environment))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

if (HostingConfiguration.ShouldExitAfterMigrations(app.Configuration, app.Environment))
{
    return;
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    User? adminUser = await db.Users.FirstOrDefaultAsync(x => x.Role == Role.Admin);
    if (adminUser == null)
    {
        string? adminEmail = builder.Configuration["Admin:Email"];
        string? adminPassword = builder.Configuration["Admin:Password"];
        if (string.IsNullOrEmpty(adminEmail) || string.IsNullOrEmpty(adminPassword))
        {
            throw new ArgumentException("Admin email and password are required in .env");
        }

        var existingUser = await db.Users.FirstOrDefaultAsync(x => x.Email == adminEmail);
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        adminUser = AdminAccountBootstrapper.CreateOrPromote(
            existingUser,
            adminEmail,
            adminPassword,
            passwordHasher,
            DateTime.UtcNow);

        if (existingUser == null)
        {
            await db.Users.AddAsync(adminUser);
        }

        await db.SaveChangesAsync();
    }
}


app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseCabryntCsrf();

app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapAuthEndpoints();

app.MapRideEndpoints();

app.MapTripDurationModelEndpoints();

app.MapModelInsightsEndpoints();

app.MapTicketEndpoints();


app.Run();

public partial class Program;
