using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Tests;

public static class TestHelpers
{
    public static AppDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    public static User AddUser(AppDbContext db, string name, string role = Roles.Participant)
    {
        var u = new User { FullName = name, Email = $"{name.ToLower().Replace(" ", "")}@test.com", Role = role, PasswordHash = "x" };
        db.Users.Add(u);
        db.SaveChanges();
        return u;
    }

    public static Event AddEvent(AppDbContext db, User organiser, int capacity = 2, EventStatus status = EventStatus.Published, int startInDays = 5)
    {
        var e = new Event
        {
            Title = "Test Event", Description = "d", Category = "Workshop", Venue = "Hall",
            StartTime = DateTime.UtcNow.AddDays(startInDays), EndTime = DateTime.UtcNow.AddDays(startInDays).AddHours(2),
            Capacity = capacity, Status = status, OrganiserId = organiser.Id
        };
        db.Events.Add(e);
        db.SaveChanges();
        return e;
    }

    public static Caller CallerOf(User u) => new(u.Id, u.Role);
}
