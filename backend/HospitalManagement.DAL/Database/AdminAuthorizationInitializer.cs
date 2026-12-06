namespace HospitalManagement.DAL.Database;

public sealed class AdminAuthorizationInitializer
{
    private readonly AdminDbContext _database;

    public AdminAuthorizationInitializer(AdminDbContext database)
    {
        _database = database;
    }

    public async Task EnsureSeededAsync(CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);

        await using var schemaStream = typeof(AdminAuthorizationInitializer).Assembly.GetManifestResourceStream(
            "HospitalManagement.DAL.Database.AdminAuthorizationSeed.sql")
            ?? throw new InvalidOperationException("The admin authorization seed resource is missing.");
        using var reader = new StreamReader(schemaStream);
        var seedScript = await reader.ReadToEndAsync(cancellationToken);
        new MySql.Data.MySqlClient.MySqlScript(connection, seedScript).Execute();
    }
}
