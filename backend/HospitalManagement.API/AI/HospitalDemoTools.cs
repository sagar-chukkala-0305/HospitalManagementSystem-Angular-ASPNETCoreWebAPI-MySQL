using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace HospitalManagement.API.AI;

[McpServerToolType]
public static class HospitalDemoTools
{
    private static readonly DemoPatient[] Patients =
    [
        new("DEMO-1001", "Jordan Example", "General Medicine"),
        new("DEMO-1002", "Taylor Sample", "Cardiology"),
        new("DEMO-1003", "Casey Demo", "Pediatrics")
    ];

    [McpServerTool, Description("Search synthetic demo patients by name. Never returns real hospital records.")]
    public static string search_demo_patients(
        [Description("A name or substring to search in the synthetic demo dataset.")] string name)
        => JsonSerializer.Serialize(Patients.Where(patient =>
            patient.Name.Contains(name, StringComparison.OrdinalIgnoreCase)));

    [McpServerTool, Description("Return synthetic appointments for a requested date in yyyy-MM-dd format.")]
    public static string list_demo_appointments(
        [Description("Date in yyyy-MM-dd format.")] string date)
    {
        if (!DateOnly.TryParse(date, out var appointmentDate))
        {
            throw new ArgumentException("Date must use yyyy-MM-dd format.", nameof(date));
        }

        var appointments = Patients.Select((patient, index) => new
        {
            appointmentId = $"DEMO-APPT-{index + 1:000}",
            patientId = patient.Id,
            patientName = patient.Name,
            appointmentDate = appointmentDate.ToString("yyyy-MM-dd"),
            appointmentTime = $"{9 + index * 2:00}:00",
            department = patient.Department,
            status = index == 1 ? "Needs confirmation" : "Confirmed"
        });

        return JsonSerializer.Serialize(appointments);
    }

    [McpServerTool, Description("Return synthetic medication examples for a demo patient ID.")]
    public static string get_demo_medications(
        [Description("Synthetic patient ID such as DEMO-1001.")] string patientId)
    {
        if (!Patients.Any(patient => patient.Id.Equals(patientId, StringComparison.OrdinalIgnoreCase)))
        {
            return """{"message":"No synthetic demo patient found for that ID."}""";
        }

        return """{"notice":"Synthetic training example only; not a prescription or medical advice.","medications":[{"name":"Example medication A","status":"Active"},{"name":"Example medication B","status":"Historical"}]}""";
    }

    public static string ExecuteOpenAiTool(string name, JsonElement arguments)
    {
        return name switch
        {
            "search_demo_patients" => search_demo_patients(
                arguments.GetProperty("name").GetString() ?? string.Empty),
            "list_demo_appointments" => list_demo_appointments(
                arguments.GetProperty("date").GetString() ?? string.Empty),
            "get_demo_medications" => get_demo_medications(
                arguments.GetProperty("patient_id").GetString() ?? string.Empty),
            _ => throw new ArgumentException("The requested AI tool is not available.", nameof(name))
        };
    }

    private sealed record DemoPatient(string Id, string Name, string Department);
}
