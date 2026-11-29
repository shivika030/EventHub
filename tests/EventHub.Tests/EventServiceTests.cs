using EventHub.Api.Common;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using static EventHub.Tests.TestHelpers;

namespace EventHub.Tests;

public class EventServiceTests
{
    private static EventRequest Req(int capacity = 10, int startInDays = 3) =>
        new("Title", "Desc", "Workshop", "Hall", DateTime.UtcNow.AddDays(startInDays), DateTime.UtcNow.AddDays(startInDays).AddHours(2), capacity);

    [Fact]
    public async Task Create_ByOrganiser_StartsAsDraft()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);

        var created = await new EventService(db).CreateAsync(CallerOf(org), Req());

        Assert.Equal("Draft", created.Status);
        Assert.Equal(10, created.SeatsLeft);
    }

    [Fact]
    public async Task Create_ByParticipant_IsForbidden()
    {
        using var db = NewDb();
        var p = AddUser(db, "Part");

        var ex = await Assert.ThrowsAsync<AppException>(() => new EventService(db).CreateAsync(CallerOf(p), Req()));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Create_WithInvalidCapacity_IsRejected()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);

        await Assert.ThrowsAsync<AppException>(() => new EventService(db).CreateAsync(CallerOf(org), Req(capacity: 0)));
    }

    [Fact]
    public async Task Publish_MakesEventVisibleInBrowse()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var svc = new EventService(db);
        var created = await svc.CreateAsync(CallerOf(org), Req());
        Assert.Empty(await svc.BrowseAsync(null, null));

        await svc.PublishAsync(CallerOf(org), created.Id);

        Assert.Single(await svc.BrowseAsync(null, null));
    }

    [Fact]
    public async Task Update_CapacityBelowConfirmed_IsRejected()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One"); var p2 = AddUser(db, "P Two");
        var ev = AddEvent(db, org, capacity: 5);
        var bookings = new BookingService(db);
        await bookings.BookAsync(ev.Id, p1.Id);
        await bookings.BookAsync(ev.Id, p2.Id);

        await Assert.ThrowsAsync<AppException>(() => new EventService(db).UpdateAsync(CallerOf(org), ev.Id, Req(capacity: 1)));
    }

    [Fact]
    public async Task Update_IncreasingCapacity_PromotesWaitlist()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One"); var p2 = AddUser(db, "P Two");
        var ev = AddEvent(db, org, capacity: 1);
        var bookings = new BookingService(db);
        await bookings.BookAsync(ev.Id, p1.Id);
        var waiting = await bookings.BookAsync(ev.Id, p2.Id);

        await new EventService(db).UpdateAsync(CallerOf(org), ev.Id, Req(capacity: 2));

        Assert.Equal(BookingStatus.Confirmed, (await db.Bookings.FirstAsync(b => b.Id == waiting.Id)).Status);
    }

    [Fact]
    public async Task Cancel_Event_CancelsAllActiveBookings()
    {
        using var db = NewDb();
        var org = AddUser(db, "Org", Roles.Organiser);
        var p1 = AddUser(db, "P One");
        var ev = AddEvent(db, org);
        await new BookingService(db).BookAsync(ev.Id, p1.Id);

        await new EventService(db).CancelAsync(CallerOf(org), ev.Id);

        Assert.All(await db.Bookings.ToListAsync(), b => Assert.Equal(BookingStatus.Cancelled, b.Status));
        Assert.Equal(EventStatus.Cancelled, (await db.Events.FirstAsync()).Status);
    }

    [Fact]
    public async Task Organiser_CannotEditAnotherOrganisersEvent()
    {
        using var db = NewDb();
        var owner = AddUser(db, "Owner", Roles.Organiser);
        var other = AddUser(db, "Other", Roles.Organiser);
        var ev = AddEvent(db, owner);

        var ex = await Assert.ThrowsAsync<AppException>(() => new EventService(db).UpdateAsync(CallerOf(other), ev.Id, Req()));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Dashboard_ForOrganiser_CountsOnlyOwnEvents()
    {
        using var db = NewDb();
        var org1 = AddUser(db, "Org One", Roles.Organiser);
        var org2 = AddUser(db, "Org Two", Roles.Organiser);
        AddEvent(db, org1); AddEvent(db, org2); AddEvent(db, org2);

        var d = await new ReportService(db).GetDashboardAsync(CallerOf(org2));

        Assert.Equal(2, d.TotalEvents);
        Assert.Null(d.TotalUsers);
    }
}
