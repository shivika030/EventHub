using System.Security.Cryptography;
using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<UserDto> GetProfileAsync(int userId);
    Task<UserDto> UpdateProfileAsync(int userId, UpdateProfileRequest request);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request);
    Task ResetPasswordAsync(ResetPasswordRequest request);
}

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;

    public AuthService(AppDbContext db, ITokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.FullName)) throw new AppException("Full name is required.");
        var email = NormaliseEmail(r.Email);
        ValidatePassword(r.Password);

        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new AppException("An account with this email already exists.", 409);

        var user = new User
        {
            FullName = r.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(r.Password),
            Role = Roles.Participant // self-registration is always Participant; Super Admin promotes users
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest r)
    {
        var email = (r.Email ?? "").Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || string.IsNullOrEmpty(r.Password) || !BCrypt.Net.BCrypt.Verify(r.Password, user.PasswordHash))
            throw new AppException("Invalid email or password.", 401);
        return BuildResponse(user);
    }

    public async Task<UserDto> GetProfileAsync(int userId)
    {
        var user = await _db.Users.FindAsync(userId) ?? throw new AppException("User not found.", 404);
        return ToDto(user);
    }

    public async Task<UserDto> UpdateProfileAsync(int userId, UpdateProfileRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.FullName)) throw new AppException("Full name is required.");
        var user = await _db.Users.FindAsync(userId) ?? throw new AppException("User not found.", 404);
        user.FullName = r.FullName.Trim();
        await _db.SaveChangesAsync();
        return ToDto(user);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest r)
    {
        var email = (r.Email ?? "").Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        const string message = "If the email exists, a reset token has been generated.";
        if (user == null) return new ForgotPasswordResponse(message, null);

        user.ResetToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        user.ResetTokenExpiry = DateTime.UtcNow.AddMinutes(30);
        await _db.SaveChangesAsync();
        // DEMO ONLY: a real system would e-mail this token instead of returning it.
        return new ForgotPasswordResponse(message, user.ResetToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest r)
    {
        ValidatePassword(r.NewPassword);
        var email = (r.Email ?? "").Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || user.ResetToken == null || user.ResetToken != r.Token || user.ResetTokenExpiry < DateTime.UtcNow)
            throw new AppException("Invalid or expired reset token.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(r.NewPassword);
        user.ResetToken = null;
        user.ResetTokenExpiry = null;
        await _db.SaveChangesAsync();
    }

    private AuthResponse BuildResponse(User user)
    {
        var (token, expires) = _tokens.Create(user);
        return new AuthResponse(token, expires, ToDto(user));
    }

    private static UserDto ToDto(User u) => new(u.Id, u.FullName, u.Email, u.Role);

    private static string NormaliseEmail(string? email)
    {
        var e = (email ?? "").Trim().ToLowerInvariant();
        if (e.Length < 5 || !e.Contains('@') || e.StartsWith('@') || e.EndsWith('@'))
            throw new AppException("A valid email address is required.");
        return e;
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8 || !password.Any(char.IsDigit) || !password.Any(char.IsLetter))
            throw new AppException("Password must be at least 8 characters and contain letters and numbers.");
    }
}
