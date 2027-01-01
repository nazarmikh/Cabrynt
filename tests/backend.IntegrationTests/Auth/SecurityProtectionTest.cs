using System.Net;
using System.Net.Http.Json;
using backend.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace backend.IntegrationTests.Auth;

public sealed class SecurityProtectionTest
{
    [Theory]
    [InlineData("/api/public/auth/login")]
    [InlineData("/api/public/auth/register")]
    [InlineData("/api/public/auth/logout")]
    public async Task AnonymousAuthWritesRejectMissingCsrf(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var response = await client.PostAsJsonAsync(path, new { email = "nobody@example.com", password = "StrongPass123!" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid CSRF token", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ForeignFormCannotLogOutAuthenticatedUser()
    {
        using var factory = new CustomWebApplicationFactory();
        using var browser = factory.CreateClientWithoutCookies();
        var cookie = await IntegrationTestData.LoginAsAdminAsync(browser);
        using var attacker = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        attacker.DefaultRequestHeaders.Add("Cookie", cookie);
        attacker.DefaultRequestHeaders.Add("Origin", "https://attacker.invalid");
        var response = await attacker.PostAsync("/api/public/auth/logout", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.OK, (await attacker.GetAsync("/api/public/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsync("/api/public/auth/logout", null)).StatusCode);
    }

    [Fact]
    public async Task TokenWithoutMatchingCookieIsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var token = await client.GetFromJsonAsync<TokenResponse>("/api/public/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token!.Token);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/public/auth/logout", null)).StatusCode);
    }

    [Fact]
    public async Task DisallowedOriginIsRejectedEvenWithValidCsrfToken()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClientWithoutCookies();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/public/auth/logout");
        request.Headers.Add("Origin", "https://attacker.invalid");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Origin not allowed", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ResponsesIncludeSecurityHeaders()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClientWithoutCookies();

        var response = await client.GetAsync("/health/live");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    private sealed record TokenResponse(string Token);
}
