using System.Data.Common;
using System.Text.Json;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Repositories;

public sealed class PortalResourceRepository : IPortalResourceRepository
{
    private sealed record ResourceDefinition(
        string Table,
        string IdColumn,
        string[] Columns,
        string[] WritableColumns,
        string[] SearchColumns,
        string? DeleteColumn,
        string? DeleteValue,
        bool PortalScoped = true);

    private static readonly IReadOnlyDictionary<string, ResourceDefinition> Resources =
        new Dictionary<string, ResourceDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["providers"] = new(
                "providers", "provider_id",
                ["provider_id", "portal_id", "facility_id", "first_name", "last_name", "specialty", "npi", "phone", "email", "is_active", "created_on", "updated_on"],
                ["facility_id", "first_name", "last_name", "specialty", "npi", "phone", "email", "is_active"],
                ["first_name", "last_name", "specialty", "email"],
                "is_active", "0"),
            ["appointments"] = new(
                "appointments", "appointment_id",
                ["appointment_id", "portal_id", "facility_id", "patient_id", "provider_id", "appointment_date", "appointment_type", "reason", "status", "notes", "created_on", "updated_on"],
                ["facility_id", "patient_id", "provider_id", "appointment_date", "appointment_type", "reason", "status", "notes"],
                ["appointment_type", "reason", "status"],
                "status", "'Cancelled'"),
            ["medications"] = new(
                "medications", "medication_id",
                ["medication_id", "portal_id", "patient_id", "provider_id", "medication_name", "strength", "dosage_form", "dose", "route", "frequency", "start_date", "end_date", "status", "created_on"],
                ["patient_id", "provider_id", "medication_name", "strength", "dosage_form", "dose", "route", "frequency", "start_date", "end_date", "status"],
                ["medication_name", "status"],
                "status", "'Discontinued'"),
            ["encounters"] = new(
                "encounters", "encounter_id",
                ["encounter_id", "portal_id", "facility_id", "patient_id", "provider_id", "appointment_id", "encounter_date", "chief_complaint", "diagnosis", "clinical_notes", "status", "created_on", "updated_on"],
                ["facility_id", "patient_id", "provider_id", "appointment_id", "encounter_date", "chief_complaint", "diagnosis", "clinical_notes", "status"],
                ["chief_complaint", "diagnosis", "status"], "status", "'Closed'"),
            ["labs"] = new(
                "labs", "lab_id",
                ["lab_id", "patient_id", "provider_id", "lab_name", "order_date", "result_date", "result_value", "units", "reference_range", "status", "notes"],
                ["patient_id", "provider_id", "lab_name", "order_date", "result_date", "result_value", "units", "reference_range", "status", "notes"],
                ["lab_name", "result_value", "status"], "status", "'Cancelled'", false),
            ["bills"] = new(
                "bills", "bill_id",
                ["bill_id", "facility_id", "patient_id", "encounter_id", "bill_number", "bill_date", "subtotal", "tax_amount", "discount_amount", "total_amount", "amount_paid", "balance_amount", "status"],
                ["facility_id", "patient_id", "encounter_id", "bill_number", "bill_date", "subtotal", "tax_amount", "discount_amount", "total_amount", "amount_paid", "balance_amount", "status"],
                ["bill_number", "status"], "status", "'Cancelled'", false)
        };

    private readonly AdminDbContext _database;

    public PortalResourceRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        long portalId,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        var filter = definition.PortalScoped ? "portal_id = @portalId" : "1 = 1";
        if (definition.PortalScoped)
        {
            command.Parameters.AddWithValue("@portalId", portalId);
        }
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            filter += " AND (" + string.Join(" OR ", definition.SearchColumns
                .Select((column, index) => $"{column} LIKE @search{index}")) + ")";
            for (var index = 0; index < definition.SearchColumns.Length; index++)
            {
                command.Parameters.AddWithValue($"@search{index}", $"%{searchTerm.Trim()}%");
            }
        }

        command.CommandText =
            $"SELECT {string.Join(", ", definition.Columns)} FROM {definition.Table} " +
            $"WHERE {filter} ORDER BY {definition.IdColumn} DESC";
        var records = new List<AdminRecordDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(ReadRecord(reader, definition));
        }

        return records;
    }

    public async Task<AdminRecordDTO?> GetByIdAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        var portalFilter = definition.PortalScoped ? " AND portal_id = @portalId" : string.Empty;
        command.CommandText =
            $"SELECT {string.Join(", ", definition.Columns)} FROM {definition.Table} " +
            $"WHERE {definition.IdColumn} = @id{portalFilter} LIMIT 1";
        command.Parameters.AddWithValue("@id", id);
        if (definition.PortalScoped)
        {
            command.Parameters.AddWithValue("@portalId", portalId);
        }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadRecord(reader, definition) : null;
    }

    public async Task<long> CreateAsync(
        string resource,
        long portalId,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        var fields = GetWritableFields(definition, request);
        if (definition.PortalScoped)
        {
            fields.Insert(0, ("portal_id", (object?)portalId));
        }
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText =
            $"INSERT INTO {definition.Table} ({string.Join(", ", fields.Select(field => field.Column))}) " +
            $"VALUES ({string.Join(", ", fields.Select((_, index) => $"@value{index}"))})";
        AddFieldParameters(command, fields);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdateAsync(
        string resource,
        long portalId,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        var fields = GetWritableFields(definition, request);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        var portalFilter = definition.PortalScoped ? " AND portal_id = @portalId" : string.Empty;
        command.CommandText =
            $"UPDATE {definition.Table} SET " +
            string.Join(", ", fields.Select((field, index) => $"{field.Column} = @value{index}")) +
            $" WHERE {definition.IdColumn} = @id{portalFilter}";
        AddFieldParameters(command, fields);
        command.Parameters.AddWithValue("@id", id);
        if (definition.PortalScoped)
        {
            command.Parameters.AddWithValue("@portalId", portalId);
        }
        if (await command.ExecuteNonQueryAsync(cancellationToken) > 0)
        {
            return true;
        }

        return await GetByIdAsync(resource, portalId, id, cancellationToken) is not null;
    }

    public async Task<bool> DeleteAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        var portalFilter = definition.PortalScoped ? " AND portal_id = @portalId" : string.Empty;
        command.CommandText =
            $"UPDATE {definition.Table} SET {definition.DeleteColumn} = {definition.DeleteValue} " +
            $"WHERE {definition.IdColumn} = @id{portalFilter}";
        command.Parameters.AddWithValue("@id", id);
        if (definition.PortalScoped)
        {
            command.Parameters.AddWithValue("@portalId", portalId);
        }
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0
            || await GetByIdAsync(resource, portalId, id, cancellationToken) is not null;
    }

    private static ResourceDefinition GetDefinition(string resource)
        => Resources.TryGetValue(resource, out var definition)
            ? definition
            : throw new ArgumentException("Unsupported portal resource.", nameof(resource));

    private static List<(string Column, object? Value)> GetWritableFields(
        ResourceDefinition definition,
        AdminRecordRequestDTO request)
    {
        if (request.Fields.Count == 0)
        {
            throw new ArgumentException("At least one field is required.", nameof(request));
        }

        var fields = new List<(string Column, object? Value)>();
        foreach (var (name, value) in request.Fields)
        {
            var column = ToSnakeCase(name);
            if (!definition.WritableColumns.Contains(column, StringComparer.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Field '{name}' is not writable for this resource.", nameof(request));
            }

            fields.Add((column, ConvertJsonValue(value)));
        }

        return fields;
    }

    private static object? ConvertJsonValue(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetInt64(out var number) => number,
            JsonValueKind.Number => value.GetDecimal(),
            _ => throw new ArgumentException("Nested JSON values are not supported.")
        };

    private static string ToSnakeCase(string value)
    {
        var characters = new List<char>(value.Length + 4);
        foreach (var character in value)
        {
            if (char.IsUpper(character))
            {
                characters.Add('_');
                characters.Add(char.ToLowerInvariant(character));
            }
            else
            {
                characters.Add(char.ToLowerInvariant(character));
            }
        }

        return new string(characters.ToArray()).TrimStart('_');
    }

    private static void AddFieldParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        IReadOnlyList<(string Column, object? Value)> fields)
    {
        for (var index = 0; index < fields.Count; index++)
        {
            command.Parameters.AddWithValue($"@value{index}", fields[index].Value ?? DBNull.Value);
        }
    }

    private static AdminRecordDTO ReadRecord(DbDataReader reader, ResourceDefinition definition)
    {
        var fields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in definition.Columns)
        {
            var ordinal = reader.GetOrdinal(column);
            fields[column] = reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal);
        }

        return new AdminRecordDTO(Convert.ToInt64(fields[definition.IdColumn]), fields);
    }
}
