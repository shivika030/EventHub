using EventHub.Api.Common;
using EventHub.Api.Domain;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHub.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.Staff)]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;
    public ReportsController(IReportService reports) => _reports = reports;

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard() => Ok(await _reports.GetDashboardAsync(User.ToCaller()));
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.SuperAdmin)]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;
    public UsersController(IUserService users) => _users = users;

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _users.GetAllAsync());

    [HttpPut("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(int id, [FromBody] ChangeRoleRequest request) =>
        Ok(await _users.ChangeRoleAsync(User.ToCaller().Id, id, request.Role));
}

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<IActionResult> Mine() => Ok(await _notifications.GetMineAsync(User.ToCaller().Id));

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll()
    {
        await _notifications.MarkAllReadAsync(User.ToCaller().Id);
        return NoContent();
    }
}
