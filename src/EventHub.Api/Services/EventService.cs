using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Api.Services;

public interface IEventService
{
    Task<List<EventDto>> BrowseAsync(string? search, string? category);
    Task<EventDto> GetAsync(int id, Caller? caller);
    Task<List<EventDto>> GetManagedAsync(Caller caller);
    Task<EventDto> CreateAsync(Caller caller, EventRequest request);
    Task<EventDto> UpdateAsync(Caller caller, int id, EventRequest request);
    Task<EventDto> PublishAsync(Caller caller, int id);
    Task CancelAsync(Caller caller, int id);
    Task DeleteAsync(Caller caller, int id);
}

public class EventService : IEventService
{
    private readonly AppDbContext _db;
    public EventService(AppDbContext db) => _db = db;

    public async Task<List<EventDto>> BrowseAsync(string? search, string? category)
    {
        var now = DateTime.UtcNow;
        var q = _db.Events.Where(e => e.Status == EventStatus.Published && e.EndTime > now);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(e => e.Title.Contains(search) || e.Description.Contains(search));
        if (!string.IsNullOrWhiteSpace(category))
            q = q.Where(e => e.Category == category);
        return await Project(q.OrderBy(e => e.StartTime)).ToListAsync();
    }

    public async Task<EventDto> GetAsync(int id, Caller? caller)
    {
        var ev = await _db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id)
                 ?? throw new AppException("Event not found.", 404);
        var canSeeUnpublished = caller != null && (caller.IsAdmin || (caller.IsOrganiser && ev.OrganiserId == caller.Id));
        if (ev.Status != EventStatus.Published && !canSeeUnpublished)
            throw new AppException("Event not found.", 404);
        return await Project(_db.Events.Where(e => e.Id == id)).FirstAsync();
    }

    public async Task<List<EventDto>> GetManagedAsync(Caller caller)
    {
        var q = _db.Events.AsQueryable();
        if (!caller.IsAdmin) q = q.Where(e => e.OrganiserId == caller.Id);
        return await Project(q.OrderByDescending(e => e.StartTime)).ToListAsync();
    }

    public async Task<EventDto> CreateAsync(Caller caller, EventRequest r)
    {
        if (!caller.IsStaff) throw new AppException("Only organisers and admins can create events.", 403);
        Validate(r, requireFuture: true);
        var ev = new Event
        {
            Title = r.Title.Trim(),
            Description = (r.Description ?? "").Trim(),
            Category = string.IsNullOrWhiteSpace(r.Category) ? "General" : r.Category.Trim(),
            Venue = (r.Venue ?? "").Trim(),
            StartTime = r.StartTime,
            EndTime = r.EndTime,
            Capacity = r.Capacity,
            Status = EventStatus.Draft,
            OrganiserId = caller.Id
        };
        _db.Events.Add(ev);
        await _db.SaveChangesAsync();
        return await Project(_db.Events.Where(e => e.Id == ev.Id)).FirstAsync();
    }

    public async Task<EventDto> UpdateAsync(Caller caller, int id, EventRequest r)
    {
        var ev = await LoadManageableAsync(caller, id);
        if (ev.Status is EventStatus.Cancelled or EventStatus.Completed)
            throw new AppException("Cancelled or completed events cannot be edited.");
        Validate(r, requireFuture: false);

        var confirmed = await _db.Bookings.CountAsync(b => b.EventId == id && b.Status == BookingStatus.Confirmed);
        if (r.Capacity < confirmed)
            throw new AppException($"Capacity cannot be lower than the {confirmed} confirmed bookings.");

        ev.Title = r.Title.Trim();
        ev.Description = (r.Description ?? "").Trim();
        ev.Category = string.IsNullOrWhiteSpace(r.Category) ? "General" : r.Category.Trim();
        ev.Venue = (r.Venue ?? "").Trim();
        ev.StartTime = r.StartTime;
        ev.EndTime = r.EndTime;
        ev.Capacity = r.Capacity;
        await _db.SaveChangesAsync();

        // Capacity may have increased: let waitlisted people in.
        await WaitlistPromoter.PromoteAsync(_db, ev);
        await _db.SaveChangesAsync();
        return await Project(_db.Events.Where(e => e.Id == id)).FirstAsync();
    }

    public async Task<EventDto> PublishAsync(Caller caller, int id)
    {
        var ev = await LoadManageableAsync(caller, id);
        if (ev.Status != EventStatus.Draft) throw new AppException("Only draft events can be published.");
        if (ev.StartTime <= DateTime.UtcNow) throw new AppException("Cannot publish an event that has already started.");
        ev.Status = EventStatus.Published;
        await _db.SaveChangesAsync();
        return await Project(_db.Events.Where(e => e.Id == id)).FirstAsync();
    }

    public async Task CancelAsync(Caller caller, int id)
    {
        var ev = await LoadManageableAsync(caller, id);
        if (ev.Status is EventStatus.Cancelled or EventStatus.Completed)
            throw new AppException("This event is already cancelled or completed.");

        ev.Status = EventStatus.Cancelled;
        var active = await _db.Bookings.Where(b => b.EventId == id && b.Status != BookingStatus.Cancelled).ToListAsync();
        foreach (var b in active)
        {
            b.Status = BookingStatus.Cancelled;
            b.CancelledAt = DateTime.UtcNow;
            _db.Notify(b.UserId, $"The event \"{ev.Title}\" has been cancelled by the organiser.");
        }
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Caller caller, int id)
    {
        var ev = await LoadManageableAsync(caller, id);
        if (await _db.Bookings.AnyAsync(b => b.EventId == id))
            throw new AppException("Events with bookings cannot be deleted. Cancel the event instead.", 409);
        _db.Events.Remove(ev);
        await _db.SaveChangesAsync();
    }

    // ---------- helpers ----------

    private async Task<Event> LoadManageableAsync(Caller caller, int id)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id) ?? throw new AppException("Event not found.", 404);
        if (!caller.IsAdmin && !(caller.IsOrganiser && ev.OrganiserId == caller.Id))
            throw new AppException("You do not have access to this event.", 403);
        return ev;
    }

    private static void Validate(EventRequest r, bool requireFuture)
    {
        if (string.IsNullOrWhiteSpace(r.Title)) throw new AppException("Title is required.");
        if (r.Capacity < 1 || r.Capacity > 100000) throw new AppException("Capacity must be between 1 and 100000.");
        if (r.EndTime <= r.StartTime) throw new AppException("End time must be after start time.");
        if (requireFuture && r.StartTime <= DateTime.UtcNow) throw new AppException("Start time must be in the future.");
    }

    private static string StatusLabel(EventStatus status, DateTime end) =>
        status == EventStatus.Published && end < DateTime.UtcNow ? "Completed" : status.ToString();

    private static IQueryable<EventDto> Project(IQueryable<Event> q) =>
        q.Select(e => new EventDto(
            e.Id, e.Title, e.Description, e.Category, e.Venue, e.StartTime, e.EndTime, e.Capacity,
            StatusLabel(e.Status, e.EndTime),
            e.OrganiserId, e.Organiser.FullName,
            e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
            e.Bookings.Count(b => b.Status == BookingStatus.Waitlisted),
            e.Capacity - e.Bookings.Count(b => b.Status == BookingStatus.Confirmed)));
}
