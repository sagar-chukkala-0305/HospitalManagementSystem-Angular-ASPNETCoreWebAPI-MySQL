using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Encounter;
using HospitalManagement.DTO.Laboratory;
using HospitalManagement.DTO.Medication;
using HospitalManagement.DTO.Patient;
using HospitalManagement.DTO.Provider;
using HospitalManagement.DTO.Workflow;

namespace HospitalManagement.API.AI;

public sealed class HospitalActionService(
    IPatientService patientService,
    IAppointmentService appointmentService,
    IEncounterService encounterService,
    IMedicationService medicationService,
    IProviderService providerService,
    ILaboratoryService laboratoryService,
    IBillingService billingService,
    IWorkRequestService workRequestService,
    AiPendingActionStore pendingActions) : IHospitalActionService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<AiActionPreview> PreviewAsync(
        AiActionRequest request,
        long userId,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeAndValidate(request);
        await ValidateTargetAsync(normalized, cancellationToken);
        return pendingActions.Add(CloneFields(normalized), userId);
    }

    public AiActionRequest? GetPending(Guid actionId, long userId)
        => pendingActions.Get(actionId, userId);

    public bool Consume(Guid actionId, long userId)
        => pendingActions.TryConsume(actionId, userId);

    public async Task<AiActionExecutionResponse> ExecuteAsync(
        AiActionRequest request,
        long userId,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeAndValidate(request);
        var recordId = normalized.RecordId;
        switch (normalized.Resource, normalized.Action)
        {
            case ("patients", "create"):
            {
                var patient = Deserialize<PatientDTO>(normalized.Fields);
                patient.PortalId = normalized.PortalId;
                patient.FacilityId = normalized.FacilityId;
                var result = await patientService.CreatePatientAsync(patient, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Patient created.", result.Data?.PatientId);
            }
            case ("patients", "update"):
            {
                var patient = Deserialize<PatientDTO>(normalized.Fields);
                patient.PatientId = recordId!.Value;
                patient.PortalId = normalized.PortalId;
                patient.FacilityId = normalized.FacilityId;
                var result = await patientService.UpdatePatientAsync(patient, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Patient updated.", recordId);
            }
            case ("patients", "delete"):
                EnsureSuccess((await patientService.DeletePatientAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Patient deactivated.", recordId);
            case ("appointments", "create"):
            {
                var appointment = Deserialize<AppointmentWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await appointmentService.CreateAppointmentAsync(appointment, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse(
                    "Appointment created.",
                    result.Data?.AppointmentId);
            }
            case ("appointments", "update"):
            {
                var appointment = Deserialize<AppointmentWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await appointmentService.UpdateAppointmentAsync(
                    recordId!.Value, appointment, cancellationToken)).Success);
                return new AiActionExecutionResponse("Appointment updated.", recordId);
            }
            case ("appointments", "delete"):
                EnsureSuccess((await appointmentService.CancelAppointmentAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Appointment cancelled.", recordId);
            case ("encounters", "create"):
            {
                var encounter = Deserialize<EncounterWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await encounterService.CreateEncounterAsync(encounter, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Encounter created.", result.Data?.EncounterId);
            }
            case ("encounters", "update"):
            {
                var encounter = Deserialize<EncounterWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await encounterService.UpdateEncounterAsync(
                    recordId!.Value, encounter, cancellationToken)).Success);
                return new AiActionExecutionResponse("Encounter updated.", recordId);
            }
            case ("encounters", "delete"):
                EnsureSuccess((await encounterService.VoidEncounterAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Encounter voided.", recordId);
            case ("medications", "create"):
            {
                var medication = Deserialize<MedicationWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await medicationService.CreateMedicationAsync(medication, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Medication created.", result.Data?.MedicationId);
            }
            case ("medications", "update"):
            {
                var medication = Deserialize<MedicationWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await medicationService.UpdateMedicationAsync(
                    recordId!.Value, medication, cancellationToken)).Success);
                return new AiActionExecutionResponse("Medication updated.", recordId);
            }
            case ("medications", "delete"):
                EnsureSuccess((await medicationService.DiscontinueMedicationAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Medication discontinued.", recordId);
            case ("providers", "create"):
            {
                var provider = Deserialize<ProviderWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await providerService.CreateProviderAsync(provider, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Provider created.", result.Data?.ProviderId);
            }
            case ("providers", "update"):
            {
                var provider = Deserialize<ProviderWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await providerService.UpdateProviderAsync(
                    recordId!.Value, provider, cancellationToken)).Success);
                return new AiActionExecutionResponse("Provider updated.", recordId);
            }
            case ("providers", "delete"):
                EnsureSuccess((await providerService.DeactivateProviderAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Provider deactivated.", recordId);
            case ("labs", "create"):
            {
                var lab = Deserialize<LaboratoryWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await laboratoryService.CreateLaboratoryAsync(lab, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Laboratory order created.", result.Data?.LabId);
            }
            case ("labs", "update"):
            {
                var lab = Deserialize<LaboratoryWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await laboratoryService.UpdateLaboratoryAsync(
                    recordId!.Value, lab, cancellationToken)).Success);
                return new AiActionExecutionResponse("Laboratory order updated.", recordId);
            }
            case ("labs", "delete"):
                EnsureSuccess((await laboratoryService.CancelLaboratoryAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Laboratory order cancelled.", recordId);
            case ("bills", "create"):
            {
                var bill = Deserialize<BillingWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                var result = await billingService.CreateBillAsync(bill, cancellationToken);
                EnsureSuccess(result.Success);
                return new AiActionExecutionResponse("Bill created.", result.Data?.BillId);
            }
            case ("bills", "update"):
            {
                var bill = Deserialize<BillingWriteRequestDTO>(normalized.Fields) with
                {
                    PortalId = normalized.PortalId,
                    FacilityId = normalized.FacilityId
                };
                EnsureSuccess((await billingService.UpdateBillAsync(
                    recordId!.Value, bill, cancellationToken)).Success);
                return new AiActionExecutionResponse("Bill updated.", recordId);
            }
            case ("bills", "delete"):
                EnsureSuccess((await billingService.CancelBillAsync(
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    cancellationToken)).Success);
                return new AiActionExecutionResponse("Bill cancelled.", recordId);
            case ("pharmacy", "create"):
            case ("labqueue", "create"):
            {
                var queue = normalized.Resource == "pharmacy" ? "pharmacy" : "laboratory";
                var workRequest = Deserialize<CreateWorkRequestDTO>(normalized.Fields);
                workRequest.PortalId = normalized.PortalId;
                workRequest.FacilityId = normalized.FacilityId;
                var created = await workRequestService.CreateAsync(
                    queue, workRequest, userId, cancellationToken);
                return new AiActionExecutionResponse("Work request created.", created.RequestId);
            }
            case ("pharmacy", "update"):
            case ("labqueue", "update"):
            {
                var queue = normalized.Resource == "pharmacy" ? "pharmacy" : "laboratory";
                var status = Deserialize<UpdateWorkRequestStatusDTO>(normalized.Fields);
                Validate(status);
                var updated = await workRequestService.UpdateStatusAsync(
                    queue,
                    recordId!.Value,
                    normalized.PortalId,
                    normalized.FacilityId,
                    status.Status,
                    userId,
                    cancellationToken);
                return updated is null
                    ? throw new ArgumentException("The work request cannot be updated in its current state.")
                    : new AiActionExecutionResponse("Work request status updated.", recordId);
            }
            default:
                throw new NotSupportedException("AI changes are not supported for this resource.");
        }
    }

    private async Task ValidateTargetAsync(
        AiActionRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Action == "create")
        {
            switch (request.Resource)
            {
                case "patients":
                {
                    var patient = Deserialize<PatientDTO>(request.Fields);
                    if (string.IsNullOrWhiteSpace(patient.MedicalRecordNumber)
                        || string.IsNullOrWhiteSpace(patient.FirstName)
                        || string.IsNullOrWhiteSpace(patient.LastName))
                    {
                        throw new ArgumentException("A patient requires an MRN, first name, and last name.");
                    }
                    break;
                }
                case "appointments":
                    Validate(Deserialize<AppointmentWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "encounters":
                    Validate(Deserialize<EncounterWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "medications":
                    Validate(Deserialize<MedicationWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "providers":
                    Validate(Deserialize<ProviderWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "labs":
                    Validate(Deserialize<LaboratoryWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "bills":
                    Validate(Deserialize<BillingWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "pharmacy":
                case "labqueue":
                {
                    var workRequest = Deserialize<CreateWorkRequestDTO>(request.Fields);
                    workRequest.PortalId = request.PortalId;
                    workRequest.FacilityId = request.FacilityId;
                    Validate(workRequest);
                    break;
                }
            }
            return;
        }

        var id = request.RecordId!.Value;
        var exists = request.Resource switch
        {
            "patients" => (await patientService.GetPatientByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "appointments" => (await appointmentService.GetAppointmentByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "encounters" => (await encounterService.GetEncounterByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "medications" => (await medicationService.GetMedicationByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "providers" => (await providerService.GetProviderByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "labs" => (await laboratoryService.GetLaboratoryByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "bills" => (await billingService.GetBillByIdAsync(
                id, request.PortalId, request.FacilityId, cancellationToken)).Success,
            "pharmacy" or "labqueue" => (await workRequestService.GetAllAsync(
                request.Resource == "pharmacy" ? "pharmacy" : "laboratory",
                request.PortalId,
                request.FacilityId,
                null,
                cancellationToken)).Any(workRequest => workRequest.RequestId == id),
            _ => false
        };
        if (!exists)
        {
            throw new ArgumentException("The selected record was not found in this facility.");
        }

        if (request.Action == "update")
        {
            switch (request.Resource)
            {
                case "patients":
                {
                    var patient = Deserialize<PatientDTO>(request.Fields);
                    if (string.IsNullOrWhiteSpace(patient.MedicalRecordNumber)
                        || string.IsNullOrWhiteSpace(patient.FirstName)
                        || string.IsNullOrWhiteSpace(patient.LastName))
                    {
                        throw new ArgumentException("A patient requires an MRN, first name, and last name.");
                    }
                    break;
                }
                case "appointments":
                    Validate(Deserialize<AppointmentWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "encounters":
                    Validate(Deserialize<EncounterWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "medications":
                    Validate(Deserialize<MedicationWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "providers":
                    Validate(Deserialize<ProviderWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "labs":
                    Validate(Deserialize<LaboratoryWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "bills":
                    Validate(Deserialize<BillingWriteRequestDTO>(request.Fields) with
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    });
                    break;
                case "pharmacy":
                case "labqueue":
                    Validate(Deserialize<UpdateWorkRequestStatusDTO>(request.Fields));
                    break;
            }
        }
    }

    private static AiActionRequest NormalizeAndValidate(AiActionRequest request)
    {
        var resource = request.Resource.Trim().ToLowerInvariant();
        resource = resource switch
        {
            "patient" => "patients",
            "appointment" => "appointments",
            "encounter" => "encounters",
            "medication" or "prescription" or "prescriptions" => "medications",
            "provider" or "doctor" or "doctors" => "providers",
            "lab" or "laboratory" or "laboratories" => "labs",
            "bill" or "billing" => "bills",
            "pharmacy queue" => "pharmacy",
            "laboratory queue" or "lab queue" => "labqueue",
            _ => resource
        };
        var action = request.Action.Trim().ToLowerInvariant();
        action = action switch
        {
            "cancel" or "void" or "discontinue" or "deactivate" => "delete",
            _ => action
        };
        if (resource is not ("patients" or "appointments" or "encounters" or "medications" or "providers" or "labs" or "bills" or "pharmacy" or "labqueue")
            || action is not ("create" or "update" or "delete")
            || (resource is ("pharmacy" or "labqueue") && action == "delete")
            || request.PortalId <= 0
            || request.FacilityId <= 0
            || (action != "create" && request.RecordId is not > 0)
            || (action == "create" && request.RecordId.HasValue)
            || (action != "delete" && request.Fields?.ValueKind != JsonValueKind.Object))
        {
            throw new ArgumentException("Provide a supported resource, action, scope, and valid record fields.");
        }

        return request with { Resource = resource, Action = action };
    }

    private static AiActionRequest CloneFields(AiActionRequest request)
        => request.Fields.HasValue
            ? request with { Fields = request.Fields.Value.Clone() }
            : request;

    private static T Deserialize<T>(JsonElement? fields)
        => fields is { ValueKind: JsonValueKind.Object } value
            ? value.Deserialize<T>(JsonOptions)
                ?? throw new ArgumentException("The proposed record fields are invalid.")
            : throw new ArgumentException("Provide record fields as a JSON object.");

    private static void Validate(object value)
    {
        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            value,
            new ValidationContext(value),
            validationResults,
            validateAllProperties: true))
        {
            throw new ArgumentException("The proposed record does not pass validation.");
        }
    }

    private static void EnsureSuccess(bool success)
    {
        if (!success)
        {
            throw new ArgumentException("The hospital system rejected the proposed change.");
        }
    }
}
