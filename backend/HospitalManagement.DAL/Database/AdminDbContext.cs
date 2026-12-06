using MySql.Data.MySqlClient;
using System.Text.RegularExpressions;

namespace HospitalManagement.DAL.Database;

public class AdminDbContext
{
    private readonly string _connectionString;

    public AdminDbContext(string connectionString)
    {
        _connectionString = connectionString;
    }

    public MySqlConnection CreateConnection() => new MySqlConnection(_connectionString);

    public async Task<MySqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    public async Task<MySqlConnection> OpenPortalConnectionAsync(
        long? portalId,
        CancellationToken cancellationToken = default)
    {
        var databaseName = await ResolvePortalDatabaseAsync(portalId, cancellationToken);
        var builder = new MySqlConnectionStringBuilder(_connectionString)
        {
            Database = databaseName
        };
        var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    public async Task ProvisionPortalDatabaseAsync(
        string databaseName,
        CancellationToken cancellationToken = default)
    {
        if (!Regex.IsMatch(databaseName, "^[A-Za-z0-9_]{1,64}$"))
        {
            throw new ArgumentException("The portal database name is invalid.", nameof(databaseName));
        }

        using (var connection = await OpenConnectionAsync(cancellationToken))
        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                $"CREATE DATABASE IF NOT EXISTS `{databaseName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        var connectionStringBuilder = new MySqlConnectionStringBuilder(_connectionString)
        {
            Database = databaseName
        };
        using var portalConnection = new MySqlConnection(connectionStringBuilder.ConnectionString);
        await portalConnection.OpenAsync(cancellationToken);

        using var schemaStream = typeof(AdminDbContext).Assembly.GetManifestResourceStream(
            "HospitalManagement.DAL.Database.PortalSchema.sql")
            ?? throw new InvalidOperationException("The portal database schema resource is missing.");
        using var schemaReader = new StreamReader(schemaStream);
        var schema = await schemaReader.ReadToEndAsync(cancellationToken);
        var script = new MySqlScript(portalConnection, schema);
        script.Execute();
    }

    public async Task EnsurePortalSchemaUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var portalDatabases = new List<(long PortalId, string DatabaseName)>();
        using (var connection = await OpenConnectionAsync(cancellationToken))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT portal_id, database_name
                FROM portals
                WHERE is_active = 1
                ORDER BY portal_id;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                portalDatabases.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        foreach (var (portalId, databaseName) in portalDatabases)
        {
            if (!Regex.IsMatch(databaseName, "^[A-Za-z0-9_]{1,64}$"))
            {
                throw new InvalidOperationException(
                    $"Portal {portalId} has an invalid database name.");
            }

            var builder = new MySqlConnectionStringBuilder(_connectionString)
            {
                Database = databaseName
            };
            using var portalConnection = new MySqlConnection(builder.ConnectionString);
            await portalConnection.OpenAsync(cancellationToken);
            await EnsureLaboratoryTableSchemaAsync(
                portalConnection, portalId, cancellationToken);
            await EnsureBillingTableSchemaAsync(
                portalConnection, portalId, cancellationToken);
            await EnsureWorkQueueSchemaAsync(portalConnection, cancellationToken);
        }
    }

    private static async Task EnsureWorkQueueSchemaAsync(
        MySqlConnection connection,
        CancellationToken cancellationToken)
    {
        using var schemaStream = typeof(AdminDbContext).Assembly.GetManifestResourceStream(
            "HospitalManagement.DAL.Database.WorkQueueSchema.sql")
            ?? throw new InvalidOperationException("The work queue schema resource is missing.");
        using var schemaReader = new StreamReader(schemaStream);
        var schema = await schemaReader.ReadToEndAsync(cancellationToken);
        new MySqlScript(connection, schema).Execute();
    }

    public async Task EnsureAdminSchemaUpdatesAsync(CancellationToken cancellationToken = default)
    {
        using var connection = await OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM information_schema.columns
                WHERE table_schema = DATABASE()
                  AND table_name = 'users'
                  AND column_name = 'portal_id'
            );
            """;
        if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
        {
            await ExecuteSchemaCommandAsync(
                connection,
                "ALTER TABLE users ADD COLUMN portal_id INT NULL AFTER phone;",
                cancellationToken);
        }

        await ExecuteSchemaCommandAsync(connection, """
            CREATE TABLE IF NOT EXISTS patient_accounts (
                patient_account_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                user_id BIGINT UNSIGNED NOT NULL,
                portal_id BIGINT UNSIGNED NOT NULL,
                facility_id BIGINT UNSIGNED NOT NULL,
                patient_id BIGINT UNSIGNED NOT NULL,
                PRIMARY KEY (patient_account_id),
                UNIQUE KEY uq_patient_accounts_user_portal (user_id, portal_id),
                UNIQUE KEY uq_patient_accounts_patient_portal (portal_id, patient_id),
                KEY ix_patient_accounts_portal_facility (portal_id, facility_id)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
            """, cancellationToken);
    }

    private static async Task EnsureBillingTableSchemaAsync(
        MySqlConnection connection,
        long portalId,
        CancellationToken cancellationToken)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM information_schema.tables
                    WHERE table_schema = DATABASE()
                      AND table_name = 'bills'
                );
                """;
            if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
            {
                throw new InvalidOperationException(
                    "The active portal database does not contain the bills table.");
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM information_schema.columns
                    WHERE table_schema = DATABASE()
                      AND table_name = 'bills'
                      AND column_name = 'portal_id'
                );
                """;
            if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
            {
                await ExecuteSchemaCommandAsync(
                    connection,
                    "ALTER TABLE bills ADD COLUMN portal_id BIGINT UNSIGNED NULL AFTER bill_id;",
                    cancellationToken);
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                UPDATE bills
                SET portal_id = @portalId
                WHERE portal_id IS NULL;
                """;
            command.Parameters.AddWithValue("@portalId", portalId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM bills WHERE portal_id IS NULL;";
            if (Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new InvalidOperationException(
                    "Some bills could not be assigned to their portal.");
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT is_nullable
                FROM information_schema.columns
                WHERE table_schema = DATABASE()
                  AND table_name = 'bills'
                  AND column_name = 'portal_id'
                LIMIT 1;
                """;
            var value = await command.ExecuteScalarAsync(cancellationToken);
            if (string.Equals(Convert.ToString(value), "YES", StringComparison.OrdinalIgnoreCase))
            {
                await ExecuteSchemaCommandAsync(
                    connection,
                    "ALTER TABLE bills MODIFY COLUMN portal_id BIGINT UNSIGNED NOT NULL;",
                    cancellationToken);
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM information_schema.statistics
                    WHERE table_schema = DATABASE()
                      AND table_name = 'bills'
                      AND index_name = 'ix_bills_portal_facility_date'
                );
                """;
            if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
            {
                await ExecuteSchemaCommandAsync(
                    connection,
                    "CREATE INDEX ix_bills_portal_facility_date ON bills (portal_id, facility_id, bill_date);",
                    cancellationToken);
            }
        }
    }

    private static async Task EnsureLaboratoryTableSchemaAsync(
        MySqlConnection connection,
        long portalId,
        CancellationToken cancellationToken)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM information_schema.tables
                    WHERE table_schema = DATABASE()
                      AND table_name = 'labs'
                );
                """;
            if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
            {
                throw new InvalidOperationException(
                    "The active portal database does not contain the labs table.");
            }
        }

        await EnsureLaboratoryColumnAsync(
            connection, "portal_id", "BIGINT UNSIGNED NULL", cancellationToken);
        await EnsureLaboratoryColumnAsync(
            connection, "facility_id", "BIGINT UNSIGNED NULL", cancellationToken);
        await EnsureLaboratoryColumnAsync(
            connection, "appointment_id", "BIGINT UNSIGNED NULL", cancellationToken);
        await EnsureLaboratoryColumnAsync(
            connection, "created_on", "DATETIME NULL", cancellationToken);
        await EnsureLaboratoryColumnAsync(
            connection, "updated_on", "DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP",
            cancellationToken);

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                UPDATE labs l
                INNER JOIN patients p ON p.patient_id = l.patient_id
                SET l.portal_id = COALESCE(l.portal_id, @portalId),
                    l.facility_id = COALESCE(l.facility_id, p.facility_id)
                WHERE l.portal_id IS NULL OR l.facility_id IS NULL;
                """;
            command.Parameters.AddWithValue("@portalId", portalId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                UPDATE labs
                SET created_on = CURRENT_TIMESTAMP
                WHERE created_on IS NULL;
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*)
                FROM labs
                WHERE portal_id IS NULL
                   OR facility_id IS NULL
                   OR created_on IS NULL;
                """;
            if (Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new InvalidOperationException(
                    "Some laboratory records could not be assigned to their patient facility.");
            }
        }

        if (await IsColumnNullableAsync(connection, "portal_id", cancellationToken))
        {
            await ExecuteSchemaCommandAsync(
                connection,
                "ALTER TABLE labs MODIFY COLUMN portal_id BIGINT UNSIGNED NOT NULL;",
                cancellationToken);
        }
        if (await IsColumnNullableAsync(connection, "facility_id", cancellationToken))
        {
            await ExecuteSchemaCommandAsync(
                connection,
                "ALTER TABLE labs MODIFY COLUMN facility_id BIGINT UNSIGNED NOT NULL;",
                cancellationToken);
        }
        if (await IsColumnNullableAsync(connection, "created_on", cancellationToken))
        {
            await ExecuteSchemaCommandAsync(
                connection,
                "ALTER TABLE labs MODIFY COLUMN created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP;",
                cancellationToken);
        }

        await EnsureLaboratoryIndexAsync(
            connection,
            "ix_labs_portal_facility_order",
            "CREATE INDEX ix_labs_portal_facility_order ON labs (portal_id, facility_id, order_date);",
            cancellationToken);
        await EnsureLaboratoryIndexAsync(
            connection,
            "ix_labs_appointment",
            "CREATE INDEX ix_labs_appointment ON labs (appointment_id);",
            cancellationToken);
    }

    private static async Task EnsureLaboratoryColumnAsync(
        MySqlConnection connection,
        string columnName,
        string definition,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM information_schema.columns
                WHERE table_schema = DATABASE()
                  AND table_name = 'labs'
                  AND column_name = @columnName
            );
            """;
        command.Parameters.AddWithValue("@columnName", columnName);
        if (Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
        {
            return;
        }

        await ExecuteSchemaCommandAsync(
            connection, $"ALTER TABLE labs ADD COLUMN {columnName} {definition};",
            cancellationToken);
    }

    private static async Task<bool> IsColumnNullableAsync(
        MySqlConnection connection,
        string columnName,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT is_nullable
            FROM information_schema.columns
            WHERE table_schema = DATABASE()
              AND table_name = 'labs'
              AND column_name = @columnName
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@columnName", columnName);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return string.Equals(Convert.ToString(value), "YES", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task EnsureLaboratoryIndexAsync(
        MySqlConnection connection,
        string indexName,
        string createSql,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM information_schema.statistics
                WHERE table_schema = DATABASE()
                  AND table_name = 'labs'
                  AND index_name = @indexName
            );
            """;
        command.Parameters.AddWithValue("@indexName", indexName);
        if (Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
        {
            return;
        }

        await ExecuteSchemaCommandAsync(connection, createSql, cancellationToken);
    }

    private static async Task ExecuteSchemaCommandAsync(
        MySqlConnection connection,
        string commandText,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<string> ResolvePortalDatabaseAsync(
        long? portalId,
        CancellationToken cancellationToken)
    {
        using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        using var command = connection.CreateCommand();
        if (portalId.HasValue)
        {
            command.CommandText = """
                SELECT database_name
                FROM portals
                WHERE portal_id = @portalId AND is_active = 1
                LIMIT 1;
                """;
            command.Parameters.AddWithValue("@portalId", portalId.Value);

            var databaseName = await command.ExecuteScalarAsync(cancellationToken);
            return databaseName as string
                ?? throw new KeyNotFoundException("The selected portal is not active or does not exist.");
        }

        command.CommandText = """
            SELECT database_name
            FROM portals
            WHERE is_active = 1
            ORDER BY portal_id
            LIMIT 2;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new KeyNotFoundException("No active portal is configured.");
        }

        var defaultDatabase = reader.GetString(reader.GetOrdinal("database_name"));
        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("A portal ID is required when multiple portals are active.");
        }

        return defaultDatabase;
    }
}