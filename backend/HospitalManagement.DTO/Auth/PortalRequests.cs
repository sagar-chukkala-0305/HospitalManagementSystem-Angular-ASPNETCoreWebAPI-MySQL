using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Auth;

public class CreatePortalRequestDTO
{
    [Required, StringLength(150)]
    public string PortalName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string PortalAlias { get; set; } = string.Empty;

    [Required, StringLength(64), RegularExpression("^[A-Za-z0-9_]+$")]
    public string DatabaseName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public sealed class UpdatePortalRequestDTO
{
    [Required, StringLength(150)]
    public string PortalName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string PortalAlias { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
