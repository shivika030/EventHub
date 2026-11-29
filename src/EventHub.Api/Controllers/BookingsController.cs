using EventHub.Api.Common;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHub.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookings;
    public BookingsController(IBookingService bookings) => _bookings = bookings;

    [HttpPost]
    public async Task<IActionResult> Book([FromBody] BookRequest request) =>
        Ok(await _bookings.BookAsync(request.EventId, User.ToCaller().Id));

    [HttpGet("mine")]
    public async Task<IActionResult> Mine() => Ok(await _bookings.GetMineAsync(User.ToCaller().Id));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancel(int id)
    {
        await _bookings.CancelAsync(id, User.ToCaller());
        return NoContent();
    }

    [HttpGet("event/{eventId:int}"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Attendees(int eventId) => Ok(await _bookings.GetAttendeesAsync(eventId, User.ToCaller()));

    [HttpPost("{id:int}/checkin"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> CheckIn(int id, [FromQuery] bool attended = true)
    {
        await _bookings.CheckInAsync(id, User.ToCaller(), attended);
        return NoContent();
    }
}
