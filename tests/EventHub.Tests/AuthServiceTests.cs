using EventHub.Api.Common;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.Extensions.Options;
using static EventHub.Tests.TestHelpers;

namespace EventHub.Tests;

public class AuthServiceTests
{
    private static AuthService Create(EventHub.Api.Data.AppDbContext db) =>
        new(db, new TokenService(Options.Create(new JwtSettings { Key = new string('k', 40) })));

    [Fact]
    public async Task Register_CreatesParticipantAndReturnsToken()
    {
        using var db = NewDb();

        var res = await Create(db).RegisterAsync(new RegisterRequest("Shivi", "Shivi@Test.com", "Passw0rd123"));

        Assert.Equal("Participant", res.User.Role);
        Assert.Equal("shivi@test.com", res.User.Email);
        Assert.False(string.IsNullOrEmpty(res.Token));
    }

    [Fact]
    public async Task Register_DuplicateEmail_ThrowsConflict()
    {
        using var db = NewDb();
        var svc = Create(db);
        await svc.RegisterAsync(new RegisterRequest("A", "a@test.com", "Passw0rd123"));

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.RegisterAsync(new RegisterRequest("B", "a@test.com", "Passw0rd123")));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Register_WeakPassword_IsRejected()
    {
        using var db = NewDb();
        await Assert.ThrowsAsync<AppException>(() => Create(db).RegisterAsync(new RegisterRequest("A", "a@test.com", "short")));
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        using var db = NewDb();
        var svc = Create(db);
        await svc.RegisterAsync(new RegisterRequest("A", "a@test.com", "Passw0rd123"));

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.LoginAsync(new LoginRequest("a@test.com", "wrong-pass1")));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsToken()
    {
        using var db = NewDb();
        var svc = Create(db);
        await svc.RegisterAsync(new RegisterRequest("A", "a@test.com", "Passw0rd123"));

        var res = await svc.LoginAsync(new LoginRequest("A@test.com", "Passw0rd123"));

        Assert.False(string.IsNullOrEmpty(res.Token));
    }

    [Fact]
    public async Task ResetPassword_WithValidToken_AllowsNewLogin()
    {
        using var db = NewDb();
        var svc = Create(db);
        await svc.RegisterAsync(new RegisterRequest("A", "a@test.com", "Passw0rd123"));
        var forgot = await svc.ForgotPasswordAsync(new ForgotPasswordRequest("a@test.com"));

        await svc.ResetPasswordAsync(new ResetPasswordRequest("a@test.com", forgot.ResetToken!, "NewPassw0rd456"));

        var res = await svc.LoginAsync(new LoginRequest("a@test.com", "NewPassw0rd456"));
        Assert.NotNull(res.Token);
    }
}
