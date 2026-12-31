using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Project.DTOs;
using Project.Enums;
using Project.Models;
using Project.Repositories;
using Project.Services;

namespace backend.UnitTests.Services;

public class AuthServiceTest
{
    [Fact]
    public async Task RegisterAndLogin_NormalizeEmailAddresses()
    {
        var repository = new InMemoryPassengerRepository();
        var service = new AuthService(repository, new PasswordHasher<User>(), NullLogger<AuthService>.Instance);

        var profile = await service.RegisterPassengerAsync(new RegisterRequestDto
        {
            Email = "  Alice@Example.COM ",
            Password = "Password1",
            Name = "Alice",
            HomeAddress = "Rua de Santa Catarina 1",
            PreferredPaymentMethod = PaymentMethod.Card
        });

        Assert.Equal("alice@example.com", profile.User.Email);

        var login = await service.LoginAsync(new LoginRequestDto { Email = "ALICE@EXAMPLE.COM", Password = "Password1" });
        Assert.NotNull(login);
        Assert.Equal("alice@example.com", login.Email);
    }

    [Fact]
    public async Task LoginAsync_RehashesPassword_WhenHasherRequestsRehash()
    {
        var repository = new InMemoryPassengerRepository();
        var user = new User
        {
            Id = 1,
            Email = "alice@example.com",
            PasswordHash = "legacy-hash",
            Role = Role.Passenger,
            AccountCreated = DateTime.UtcNow,
            LastLogin = DateTime.UtcNow
        };
        await repository.AddUserAsync(user);

        var service = new AuthService(repository, new RehashRequestingPasswordHasher(), NullLogger<AuthService>.Instance);

        var login = await service.LoginAsync(new LoginRequestDto { Email = "alice@example.com", Password = "Password1" });

        Assert.NotNull(login);
        Assert.Equal("upgraded-hash", user.PasswordHash);
        Assert.Equal(1, repository.SaveCount);
    }

    private sealed class RehashRequestingPasswordHasher : IPasswordHasher<User>
    {
        public string HashPassword(User user, string password) => "upgraded-hash";

        public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
            => PasswordVerificationResult.SuccessRehashNeeded;
    }

    private sealed class InMemoryPassengerRepository : IPassengerRepository
    {
        private readonly List<User> _users = [];
        private readonly List<PassengerProfile> _passengers = [];

        public int SaveCount { get; private set; }

        public Task SaveChangesAsync()
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<User?> GetUserByEmailAsync(string email)
        {
            var normalized = email.Trim().ToLowerInvariant();
            return Task.FromResult(_users.FirstOrDefault(u => u.Email.ToLowerInvariant() == normalized));
        }

        public Task<User?> GetUserByIdAsync(int userId)
            => Task.FromResult(_users.FirstOrDefault(u => u.Id == userId));

        public Task AddUserAsync(User user)
        {
            _users.Add(user);
            return Task.CompletedTask;
        }

        public Task<PassengerProfile?> GetPassengerByIdAsync(int userId)
            => Task.FromResult(_passengers.FirstOrDefault(p => p.UserId == userId));

        public Task AddPassengerAsync(PassengerProfile passenger)
        {
            _passengers.Add(passenger);
            return Task.CompletedTask;
        }

        public Task UpdatePassengerLoyaltyPointsByIdAsync(int userId, int newLoyaltyPoints)
            => Task.CompletedTask;
    }
}
