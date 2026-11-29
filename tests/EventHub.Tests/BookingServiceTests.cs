using EventHub.Api.Common;
using EventHub.Api.Domain;
using EventHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using static EventHub.Tests.TestHelpers;

namespace EventHub.Tests;

public class BookingServiceTests
{
    [Fact]
    public async Task Book_WhenSeatAvailable_IsConfirmed()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One");
        var ev = AddEvent(db, org, capacity: 2);

        var result = await new BookingService(db).BookAsync(ev.Id, p1.Id);

        Assert.Equal("Confirmed", result.Status);
    }

    [Fact]
    public async Task Book_WhenEventFull_IsWaitlisted()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One"); var p2 = AddUser(db, "P Two"); var p3 = AddUser(db, "P Three");
        var ev = AddEvent(db, org, capacity: 2);
        var svc = new BookingService(db);

        await svc.BookAsync(ev.Id, p1.Id);
        await svc.BookAsync(ev.Id, p2.Id);
        var third = await svc.BookAsync(ev.Id, p3.Id);

        Assert.Equal("Waitlisted", third.Status);
        Assert.Equal(2, await db.Bookings.CountAsync(b => b.Status == BookingStatus.Confirmed));
    }

    [Fact]
    public async Task Book_Twice_ThrowsConflict()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One");
        var ev = AddEvent(db, org);
        var svc = new BookingService(db);
        await svc.BookAsync(ev.Id, p1.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.BookAsync(ev.Id, p1.Id));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Book_DraftEvent_IsRejected()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One");
        var ev = AddEvent(db, org, status: EventStatus.Draft);

        await Assert.ThrowsAsync<AppException>(() => new BookingService(db).BookAsync(ev.Id, p1.Id));
    }

    [Fact]
    public async Task Cancel_ConfirmedBooking_PromotesOldestWaitlisted()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One"); var p2 = AddUser(db, "P Two");
        var ev = AddEvent(db, org, capacity: 1);
        var svc = new BookingService(db);
        var first = await svc.BookAsync(ev.Id, p1.Id);
        var second = await svc.BookAsync(ev.Id, p2.Id);
        Assert.Equal("Waitlisted", second.Status);

        await svc.CancelAsync(first.Id, CallerOf(p1));

        var promoted = await db.Bookings.FirstAsync(b => b.Id == second.Id);
        Assert.Equal(BookingStatus.Confirmed, promoted.Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.UserId == p2.Id && n.Message.Contains("confirmed")));
    }

    [Fact]
    public async Task Cancel_SomeoneElsesBooking_IsForbidden()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One"); var p2 = AddUser(db, "P Two");
        var ev = AddEvent(db, org);
        var svc = new BookingService(db);
        var booking = await svc.BookAsync(ev.Id, p1.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.CancelAsync(booking.Id, CallerOf(p2)));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Attendees_ForOtherOrganisersEvent_IsForbidden()
    {
        using var db = NewDb();
        var owner = AddUser(db, "Owner", Roles.Organiser);
        var other = AddUser(db, "Other", Roles.Organiser);
        var ev = AddEvent(db, owner);

        var ex = await Assert.ThrowsAsync<AppException>(() => new BookingService(db).GetAttendeesAsync(ev.Id, CallerOf(other)));

        Assert.Equal(403, ex.StatusCode);
    }
}
