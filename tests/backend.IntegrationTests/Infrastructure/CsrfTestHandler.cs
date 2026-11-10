using System.Net.Http.Json;

namespace backend.IntegrationTests.Infrastructure;

// Exercise the same token handshake as the frontend, including identity changes.
internal sealed class CsrfTestHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head && request.Method != HttpMethod.Options)
        {
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, "/api/public/auth/csrf"));
            if (request.Headers.TryGetValues("Cookie", out var cookies))
                tokenRequest.Headers.TryAddWithoutValidation("Cookie", cookies);
            using var tokenResponse = await base.SendAsync(tokenRequest, cancellationToken);
            tokenResponse.EnsureSuccessStatusCode();
            var payload = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
            request.Headers.Add("X-CSRF-TOKEN", payload!.Token);
            if (tokenResponse.Headers.TryGetValues("Set-Cookie", out var newCookies))
            {
                var allCookies = request.Headers.TryGetValues("Cookie", out var existing) ? string.Join("; ", existing) : "";
                var csrfCookie = newCookies.First(c => c.StartsWith("Cabrynt.Csrf=", StringComparison.Ordinal)).Split(';')[0];
                request.Headers.Remove("Cookie");
                request.Headers.Add("Cookie", string.IsNullOrEmpty(allCookies) ? csrfCookie : allCookies + "; " + csrfCookie);
            }
        }
        return await base.SendAsync(request, cancellationToken);
    }

    private sealed record TokenResponse(string Token);
}
