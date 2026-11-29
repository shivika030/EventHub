using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Api.Services;

public interface IBookingService
{
    Task<BookingDto> BookAsync(int eventId, int userId);
    Task CancelAsync(int bookingId, Caller caller);
    Task<List<BookingDto>> GetMineAsync(int userId);
    Task<List<AttendeeDto>> GetAttendeesAsync(int eventId, Caller caller);
    Task CheckInAsync(int bookingId, Caller caller, bool attended);
}

/// <summary>Moves waitlisted bookings (oldest first) into free seats.</summary>
public static class WaitlistPromoter
{
    public static async Task PromoteAsync(AppDbContext db, Event ev)
    {
        var confirmed = await db.Bookings.CountAsync(b => b.EventId == ev.Id && b.Status == BookingStatus.Confirmed);
        var free = ev.Capacity - confirmed;
        if (free <= 0) return;

        var next = await db.Bookings
            .Where(b => b.EventId == ev.Id && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.CreatedAt).ThenBy(b => b.Id)
            .Take(free)
            .ToListAsync();

        foreach (var b in next)
        {
            b.Status = BookingStatus.Confirmed;
            db.Notify(b.UserId, $"Good news! A seat opened up - your booking for \"{ev.Title}\" is now confirmed.");
        }
    }
}

public class BookingService : IBookingService
{
    private readonly AppDbContext _db;
    public BookingService(AppDbContext db) => _db = db;

    public async Task<BookingDto> BookAsync(int eventId, int userId)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId) ?? throw new AppException("Event not found.", 404);
        if (ev.Status != EventStatus.Published) throw new AppException("This event is not open for registration.");
        if (ev.StartTime <= DateTime.UtcNow) throw new AppException("This event has already started.");

        // Duplicate-registration guard
        var alreadyRegistered = await _db.Bookings.AnyAsync(b =>
            b.EventId == eventId && b.UserId == userId && b.Status != BookingStatus.Cancelled);
        if (alreadyRegistered) throw new AppException("You are already registered for this event.", 409);

        // Capacity control: confirm if a seat is free, otherwise waitlist
        var confirmed = await _db.Bookings.CountAsync(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed);
        var status = confirmed < ev.Capacity ? BookingStatus.Confirmed : BookingStatus.Waitlisted;

        var booking = new Booking { EventId = eventId, UserId = userId, Status = status };
        _db.Bookings.Add(booking);
        _db.Notify(userId, status == BookingStatus.Confirmed
            ? $"Your booking for \"{ev.Title}\" is confirmed."
            : $"\"{ev.Title}\" is full - you have been added to the waitlist.");
        await _db.SaveChangesAsync();

        return new BookingDto(booking.Id, ev.Id, ev.Title, ev.StartTime, status.ToString(), booking.CreatedAt, false);
    }

    public async Task CancelAsync(int bookingId, Caller caller)
    {
        var booking = await _db.Bookings.Include(b => b.Event).FirstOrDefaultAsync(b => b.Id == bookingId)
                      ?? throw new AppException("Booking not found.", 404);

        var isEventManager = caller.IsAdmin || (caller.IsOrganiser && booking.Event.OrganiserId == caller.Id);
        if (booking.UserId != caller.Id && !isEventManager)
            throw new AppException("You can only cancel your own bookings.", 403);
        if (booking.Status == BookingStatus.Cancelled)
            throw new AppException("This booking is already cancelled.");
        if (booking.Event.StartTime <= DateTime.UtcNow)
            throw new AppException("Bookings cannot be cancelled after the event has started.");

        var wasConfirmed = booking.Status == BookingStatus.Confirmed;
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = DateTime.UtcNow;
        _db.Notify(booking.UserId, $"Your booking for \"{booking.Event.Title}\" has been cancelled.");
        await _db.SaveChangesAsync();

        if (wasConfirmed)
        {
            await WaitlistPromoter.PromoteAsync(_db, booking.Event);
            await _db.SaveChangesAsync();
        }
    }

    public async Task<List<BookingDto>> GetMineAsync(int userId) =>
        await _db.Bookings
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new BookingDto(b.Id, b.EventId, b.Event.Title, b.Event.StartTime, b.Status.ToString(), b.CreatedAt, b.CheckedIn))
            .ToListAsync();

    public async Task<List<AttendeeDto>> GetAttendeesAsync(int eventId, Caller caller)
    {
        await EnsureCanManageAsync(eventId, caller);
        return await _db.Bookings
            .Where(b => b.EventId == eventId)
            .OrderBy(b => b.CreatedAt)
            .Select(b => new AttendeeDto(b.Id, b.UserId, b.User.FullName, b.User.Email, b.Status.ToString(), b.CheckedIn))
            .ToListAsync();
    }

    public async Task CheckInAsync(int bookingId, Caller caller, bool attended)
    {
        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId) ?? throw new AppException("Booking not found.", 404);
        await EnsureCanManageAsync(booking.EventId, caller);
        if (booking.Status != BookingStatus.Confirmed)
            throw new AppException("Only confirmed bookings can be checked in.");
        booking.CheckedIn = attended;
        await _db.SaveChangesAsync();
    }

    private async Task EnsureCanManageAsync(int eventId, Caller caller)
    {
        var ev = await _db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId) ?? throw new AppException("Event not found.", 404);
        if (!caller.IsAdmin && !(caller.IsOrganiser && ev.OrganiserId == caller.Id))
            throw new AppException("You do not have access to this event.", 403);
    }
}
