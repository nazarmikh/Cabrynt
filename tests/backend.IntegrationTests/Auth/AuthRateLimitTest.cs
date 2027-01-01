using System.Net;
using System.Net.Http.Json;
using backend.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace backend.IntegrationTests.Auth;

public sealed class AuthRateLimitTest
{
    [Fact]
    public async Task LoginAccountBudgetRejectsFurtherAttempts()
    {
        using var factory = new CustomWebApplicationFactory(new Dictionary<string, string?>
        {
            ["AuthRateLimits:LoginAttemptsPerAccount"] = "2"
        }, null);
        using var client = factory.CreateClientWithoutCookies();
        var request = new { email = "unknown@example.com", password = "StrongPass123!" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/public/auth/login", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/public/auth/login", request)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/public/auth/login", request)).StatusCode);
    }

    [Fact]
    public async Task RegistrationClientBudgetRejectsFurtherRequests()
    {
        using var factory = new CustomWebApplicationFactory(new Dictionary<string, string?>
        {
            ["AuthRateLimits:RegistrationRequestsPerMinute"] = "1"
        }, null);
        using var client = factory.CreateClientWithoutCookies();
        await IntegrationTestData.RegisterPassengerAsync(client);
        var response = await client.PostAsJsonAsync("/api/public/auth/register", IntegrationTestData.CreatePassengerRegistration());
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

}
