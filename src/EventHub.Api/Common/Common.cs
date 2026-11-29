using System.Security.Claims;
using EventHub.Api.Domain;

namespace EventHub.Api.Common;

/// <summary>Business-rule failure that maps to an HTTP status code (see ExceptionMiddleware).</summary>
public class AppException : Exception
{
    public int StatusCode { get; }
    public AppException(string message, int statusCode = 400) : base(message) => StatusCode = statusCode;
}

/// <summary>The authenticated user making the request.</summary>
public record Caller(int Id, string Role)
{
    public bool IsAdmin => Role == Roles.SuperAdmin;
    public bool IsOrganiser => Role == Roles.Organiser;
    public bool IsStaff => IsAdmin || IsOrganiser;
}

public static class ClaimsExtensions
{
    public static Caller ToCaller(this ClaimsPrincipal p) =>
        new(int.Parse(p.FindFirst("sub")?.Value ?? "0"), p.FindFirst("role")?.Value ?? Roles.Participant);

    public static Caller? ToCallerOrNull(this ClaimsPrincipal p) =>
        p.Identity?.IsAuthenticated == true ? p.ToCaller() : null;
}
