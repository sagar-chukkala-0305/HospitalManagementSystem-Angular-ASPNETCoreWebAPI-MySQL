using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

public abstract class AdministrationControllerBase : ControllerBase
{
    protected bool HasPermission(string resource, string action, long? portalId = null)
        => User.Claims.Any(claim =>
        {
            if (claim.Type != "permission")
            {
                return false;
            }

            var parts = claim.Value.Split(':');
            var isGlobal = parts.Length == 3
                && string.Equals(parts[0], "global", StringComparison.OrdinalIgnoreCase);
            var isPortal = parts.Length == 4
                && string.Equals(parts[0], "portal", StringComparison.OrdinalIgnoreCase);
            if ((!isGlobal && !isPortal)
                || !string.Equals(parts[isGlobal ? 2 : 3], action, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var grantedPortal = isPortal
                && long.TryParse(parts[1], out var grantedPortalId)
                && portalId.HasValue
                && grantedPortalId == portalId.Value;
            var permissionResource = parts[isGlobal ? 1 : 2];
            return (isGlobal || grantedPortal)
                && string.Equals(
                    NormalizeResource(permissionResource),
                    NormalizeResource(resource),
                    StringComparison.OrdinalIgnoreCase);
        });

    protected long? CurrentUserId
        => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId
            : null;

    protected bool HasPortalAccess(long portalId)
        => User.Claims.Any(claim =>
            claim.Type == "portal_id"
            && long.TryParse(claim.Value, out var grantedPortalId)
            && grantedPortalId == portalId);

    protected bool HasFacilityAccess(long facilityId)
        => User.Claims.Any(claim =>
            claim.Type == "facility_id"
            && long.TryParse(claim.Value, out var grantedFacilityId)
            && grantedFacilityId == facilityId);

    private static string NormalizeResource(string resource)
    {
        var normalized = resource.Replace("_", string.Empty).Replace("-", string.Empty);
        return normalized.ToLowerInvariant() switch
        {
            "portals" => "portal",
            "users" => "user",
            "facilities" => "facility",
            "specialties" => "specialty",
            "userfacilities" => "userfacility",
            "userspecialties" => "userspecialty",
            "userroles" => "userrole",
            _ => normalized.ToLowerInvariant()
        };
    }
}
