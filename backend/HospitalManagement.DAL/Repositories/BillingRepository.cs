using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Common;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class BillingRepository : IBillingRepository
{
    private const string SelectColumns = """
        SELECT b.bill_id, b.portal_id, b.facility_id, b.patient_id,
               CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
               b.encounter_id, e.encounter_date,
               CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name,
               e.appointment_id, a.appointment_date,
               b.bill_number, b.bill_date, b.subtotal, b.tax_amount, b.discount_amount,
               b.total_amount, b.amount_paid, b.balance_amount, b.status
        """;

    private const string FromSql = """
        FROM bills b
        INNER JOIN patients p
            ON p.patient_id = b.patient_id
            AND p.portal_id = b.portal_id
            AND p.facility_id = b.facility_id
        LEFT JOIN encounters e
            ON e.encounter_id = b.encounter_id
            AND e.portal_id = b.portal_id
            AND e.facility_id = b.facility_id
            AND e.patient_id = b.patient_id
        LEFT JOIN providers pr
            ON pr.provider_id = e.provider_id
            AND pr.portal_id = b.portal_id
            AND pr.facility_id = b.facility_id
        LEFT JOIN appointments a
            ON a.appointment_id = e.appointment_id
            AND a.portal_id = b.portal_id
            AND a.facility_id = b.facility_id
        """;

    private static readonly HashSet<string> AllowedStatuses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Draft",
            "Pending",
            "PartiallyPaid",
            "Paid"
        };

    private readonly AdminDbContext _database;

    public BillingRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<ApiResponse<BillingListResponseDTO>> GetBillsAsync(
        BillingListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<BillingListResponseDTO>.Fail(
                "The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        var filter = BuildFilter(searchTerm is not null);
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*)\n" + FromSql + "\n" + filter + ";";
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(
            await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns + "\n" + FromSql + "\n" + filter
            + "\nORDER BY b.bill_date DESC, b.bill_id DESC"
            + "\nLIMIT @pageSize OFFSET @offset;";
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var items = new List<BillingDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadBill(reader, facilityName));
        }

        return ApiResponse<BillingListResponseDTO>.Ok(
            new BillingListResponseDTO(items, totalCount, pageNumber, pageSize));
    }

    public async Task<ApiResponse<BillingDTO>> GetBillByIdAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<BillingDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns + "\n" + FromSql + "\n" + """
            WHERE b.bill_id = @billId
              AND b.portal_id = @portalId
              AND b.facility_id = @facilityId
            LIMIT 1;
            """;
        AddScopeParameters(command, portalId, facilityId);
        command.Parameters.AddWithValue("@billId", billId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ApiResponse<BillingDTO>.Ok(ReadBill(reader, facilityName))
            : ApiResponse<BillingDTO>.Fail("Bill not found in the selected facility.");
    }

    public async Task<ApiResponse<BillingOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        if (await GetFacilityNameAsync(portalId, facilityId, cancellationToken) is null)
        {
            return ApiResponse<BillingOptionsDTO>.Fail(
                "The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        var patients = new List<BillingOptionDTO>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT patient_id, medical_record_number,
                       CONCAT_WS(' ', first_name, last_name) AS patient_name
                FROM patients
                WHERE portal_id = @portalId
                  AND facility_id = @facilityId
                  AND is_active = 1
                ORDER BY last_name, first_name, patient_id;
                """;
            AddScopeParameters(command, portalId, facilityId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                patients.Add(new BillingOptionDTO(
                    reader.GetInt64(reader.GetOrdinal("patient_id")),
                    $"{reader.GetString(reader.GetOrdinal("medical_record_number"))} — " +
                    reader.GetString(reader.GetOrdinal("patient_name"))));
            }
        }

        var encounters = new List<BillingOptionDTO>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT e.encounter_id, e.patient_id, e.encounter_date,
                       CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
                       CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name
                FROM encounters e
                INNER JOIN patients p
                    ON p.patient_id = e.patient_id
                    AND p.portal_id = e.portal_id
                    AND p.facility_id = e.facility_id
                INNER JOIN providers pr
                    ON pr.provider_id = e.provider_id
                    AND pr.portal_id = e.portal_id
                    AND pr.facility_id = e.facility_id
                WHERE e.portal_id = @portalId
                  AND e.facility_id = @facilityId
                ORDER BY e.encounter_date DESC, e.encounter_id DESC;
                """;
            AddScopeParameters(command, portalId, facilityId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var encounterId = reader.GetInt64(reader.GetOrdinal("encounter_id"));
                var patientId = reader.GetInt64(reader.GetOrdinal("patient_id"));
                var encounterDate = reader.GetDateTime(reader.GetOrdinal("encounter_date"));
                var label = $"ENC-{encounterId} — {encounterDate:yyyy-MM-dd} — " +
                    $"{reader.GetString(reader.GetOrdinal("patient_name"))} / " +
                    reader.GetString(reader.GetOrdinal("provider_name"));
                encounters.Add(new BillingOptionDTO(encounterId, label, patientId));
            }
        }

        return ApiResponse<BillingOptionsDTO>.Ok(
            new BillingOptionsDTO(patients, encounters));
    }

    public async Task<ApiResponse<BillingDTO>> CreateBillAsync(
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<BillingDTO>.Fail(validationError);
        }

        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<BillingDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidateReferencesAsync(
            connection, request, null, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<BillingDTO>.Fail(referenceError);
        }

        if (await BillNumberExistsAsync(
            connection, request.PortalId, request.BillNumber.Trim(), null, cancellationToken))
        {
            return ApiResponse<BillingDTO>.Fail("A bill with this bill number already exists.");
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO bills
                (portal_id, facility_id, patient_id, encounter_id, bill_number, bill_date,
                 subtotal, tax_amount, discount_amount, total_amount, amount_paid,
                 balance_amount, status)
            VALUES
                (@portalId, @facilityId, @patientId, @encounterId, @billNumber, @billDate,
                 @subtotal, @taxAmount, @discountAmount, @totalAmount, @amountPaid,
                 @balanceAmount, @status);
            """;
        AddWriteParameters(command, request);
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            return ApiResponse<BillingDTO>.Fail("A bill with this bill number already exists.");
        }

        var created = await GetBillByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<BillingDTO>.Ok(created.Data, "Bill created successfully.")
            : ApiResponse<BillingDTO>.Fail("The bill was created but could not be loaded.");
    }

    public async Task<ApiResponse<BillingDTO>> UpdateBillAsync(
        long billId,
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<BillingDTO>.Fail(validationError);
        }

        var existing = await GetBillByIdAsync(
            billId, request.PortalId, request.FacilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (existing.Data.AmountPaid > 0
            || string.Equals(existing.Data.Status, "Paid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<BillingDTO>.Fail(
                "Bills with payments or a cancelled status cannot be edited.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidateReferencesAsync(
            connection, request, existing.Data.PatientId, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<BillingDTO>.Fail(referenceError);
        }

        if (await BillNumberExistsAsync(
            connection, request.PortalId, request.BillNumber.Trim(), billId, cancellationToken))
        {
            return ApiResponse<BillingDTO>.Fail("A bill with this bill number already exists.");
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE bills
            SET patient_id = @patientId,
                encounter_id = @encounterId,
                bill_number = @billNumber,
                bill_date = @billDate,
                subtotal = @subtotal,
                tax_amount = @taxAmount,
                discount_amount = @discountAmount,
                total_amount = @totalAmount,
                amount_paid = @amountPaid,
                balance_amount = @balanceAmount,
                status = @status
            WHERE bill_id = @billId
              AND portal_id = @portalId
              AND facility_id = @facilityId
              AND amount_paid = 0
              AND status NOT IN ('Paid', 'Cancelled');
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@billId", billId);
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            return ApiResponse<BillingDTO>.Fail("A bill with this bill number already exists.");
        }

        var updated = await GetBillByIdAsync(
            billId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<BillingDTO>.Ok(updated.Data, "Bill updated successfully.")
            : ApiResponse<BillingDTO>.Fail("The bill was updated but could not be loaded.");
    }

    public async Task<ApiResponse<BillingDTO>> CancelBillAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetBillByIdAsync(
            billId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<BillingDTO>.Ok(existing.Data, "Bill is already cancelled.");
        }
        if (existing.Data.AmountPaid > 0
            || string.Equals(existing.Data.Status, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<BillingDTO>.Fail(
                "Bills with payments cannot be cancelled; their financial history must be retained.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE bills
            SET status = 'Cancelled'
            WHERE bill_id = @billId
              AND portal_id = @portalId
              AND facility_id = @facilityId
              AND amount_paid = 0
              AND status NOT IN ('Paid', 'Cancelled');
            """;
        command.Parameters.AddWithValue("@billId", billId);
        AddScopeParameters(command, portalId, facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var cancelled = await GetBillByIdAsync(
            billId, portalId, facilityId, cancellationToken);
        return cancelled.Success && cancelled.Data is not null
            ? ApiResponse<BillingDTO>.Ok(
                cancelled.Data, "Bill cancelled; its financial history was retained.")
            : ApiResponse<BillingDTO>.Fail("The bill could not be cancelled.");
    }

    private async Task<string?> GetFacilityNameAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT facility_name
            FROM facilities
            WHERE facility_id = @facilityId
              AND portal_id = @portalId
              AND is_active = 1
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@facilityId", facilityId);
        command.Parameters.AddWithValue("@portalId", portalId);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    private static async Task<string?> ValidateReferencesAsync(
        MySqlConnection connection,
        BillingWriteRequestDTO request,
        long? existingPatientId,
        CancellationToken cancellationToken)
    {
        var patientActiveCondition = existingPatientId.HasValue
            ? "(is_active = 1 OR patient_id = @existingPatientId)"
            : "is_active = 1";
        var encounterValidation = request.EncounterId.HasValue
            ? """
                EXISTS(
                    SELECT 1 FROM encounters e
                    WHERE e.encounter_id = @encounterId
                      AND e.portal_id = @portalId
                      AND e.facility_id = @facilityId
                      AND e.patient_id = @patientId
                )
                """
            : "1";

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                EXISTS(
                    SELECT 1 FROM patients
                    WHERE patient_id = @patientId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND {patientActiveCondition}
                ) AS valid_patient,
                {encounterValidation} AS valid_encounter;
            """;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        if (request.EncounterId.HasValue)
        {
            command.Parameters.AddWithValue("@encounterId", request.EncounterId.Value);
        }
        if (existingPatientId.HasValue)
        {
            command.Parameters.AddWithValue("@existingPatientId", existingPatientId.Value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Billing references could not be validated.");
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_patient")))
        {
            return "Select an active patient from the selected facility.";
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_encounter")))
        {
            return "Select an encounter for the selected patient and facility.";
        }

        return null;
    }

    private static async Task<bool> BillNumberExistsAsync(
        MySqlConnection connection,
        long portalId,
        string billNumber,
        long? exceptBillId,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1 FROM bills
                WHERE portal_id = @portalId
                  AND bill_number = @billNumber
                  AND (@exceptBillId IS NULL OR bill_id <> @exceptBillId)
            );
            """;
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@billNumber", billNumber);
        command.Parameters.AddWithValue(
            "@exceptBillId", exceptBillId.HasValue ? exceptBillId.Value : DBNull.Value);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static string? ValidateWriteRequest(BillingWriteRequestDTO request)
    {
        if (string.IsNullOrWhiteSpace(request.BillNumber))
        {
            return "A bill number is required.";
        }
        if (request.BillDate == default)
        {
            return "A bill date is required.";
        }
        var status = AllowedStatuses.FirstOrDefault(
            allowed => string.Equals(allowed, request.Status.Trim(), StringComparison.OrdinalIgnoreCase));
        if (status is null)
        {
            return "Select Draft, Pending, PartiallyPaid, or Paid. Use the cancel action to retain history.";
        }
        if (request.Subtotal < 0 || request.TaxAmount < 0
            || request.DiscountAmount < 0 || request.AmountPaid < 0)
        {
            return "Billing amounts cannot be negative.";
        }
        if (HasMoreThanTwoDecimalPlaces(request.Subtotal)
            || HasMoreThanTwoDecimalPlaces(request.TaxAmount)
            || HasMoreThanTwoDecimalPlaces(request.DiscountAmount)
            || HasMoreThanTwoDecimalPlaces(request.AmountPaid))
        {
            return "Billing amounts cannot contain fractions of a cent.";
        }

        var total = request.Subtotal + request.TaxAmount - request.DiscountAmount;
        if (total < 0 || total > 9999999999.99m)
        {
            return total < 0
                ? "Discount cannot exceed subtotal plus tax."
                : "The bill total exceeds the supported maximum.";
        }
        if (request.AmountPaid > total)
        {
            return "Amount paid cannot exceed the bill total.";
        }

        if ((status == "Draft" || status == "Pending") && request.AmountPaid != 0)
        {
            return $"{status} bills cannot have a payment amount.";
        }
        if (status == "PartiallyPaid" && (request.AmountPaid <= 0 || request.AmountPaid >= total))
        {
            return "Partially paid bills must have a payment greater than zero and less than the total.";
        }
        if (status == "Paid" && (total <= 0 || request.AmountPaid != total))
        {
            return "Paid bills must have a positive total and an amount paid equal to that total.";
        }

        return null;
    }

    private static bool HasMoreThanTwoDecimalPlaces(decimal value)
        => decimal.Round(value, 2) != value;

    private static string BuildFilter(bool hasSearchTerm)
    {
        var filter = """
            WHERE b.portal_id = @portalId
              AND b.facility_id = @facilityId
            """;
        if (hasSearchTerm)
        {
            filter += "\n" + """
                AND (
                    CAST(b.bill_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR CAST(b.encounter_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR CAST(e.appointment_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR b.bill_number LIKE CONCAT('%', @searchTerm, '%')
                    OR p.medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                    OR p.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR p.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR b.status LIKE CONCAT('%', @searchTerm, '%')
                )
                """;
        }

        return filter;
    }

    private static void AddListParameters(
        MySqlCommand command,
        BillingListRequestDTO request,
        string? searchTerm)
    {
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        if (searchTerm is not null)
        {
            command.Parameters.AddWithValue("@searchTerm", searchTerm);
        }
    }

    private static void AddScopeParameters(MySqlCommand command, long portalId, long facilityId)
    {
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
    }

    private static void AddWriteParameters(
        MySqlCommand command,
        BillingWriteRequestDTO request)
    {
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        var total = request.Subtotal + request.TaxAmount - request.DiscountAmount;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue(
            "@encounterId", request.EncounterId.HasValue ? request.EncounterId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@billNumber", request.BillNumber.Trim());
        command.Parameters.AddWithValue("@billDate", request.BillDate);
        command.Parameters.AddWithValue("@subtotal", request.Subtotal);
        command.Parameters.AddWithValue("@taxAmount", request.TaxAmount);
        command.Parameters.AddWithValue("@discountAmount", request.DiscountAmount);
        command.Parameters.AddWithValue("@totalAmount", total);
        command.Parameters.AddWithValue("@amountPaid", request.AmountPaid);
        command.Parameters.AddWithValue("@balanceAmount", total - request.AmountPaid);
        command.Parameters.AddWithValue(
            "@status",
            AllowedStatuses.First(status =>
                string.Equals(status, request.Status.Trim(), StringComparison.OrdinalIgnoreCase)));
    }

    private static BillingDTO ReadBill(DbDataReader reader, string facilityName)
        => new(
            reader.GetInt64(reader.GetOrdinal("bill_id")),
            reader.GetInt64(reader.GetOrdinal("portal_id")),
            reader.GetInt64(reader.GetOrdinal("facility_id")),
            facilityName,
            reader.GetInt64(reader.GetOrdinal("patient_id")),
            reader.GetString(reader.GetOrdinal("patient_name")),
            ReadNullableInt64(reader, "encounter_id"),
            ReadNullableDate(reader, "encounter_date"),
            ReadNullableString(reader, "provider_name"),
            ReadNullableInt64(reader, "appointment_id"),
            ReadNullableDate(reader, "appointment_date"),
            reader.GetString(reader.GetOrdinal("bill_number")),
            reader.GetDateTime(reader.GetOrdinal("bill_date")),
            reader.GetDecimal(reader.GetOrdinal("subtotal")),
            reader.GetDecimal(reader.GetOrdinal("tax_amount")),
            reader.GetDecimal(reader.GetOrdinal("discount_amount")),
            reader.GetDecimal(reader.GetOrdinal("total_amount")),
            reader.GetDecimal(reader.GetOrdinal("amount_paid")),
            reader.GetDecimal(reader.GetOrdinal("balance_amount")),
            reader.GetString(reader.GetOrdinal("status")));

    private static long? ReadNullableInt64(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    private static DateTime? ReadNullableDate(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    private static string? ReadNullableString(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
