namespace HospitalManagement.DAL.Models;

public sealed class AdminUser
{
    public long UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string PasswordHash { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public long? PortalId { get; init; }
    public bool IsActive { get; init; }
    public bool IsLocked { get; init; }
}
