using EventHub.Api.Common;
using EventHub.Api.Dtos;
using EventHub.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    public AuthController(IAuthService auth) => _auth = auth;

    [HttpPost("register"), AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request) => Ok(await _auth.RegisterAsync(request));

    [HttpPost("login"), AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request) => Ok(await _auth.LoginAsync(request));

    [HttpPost("forgot-password"), AllowAnonymous]
    public async Task<IActionResult> Forgot([FromBody] ForgotPasswordRequest request) => Ok(await _auth.ForgotPasswordAsync(request));

    [HttpPost("reset-password"), AllowAnonymous]
    public async Task<IActionResult> Reset([FromBody] ResetPasswordRequest request)
    {
        await _auth.ResetPasswordAsync(request);
        return Ok(new { message = "Password updated. You can now log in." });
    }

    [HttpGet("me"), Authorize]
    public async Task<IActionResult> Me() => Ok(await _auth.GetProfileAsync(User.ToCaller().Id));

    [HttpPut("me"), Authorize]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileRequest request) =>
        Ok(await _auth.UpdateProfileAsync(User.ToCaller().Id, request));
}
