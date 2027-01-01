using Microsoft.AspNetCore.Antiforgery;

namespace Project.Services;

public static class CsrfProtection
{
    public static void AddCabryntCsrf(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "Cabrynt.Csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
    }

    public static void UseCabryntCsrf(this WebApplication app)
    {
        app.MapGet("/api/public/auth/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken });
        });

        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var path = context.Request.Path;
            var protectedPath = path.StartsWithSegments("/api/public/auth")
                || path.StartsWithSegments("/api/public/rides")
                || path.StartsWithSegments("/api/public/tickets")
                || path.StartsWithSegments("/api/private");
            if (protectedPath && !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
            {
                try
                {
                    await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsJsonAsync(new { message = "Invalid CSRF token." });
                    return;
                }

                if (context.Request.Headers.TryGetValue("Origin", out var originValues))
                {
                    var origin = originValues.ToString().Trim().TrimEnd('/');
                    var allowedOrigins = new HashSet<string>(
                        CorsOriginConfiguration.GetConfiguredOrigins(app.Configuration),
                        StringComparer.OrdinalIgnoreCase)
                    {
                        $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/')
                    };

                    if (app.Environment.IsDevelopment())
                    {
                        allowedOrigins.Add("http://localhost:3000");
                        allowedOrigins.Add("http://localhost:3001");
                    }

                    if (string.IsNullOrEmpty(origin) || !allowedOrigins.Contains(origin))
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await context.Response.WriteAsJsonAsync(new { message = "Origin not allowed." });
                        return;
                    }
                }
            }
            await next(context);
        });
    }
}
