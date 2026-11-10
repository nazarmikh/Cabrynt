using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Project.Services;

public sealed class AuthRateLimitOptions
{
    public int LoginAttemptsPerAccount { get; set; } = 10;
    public int AccountWindowMinutes { get; set; } = 15;
    public int MaxTrackedAccounts { get; set; } = 10_000;
    public int LoginRequestsPerMinute { get; set; } = 30;
    public int RegistrationRequestsPerMinute { get; set; } = 5;
    public int GlobalRequestsPerMinute { get; set; } = 100;
}

// A bounded, process-local budget counts all attempts, including simultaneous requests.
// Keep the global request budget and use a shared store before scaling to multiple replicas.
public sealed class AuthAttemptLimiter(IOptions<AuthRateLimitOptions> options, TimeProvider clock)
{
    private readonly Dictionary<string, (DateTimeOffset Expires, int Count)> _accounts = new();
    private readonly object _gate = new();

    public bool TryAcquire(string email)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant())));
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            foreach (var expired in _accounts.Where(pair => pair.Value.Expires <= now).Select(pair => pair.Key).ToArray())
                _accounts.Remove(expired);

            if (_accounts.TryGetValue(key, out var budget))
            {
                if (budget.Count >= options.Value.LoginAttemptsPerAccount)
                    return false;
                _accounts[key] = (budget.Expires, budget.Count + 1);
                return true;
            }

            // Fail closed instead of evicting an account's active budget under churn.
            if (_accounts.Count >= options.Value.MaxTrackedAccounts)
                return false;

            _accounts[key] = (now.AddMinutes(options.Value.AccountWindowMinutes), 1);
            return true;
        }
    }
}
