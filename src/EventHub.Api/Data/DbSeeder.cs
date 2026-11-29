using EventHub.Api.Domain;

namespace EventHub.Api.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        var admin = new User { FullName = "Super Admin", Email = "admin@eventhub.com", Role = Roles.SuperAdmin, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123") };
        var organiser = new User { FullName = "Olivia Organiser", Email = "organiser@eventhub.com", Role = Roles.Organiser, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Organiser@123") };
        var participant = new User { FullName = "Paul Participant", Email = "participant@eventhub.com", Role = Roles.Participant, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Participant@123") };
        db.Users.AddRange(admin, organiser, participant);
        db.SaveChanges();

        var now = DateTime.UtcNow;
        db.Events.AddRange(
            new Event { Title = ".NET Tech Conference 2027", Description = "Two-day conference on modern .NET, cloud and AI.", Category = "Conference", Venue = "Bhopal Convention Centre", StartTime = now.AddDays(20), EndTime = now.AddDays(21), Capacity = 150, Status = EventStatus.Published, OrganiserId = organiser.Id },
            new Event { Title = "Azure DevOps Workshop", Description = "Hands-on CI/CD with GitHub Actions and Azure App Service.", Category = "Workshop", Venue = "Lab 3, Main Campus", StartTime = now.AddDays(10), EndTime = now.AddDays(10).AddHours(4), Capacity = 2, Status = EventStatus.Published, OrganiserId = organiser.Id },
            new Event { Title = "Campus Hackathon", Description = "24-hour hackathon. Build something useful.", Category = "Hackathon", Venue = "Innovation Hub", StartTime = now.AddDays(35), EndTime = now.AddDays(36), Capacity = 80, Status = EventStatus.Published, OrganiserId = organiser.Id },
            new Event { Title = "Internal Training: Clean Architecture", Description = "Draft event - not yet visible to participants.", Category = "Training", Venue = "Online (Teams)", StartTime = now.AddDays(45), EndTime = now.AddDays(45).AddHours(3), Capacity = 40, Status = EventStatus.Draft, OrganiserId = organiser.Id });
        db.SaveChanges();
    }
}
