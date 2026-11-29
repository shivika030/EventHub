namespace EventHub.Api.Dtos;

// ---- Auth / users ----
public record RegisterRequest(string FullName, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record UserDto(int Id, string FullName, string Email, string Role);
public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);
public record UpdateProfileRequest(string FullName);
public record ForgotPasswordRequest(string Email);
public record ForgotPasswordResponse(string Message, string? ResetToken);
public record ResetPasswordRequest(string Email, string Token, string NewPassword);
public record ChangeRoleRequest(string Role);

// ---- Events ----
public record EventRequest(string Title, string Description, string Category, string Venue, DateTime StartTime, DateTime EndTime, int Capacity);
public record EventDto(int Id, string Title, string Description, string Category, string Venue,
    DateTime StartTime, DateTime EndTime, int Capacity, string Status,
    int OrganiserId, string OrganiserName, int ConfirmedCount, int WaitlistCount, int SeatsLeft);

// ---- Bookings ----
public record BookRequest(int EventId);
public record BookingDto(int Id, int EventId, string EventTitle, DateTime EventStart, string Status, DateTime CreatedAt, bool CheckedIn);
public record AttendeeDto(int BookingId, int UserId, string FullName, string Email, string Status, bool CheckedIn);

// ---- Notifications / reports ----
public record NotificationDto(int Id, string Message, DateTime CreatedAt, bool IsRead);
public record CountItem(string Label, int Count);
public record TopEventDto(int EventId, string Title, int Confirmed, int Capacity);
public record DashboardDto(int TotalEvents, int PublishedEvents, int TotalBookings, int ConfirmedBookings,
    int WaitlistedBookings, int CancelledBookings, int TotalCapacity, double FillRatePercent, int? TotalUsers,
    List<CountItem> EventsByStatus, List<CountItem> BookingsByCategory, List<TopEventDto> TopEvents);
