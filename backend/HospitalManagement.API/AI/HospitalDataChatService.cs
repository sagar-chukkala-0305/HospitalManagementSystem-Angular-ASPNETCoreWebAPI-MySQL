using System.Globalization;
using System.Text.RegularExpressions;
using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Encounter;
using HospitalManagement.DTO.Laboratory;
using HospitalManagement.DTO.Medication;
using HospitalManagement.DTO.Patient;
using HospitalManagement.DTO.Provider;

namespace HospitalManagement.API.AI;

public sealed partial class HospitalDataChatService(
    IPatientService patientService,
    IAppointmentService appointmentService,
    IEncounterService encounterService,
    IMedicationService medicationService,
    IProviderService providerService,
    ILaboratoryService laboratoryService,
    IBillingService billingService,
    IFacilityService facilityService,
    IAdminResourceService adminResourceService,
    IWorkRequestService workRequestService,
    IUserService userService) : IHospitalDataChatService
{
    private static readonly (string Resource, string[] Aliases)[] Resources =
    [
        ("patients", ["patients", "patient"]),
        ("appointments", ["appointments", "appointment"]),
        ("encounters", ["encounters", "encounter"]),
        ("medications", ["medications", "medication", "prescriptions", "prescription"]),
        ("providers", ["providers", "provider", "doctors", "doctor"]),
        ("labs", ["labs", "lab", "laboratories", "laboratory"]),
        ("bills", ["bills", "bill", "billing"]),
        ("facilities", ["facilities", "facility"]),
        ("roles", ["roles", "role"]),
        ("specialties", ["specialties", "specialty"]),
        ("userspecialties", ["user specialties", "user specialty"]),
        ("userroles", ["user roles", "user role"]),
        ("patientaccounts", ["patient accounts", "patient account"]),
        ("authorization", ["authorization", "permissions"]),
        ("tabs", ["tabs", "tab"]),
        ("users", ["users", "user accounts", "user account"]),
        ("portals", ["portals", "portal"]),
        ("sessions", ["sessions", "session"]),
        ("userlogintracking", ["login history", "login tracking"]),
        ("authentication", ["authentication records"]),
        ("pharmacy", ["pharmacy queue", "pharmacy"]),
        ("labqueue", ["laboratory queue", "lab queue"])
    ];

    public AiHospitalDataQuery? Parse(string message)
    {
        var exactResource = Resources
            .SelectMany(item => item.Aliases.Select(alias => (item.Resource, Alias: alias)))
            .OrderByDescending(item => item.Alias.Length)
            .FirstOrDefault(item => Regex.IsMatch(
                message,
                $@"\b{Regex.Escape(item.Alias)}\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        var nearResource = FindNearResourceMatch(message);
        var resource = !string.IsNullOrEmpty(nearResource.Resource)
            && (string.IsNullOrEmpty(exactResource.Resource)
                || nearResource.Alias.Length > exactResource.Alias.Length)
            ? nearResource
            : exactResource;

        if (string.IsNullOrEmpty(resource.Resource))
        {
            var isUnknownDataIntent = UnknownDataIntentRegex().IsMatch(message);
            if (!isUnknownDataIntent)
            {
                return null;
            }

            var isUnknownCount = CountIntentRegex().IsMatch(message);
            return new AiHospitalDataQuery(
                "unknown",
                isUnknownCount,
                null,
                null,
                MutationIntentRegex().IsMatch(message),
                false,
                !isUnknownCount || ListIntentRegex().IsMatch(message));
        }

        var isMutationIntent = MutationIntentRegex().IsMatch(message);
        var isCount = CountIntentRegex().IsMatch(message);
        var includeRecords = !isCount || ListIntentRegex().IsMatch(message);
        var date = DateTime.Today;
        var dateMatch = DateRegex().Match(message);
        if (dateMatch.Success
            && DateTime.TryParseExact(
                dateMatch.Value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var requestedDate))
        {
            date = requestedDate.Date;
        }
        else if (!Regex.IsMatch(message, @"\btoday\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            date = default;
        }

        var term = ExtractSearchTerm(message);
        if (string.Equals(resource.Resource, "appointments", StringComparison.Ordinal)
            && date != default)
        {
            term = null;
        }

        return new AiHospitalDataQuery(
            resource.Resource,
            isCount,
            term,
            string.Equals(resource.Resource, "appointments", StringComparison.Ordinal) && date != default
                ? date
                : null,
            isMutationIntent,
            IsSupportedResource(resource.Resource),
            includeRecords);
    }

    public async Task<AiChatResponse> ExecuteAsync(
        AiHospitalDataQuery query,
        long userId,
        long portalId,
        long facilityId,
        long? patientId,
        CancellationToken cancellationToken)
    {
        const int pageSize = 100;
        switch (query.Resource)
        {
            case "patients":
            {
                var result = await patientService.GetPatientsAsync(new PatientListRequestDTO
                {
                    PortalId = portalId,
                    FacilityId = facilityId,
                    PatientId = patientId,
                    PageNumber = 1,
                    PageSize = query.IncludeRecords ? pageSize : 1,
                    SearchTerm = query.SearchTerm ?? string.Empty
                }, cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The patient search could not be completed.");
                }

                var data = result.Data;
                var records = data?.Items.Select(patient => new
                {
                    patient.PatientId,
                    patient.MedicalRecordNumber,
                    patient.FirstName,
                    patient.LastName,
                    patient.IsActive
                }).Cast<object>().ToArray() ?? [];
                return BuildResponse("patients", query.IsCount, query.IncludeRecords, data?.TotalCount ?? 0, records);
            }
            case "appointments":
            {
                var result = await appointmentService.GetAppointmentsAsync(new AppointmentListRequestDTO
                {
                    PortalId = portalId,
                    FacilityId = facilityId,
                    PageNumber = 1,
                    PageSize = query.IncludeRecords ? pageSize : 1,
                    SearchTerm = query.SearchTerm ?? string.Empty,
                    AppointmentDate = query.AppointmentDate
                }, cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The appointment search could not be completed.");
                }

                var data = result.Data;
                var records = data?.Items.Select(appointment => new
                {
                    appointment.AppointmentId,
                    appointment.PatientId,
                    appointment.PatientName,
                    appointment.ProviderName,
                    appointment.AppointmentDate,
                    appointment.AppointmentType,
                    appointment.Status
                }).Cast<object>().ToArray() ?? [];
                return BuildResponse("appointments", query.IsCount, query.IncludeRecords, data?.TotalCount ?? 0, records);
            }
            case "encounters":
            {
                var result = await encounterService.GetEncountersAsync(new EncounterListRequestDTO
                {
                    PortalId = portalId,
                    FacilityId = facilityId,
                    PatientId = patientId,
                    PageNumber = 1,
                    PageSize = query.IncludeRecords ? pageSize : 1,
                    SearchTerm = query.SearchTerm
                }, cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The encounter search could not be completed.");
                }

                var data = result.Data;
                var records = data?.Items.Select(encounter => new
                {
                    encounter.EncounterId,
                    encounter.PatientId,
                    encounter.PatientName,
                    encounter.ProviderName,
                    encounter.EncounterDate,
                    encounter.ChiefComplaint,
                    encounter.Diagnosis,
                    encounter.Status
                }).Cast<object>().ToArray() ?? [];
                return BuildResponse("encounters", query.IsCount, query.IncludeRecords, data?.TotalCount ?? 0, records);
            }
            case "medications":
            {
                var result = await medicationService.GetMedicationListAsync(new MedicationListRequestDTO
                {
                    PortalId = portalId,
                    FacilityId = facilityId,
                    PatientId = patientId,
                    PageNumber = 1,
                    PageSize = query.IncludeRecords ? pageSize : 1,
                    SearchTerm = query.SearchTerm ?? string.Empty
                }, cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The medication search could not be completed.");
                }

                var data = result.Data;
                var records = data?.Items.Select(medication => new
                {
                    medication.MedicationId,
                    medication.PatientId,
                    medication.PatientName,
                    medication.MedicationName,
                    medication.Strength,
                    medication.Dose,
                    medication.Route,
                    medication.Frequency,
                    medication.Status
                }).Cast<object>().ToArray() ?? [];
                return BuildResponse("medications", query.IsCount, query.IncludeRecords, data?.TotalCount ?? 0, records);
            }
            case "providers":
            {
                var result = await providerService.GetProvidersAsync(new ProviderListRequestDTO
                {
                    PortalId = portalId,
                    FacilityId = facilityId,
                    PageNumber = 1,
                    PageSize = query.IncludeRecords ? pageSize : 1,
                    SearchTerm = query.SearchTerm ?? string.Empty
                }, cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The provider search could not be completed.");
                }

                var data = result.Data;
                var records = data.Items.Select(provider => new
                {
                    provider.ProviderId,
                    provider.FirstName,
                    provider.LastName,
                    provider.Specialty,
                    provider.IsActive
                }).Cast<object>().ToArray();
                return BuildResponse("providers", query.IsCount, query.IncludeRecords, data.TotalCount, records);
            }
            case "labs":
            {
                var result = await laboratoryService.GetLaboratoriesAsync(
                    new LaboratoryListRequestDTO(
                        portalId,
                        facilityId,
                        1,
                        query.IncludeRecords ? pageSize : 1,
                        query.SearchTerm),
                    cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The laboratory search could not be completed.");
                }

                var data = result.Data;
                var records = data.Items.Select(lab => new
                {
                    lab.LabId,
                    lab.PatientId,
                    lab.PatientName,
                    lab.LabName,
                    lab.OrderDate,
                    lab.ResultDate,
                    lab.ResultValue,
                    lab.Units,
                    lab.Status
                }).Cast<object>().ToArray();
                return BuildResponse("labs", query.IsCount, query.IncludeRecords, data.TotalCount, records);
            }
            case "bills":
            {
                var result = await billingService.GetBillsAsync(
                    new BillingListRequestDTO(
                        portalId,
                        facilityId,
                        1,
                        query.IncludeRecords ? pageSize : 1,
                        query.SearchTerm),
                    cancellationToken);
                if (!result.Success || result.Data is null)
                {
                    throw new ArgumentException("The billing search could not be completed.");
                }

                var data = result.Data;
                var records = data.Items.Select(bill => new
                {
                    bill.BillId,
                    bill.PatientId,
                    bill.PatientName,
                    bill.BillNumber,
                    bill.BillDate,
                    bill.TotalAmount,
                    bill.BalanceAmount,
                    bill.Status
                }).Cast<object>().ToArray();
                return BuildResponse("bills", query.IsCount, query.IncludeRecords, data.TotalCount, records);
            }
            case "facilities":
            {
                var data = await facilityService.GetFacilitiesAsync(
                    userId,
                    portalId,
                    includeInactive: false,
                    query.SearchTerm,
                    cancellationToken);
                var records = data.Take(query.IncludeRecords ? pageSize : 1).Select(facility => new
                {
                    facility.FacilityId,
                    facility.FacilityName,
                    facility.FacilityCode,
                    facility.IsActive
                }).Cast<object>().ToArray();
                return BuildResponse("facilities", query.IsCount, query.IncludeRecords, data.Count, records);
            }
            case "users":
            {
                var data = await userService.GetUsersAsync(
                    query.SearchTerm,
                    portalId,
                    includeInactive: false,
                    cancellationToken);
                var records = data.Take(query.IncludeRecords ? pageSize : 1).Select(user => new
                {
                    user.UserId,
                    user.Username,
                    user.FirstName,
                    user.LastName,
                    user.Email,
                    user.IsActive,
                    user.IsLocked
                }).Cast<object>().ToArray();
                return BuildResponse("users", query.IsCount, query.IncludeRecords, data.Count, records);
            }
            case "portals":
            {
                var data = await userService.GetUserPortalsAsync(userId, cancellationToken);
                var records = data.Take(query.IncludeRecords ? pageSize : 1).Select(portal => new
                {
                    portal.PortalId,
                    portal.PortalName,
                    portal.PortalAlias,
                    portal.IsActive
                }).Cast<object>().ToArray();
                return BuildResponse("portals", query.IsCount, query.IncludeRecords, data.Count, records);
            }
            case "roles":
            case "specialties":
            case "userspecialties":
            case "userroles":
            case "patientaccounts":
            case "authorization":
            case "tabs":
            {
                var data = await adminResourceService.GetAllAsync(
                    query.Resource,
                    query.SearchTerm,
                    portalId,
                    cancellationToken);
                var records = data.Take(query.IncludeRecords ? pageSize : 1)
                    .Select(record => new
                    {
                        record.Id,
                        Fields = record.Fields
                            .Where(field => !IsSensitiveAdminField(field.Key))
                            .ToDictionary(field => field.Key, field => field.Value)
                    })
                    .Cast<object>()
                    .ToArray();
                return BuildResponse(query.Resource, query.IsCount, query.IncludeRecords, data.Count, records);
            }
            case "pharmacy":
            case "labqueue":
            {
                var queue = query.Resource == "pharmacy" ? "pharmacy" : "laboratory";
                var data = await workRequestService.GetAllAsync(
                    queue,
                    portalId,
                    facilityId,
                    query.SearchTerm,
                    cancellationToken);
                var records = data.Take(query.IncludeRecords ? pageSize : 1).Select(request => new
                {
                    request.RequestId,
                    request.PatientId,
                    request.PatientName,
                    request.ProviderName,
                    request.RequestName,
                    request.Status,
                    request.CreatedOn
                }).Cast<object>().ToArray();
                return BuildResponse(query.Resource, query.IsCount, query.IncludeRecords, data.Count, records);
            }
            default:
                throw new InvalidOperationException("The requested hospital data tool is not available.");
        }
    }

    private static AiChatResponse BuildResponse(
        string resource,
        bool isCount,
        bool includeRecords,
        int totalCount,
        IReadOnlyList<object> records)
    {
        var answer = isCount
            ? includeRecords
                ? $"There are {totalCount} {resource} in the selected facility; showing {records.Count} records."
                : $"There are {totalCount} {resource} in the selected facility."
            : $"Found {totalCount} {resource}; showing {records.Count}.";
        return new AiChatResponse(answer, includeRecords ? records : [], totalCount, resource);
    }

    private static (string Resource, string Alias) FindNearResourceMatch(string message)
    {
        var words = ResourceWordRegex().Matches(message)
            .Select(match => match.Value)
            .ToArray();
        return Resources
            .SelectMany(item => item.Aliases.Select(alias => (item.Resource, Alias: alias)))
            .Where(item => item.Alias.Length >= 5)
            .OrderByDescending(item => item.Alias.Length)
            .FirstOrDefault(item =>
            {
                var aliasWords = item.Alias.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                for (var start = 0; start <= words.Length - aliasWords.Length; start++)
                {
                    var matches = true;
                    for (var index = 0; index < aliasWords.Length; index++)
                    {
                        if (!IsWithinOneEdit(words[start + index], aliasWords[index]))
                        {
                            matches = false;
                            break;
                        }
                    }

                    if (matches)
                    {
                        return true;
                    }
                }

                return false;
            });
    }

    private static bool IsWithinOneEdit(string left, string right)
    {
        left = left.ToLowerInvariant();
        right = right.ToLowerInvariant();
        if (Math.Abs(left.Length - right.Length) > 1)
        {
            return false;
        }

        var leftIndex = 0;
        var rightIndex = 0;
        var edits = 0;
        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            if (left[leftIndex] == right[rightIndex])
            {
                leftIndex++;
                rightIndex++;
                continue;
            }

            if (++edits > 1)
            {
                return false;
            }

            if (left.Length == right.Length)
            {
                if (leftIndex + 1 < left.Length
                    && rightIndex + 1 < right.Length
                    && left[leftIndex] == right[rightIndex + 1]
                    && left[leftIndex + 1] == right[rightIndex])
                {
                    leftIndex += 2;
                    rightIndex += 2;
                }
                else
                {
                    leftIndex++;
                    rightIndex++;
                }
            }
            else if (left.Length < right.Length)
            {
                rightIndex++;
            }
            else
            {
                leftIndex++;
            }
        }

        if (leftIndex < left.Length || rightIndex < right.Length)
        {
            edits++;
        }

        return edits <= 1;
    }

    private static bool IsSensitiveAdminField(string fieldName)
        => fieldName.Contains("password", StringComparison.OrdinalIgnoreCase)
            || fieldName.Contains("secret", StringComparison.OrdinalIgnoreCase)
            || fieldName.Contains("token", StringComparison.OrdinalIgnoreCase)
            || fieldName.Contains("ip_address", StringComparison.OrdinalIgnoreCase)
            || fieldName.Contains("user_agent", StringComparison.OrdinalIgnoreCase);

    private static bool IsSupportedResource(string resource)
        => resource is "patients"
            or "appointments"
            or "encounters"
            or "medications"
            or "providers"
            or "labs"
            or "bills"
            or "facilities"
            or "roles"
            or "specialties"
            or "userspecialties"
            or "userroles"
            or "patientaccounts"
            or "authorization"
            or "tabs"
            or "users"
            or "portals"
            or "pharmacy"
            or "labqueue";

    private static string? ExtractSearchTerm(string message)
    {
        var explicitTerm = SearchTermRegex().Match(message);
        if (explicitTerm.Success)
        {
            return explicitTerm.Groups["term"].Value.Trim().Trim('"', '\'');
        }

        var searchIntent = SearchIntentRegex().Match(message);
        if (!searchIntent.Success)
        {
            return null;
        }

        var resource = Resources
            .SelectMany(item => item.Aliases)
            .OrderByDescending(alias => alias.Length)
            .Select(alias => Regex.Match(
                message,
                $@"\b{Regex.Escape(alias)}\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .FirstOrDefault(match => match.Success);
        if (resource is null || !resource.Success)
        {
            return null;
        }

        var tail = message[(resource.Index + resource.Length)..].Trim();
        tail = Regex.Replace(tail, @"^(?:for|by\s+name|named|called)\s+", string.Empty, RegexOptions.IgnoreCase);
        tail = tail.Trim('"', '\'', '.', ',', '?', '!');
        return tail.Length is > 0 and <= 200
            && !Regex.IsMatch(tail, @"^(?:all|today|this facility|in my facility)$", RegexOptions.IgnoreCase)
                ? tail
                : null;
    }

    [GeneratedRegex(@"\b(?:how many|count|total|number of)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CountIntentRegex();

    [GeneratedRegex(@"\b(?:list|show|display|include|with|data|records?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListIntentRegex();

    [GeneratedRegex(@"\b(?:create|add|update|edit|delete|remove|cancel|void|discontinue)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MutationIntentRegex();

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"\b(?:named|called|matching|containing|for)\s+(?<term>[^?.!,]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SearchTermRegex();

    [GeneratedRegex(@"\b(?:search|find)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SearchIntentRegex();

    [GeneratedRegex(@"\b(?:how many|count|total|list|show|display|search|find|data|records?)\b.*\b(?:data|records?|count|total|list|all)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnknownDataIntentRegex();

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex ResourceWordRegex();
}

public sealed record AiHospitalDataQuery(
    string Resource,
    bool IsCount,
    string? SearchTerm,
    DateTime? AppointmentDate,
    bool IsMutationIntent,
    bool IsSupportedResource,
    bool IncludeRecords);
