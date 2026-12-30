using Npgsql;

namespace Domora.API.Tests.Infrastructure;

internal static class ApiTestDatabaseTarget
{
    private const string MigrationDatabasePrefix = "domora_migration_test_";

    public static bool IsAllowedDatabaseName(
        string? databaseName,
        string? migrationDatabaseName,
        string? migrationScenario)
    {
        if (databaseName is null)
            return false;

        if (migrationDatabaseName is null)
            return string.Equals(databaseName, "domora_test", StringComparison.Ordinal);

        return IsGeneratedMigrationDatabaseName(migrationDatabaseName)
            && string.Equals(databaseName, migrationDatabaseName, StringComparison.Ordinal)
            && (string.Equals(migrationScenario, "up", StringComparison.Ordinal)
                || string.Equals(migrationScenario, "down", StringComparison.Ordinal));
    }

    public static void ValidateConnection(NpgsqlConnectionStringBuilder connectionStringBuilder)
    {
        var migrationDatabaseName = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_DATABASE");
        var migrationScenario = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_SCENARIO");

        if (!string.Equals(connectionStringBuilder.Host, "localhost", StringComparison.Ordinal)
            || connectionStringBuilder.Port != 5432
            || !string.Equals(connectionStringBuilder.Username, "domora_app", StringComparison.Ordinal)
            || !IsAllowedDatabaseName(
                connectionStringBuilder.Database,
                migrationDatabaseName,
                migrationScenario))
        {
            throw new InvalidOperationException(
                "API tests may only use domora_app on localhost:5432/domora_test or the exact verified disposable migration-test database.");
        }
    }

    private static bool IsGeneratedMigrationDatabaseName(string databaseName)
    {
        if (!databaseName.StartsWith(MigrationDatabasePrefix, StringComparison.Ordinal)
            || databaseName.Length != MigrationDatabasePrefix.Length + 32)
        {
            return false;
        }

        return databaseName.AsSpan(MigrationDatabasePrefix.Length)
            .IndexOfAnyExcept("0123456789abcdef") < 0;
    }
}
