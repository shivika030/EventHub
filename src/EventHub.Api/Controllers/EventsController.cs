using EventHub.Api.Common;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHub.Api.Controllers;

[ApiController]
[Route("api/events")]
public class EventsController : ControllerBase
{
    private readonly IEventService _events;
    public EventsController(IEventService events) => _events = events;

    /// <summary>Public: browse published, upcoming events.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Browse([FromQuery] string? search, [FromQuery] string? category) =>
        Ok(await _events.BrowseAsync(search, category));

    [HttpGet("{id:int}"), AllowAnonymous]
    public async Task<IActionResult> Get(int id) => Ok(await _events.GetAsync(id, User.ToCallerOrNull()));

    /// <summary>Organiser: own events (all statuses). Super Admin: every event.</summary>
    [HttpGet("manage"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Manage() => Ok(await _events.GetManagedAsync(User.ToCaller()));

    [HttpPost, Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Create([FromBody] EventRequest request)
    {
        var created = await _events.CreateAsync(User.ToCaller(), request);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Update(int id, [FromBody] EventRequest request) =>
        Ok(await _events.UpdateAsync(User.ToCaller(), id, request));

    [HttpPost("{id:int}/publish"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Publish(int id) => Ok(await _events.PublishAsync(User.ToCaller(), id));

    [HttpPost("{id:int}/cancel"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Cancel(int id)
    {
        await _events.CancelAsync(User.ToCaller(), id);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Delete(int id)
    {
        await _events.DeleteAsync(User.ToCaller(), id);
        return NoContent();
    }
}
