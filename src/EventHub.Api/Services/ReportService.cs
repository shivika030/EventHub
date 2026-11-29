using EventHub.Api.Common;
using EventHub.Api.Data;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace EventHub.Api.Services;

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(Caller caller);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _db;
    public ReportService(AppDbContext db) => _db = db;

    public async Task<DashboardDto> GetDashboardAsync(Caller caller)
    {
        // Super Admin sees everything; an Organiser sees only their own events.
        var events = _db.Events.AsQueryable();
        var bookings = _db.Bookings.AsQueryable();
        if (!caller.IsAdmin)
        {
            events = events.Where(e => e.OrganiserId == caller.Id);
            bookings = bookings.Where(b => b.Event.OrganiserId == caller.Id);
        }

        var eventStatus = (await events.GroupBy(e => e.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            .Select(x => new CountItem(x.Key.ToString(), x.Count)).ToList();

        var bookingStatus = (await bookings.GroupBy(b => b.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.Count);

        var byCategory = (await bookings.Where(b => b.Status == BookingStatus.Confirmed)
                .GroupBy(b => b.Event.Category).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            .Select(x => new CountItem(x.Key, x.Count)).OrderByDescending(x => x.Count).ToList();

        var top = await events
            .OrderByDescending(e => e.Bookings.Count(b => b.Status == BookingStatus.Confirmed))
            .Take(5)
            .Select(e => new TopEventDto(e.Id, e.Title, e.Bookings.Count(b => b.Status == BookingStatus.Confirmed), e.Capacity))
            .ToListAsync();
            
        var totalCapacity = await events.Where(e => e.Status == EventStatus.Published).SumAsync(e => e.Capacity);
        var confirmedForPublished = await bookings
            .CountAsync(b => b.Status == BookingStatus.Confirmed && b.Event.Status == EventStatus.Published);

        int Get(BookingStatus s) => bookingStatus.TryGetValue(s, out var c) ? c : 0;
        var fill = totalCapacity == 0 ? 0 : Math.Round(confirmedForPublished * 100.0 / totalCapacity, 1);

        return new DashboardDto(
            TotalEvents: await events.CountAsync(),
            PublishedEvents: await events.CountAsync(e => e.Status == EventStatus.Published),
            TotalBookings: bookingStatus.Values.Sum(),
            ConfirmedBookings: Get(BookingStatus.Confirmed),
            WaitlistedBookings: Get(BookingStatus.Waitlisted),
            CancelledBookings: Get(BookingStatus.Cancelled),
            TotalCapacity: totalCapacity,
            FillRatePercent: fill,
            TotalUsers: caller.IsAdmin ? await _db.Users.CountAsync() : null,
            EventsByStatus: eventStatus,
            BookingsByCategory: byCategory,
            TopEvents: top);
    }
}
