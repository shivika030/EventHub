using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Api.Services;

public interface IUserService
{
    Task<List<UserDto>> GetAllAsync();
    Task<UserDto> ChangeRoleAsync(int adminId, int userId, string role);
}

public class UserService : IUserService
{
    private readonly AppDbContext _db;
    public UserService(AppDbContext db) => _db = db;

    public async Task<List<UserDto>> GetAllAsync() =>
        await _db.Users.OrderBy(u => u.FullName).Select(u => new UserDto(u.Id, u.FullName, u.Email, u.Role)).ToListAsync();

    public async Task<UserDto> ChangeRoleAsync(int adminId, int userId, string role)
    {
        if (!Roles.All.Contains(role)) throw new AppException("Unknown role.");
        if (adminId == userId) throw new AppException("You cannot change your own role.");
        var user = await _db.Users.FindAsync(userId) ?? throw new AppException("User not found.", 404);
        user.Role = role;
        _db.Notify(user.Id, $"Your role has been changed to {role}. Please log in again.");
        await _db.SaveChangesAsync();
        return new UserDto(user.Id, user.FullName, user.Email, user.Role);
    }
}

public interface INotificationService
{
    Task<List<NotificationDto>> GetMineAsync(int userId);
    Task MarkAllReadAsync(int userId);
}

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    public NotificationService(AppDbContext db) => _db = db;

    public async Task<List<NotificationDto>> GetMineAsync(int userId) =>
        await _db.Notifications.Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(30)
            .Select(n => new NotificationDto(n.Id, n.Message, n.CreatedAt, n.IsRead)).ToListAsync();

    public async Task MarkAllReadAsync(int userId)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync();
    }
}
