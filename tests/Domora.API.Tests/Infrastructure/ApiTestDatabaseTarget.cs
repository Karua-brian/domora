using System.Security.Cryptography;
using System.Text;
using Npgsql;

namespace Domora.API.Tests.Infrastructure;

internal static class ApiTestDatabaseTarget
{
    private const string MigrationDatabasePrefix = "domora_migration_test_";

    public static bool IsAllowedDatabaseName(
        string? databaseName,
        string? migrationDatabaseName,
        string? migrationScenario,
        string? provisioningToken)
    {
        if (databaseName is null)
            return false;

        if (migrationDatabaseName is null)
            return provisioningToken is null
                && string.Equals(databaseName, "domora_test", StringComparison.Ordinal);

        return IsGeneratedMigrationDatabaseName(migrationDatabaseName)
            && string.Equals(databaseName, migrationDatabaseName, StringComparison.Ordinal)
            && (string.Equals(migrationScenario, "up", StringComparison.Ordinal)
                || string.Equals(migrationScenario, "down", StringComparison.Ordinal))
            && IsValidProvisioningToken(provisioningToken);
    }

    public static bool ValidateConnection(NpgsqlConnectionStringBuilder connectionStringBuilder)
    {
        var migrationDatabaseName = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_DATABASE");
        var migrationScenario = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_SCENARIO");
        var provisioningToken = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_PROVISIONING_TOKEN");

        if (!string.Equals(connectionStringBuilder.Host, "localhost", StringComparison.Ordinal)
            || connectionStringBuilder.Port != 5432
            || !string.Equals(connectionStringBuilder.Username, "domora_app", StringComparison.Ordinal)
            || !IsAllowedDatabaseName(
                connectionStringBuilder.Database,
                migrationDatabaseName,
                migrationScenario,
                provisioningToken))
        {
            throw new InvalidOperationException(
                "API tests may only use domora_app on localhost:5432/domora_test or the exact verified disposable migration-test database.");
        }

        return migrationDatabaseName is not null;
    }

    public static bool IsValidProvisioningMarker(string? provisioningToken, string? markerHash)
    {
        if (!IsValidProvisioningToken(provisioningToken)
            || markerHash is null
            || markerHash.Length != 64
            || markerHash.AsSpan().IndexOfAnyExcept("0123456789abcdef") >= 0)
        {
            return false;
        }

        var expectedHash = ComputeProvisioningMarkerHash(provisioningToken!);
        return string.Equals(expectedHash, markerHash, StringComparison.Ordinal);
    }

    public static string ComputeProvisioningMarkerHash(string provisioningToken)
    {
        if (!IsValidProvisioningToken(provisioningToken))
            throw new InvalidOperationException("Migration-test provisioning token is malformed.");

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(provisioningToken)))
            .ToLowerInvariant();
    }

    public static void ValidateProvisioningMarker(string? provisioningToken, string? markerHash)
    {
        if (!IsValidProvisioningMarker(provisioningToken, markerHash))
            throw new InvalidOperationException(
                "Disposable API test database provisioning marker is missing or invalid.");
    }

    public static async Task<string?> ReadProvisioningMarkerHashAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT token_hash FROM public.domora_migration_provisioning_marker WHERE id = 1";

        try
        {
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is string markerHash ? markerHash : null;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            return null;
        }
    }

    public static async Task RunAfterProvisioningValidationAsync(
        bool requiresProvisioningMarker,
        string? provisioningToken,
        string? markerHash,
        Func<Task> action)
    {
        if (requiresProvisioningMarker)
            ValidateProvisioningMarker(provisioningToken, markerHash);
        else if (provisioningToken is not null || markerHash is not null)
            throw new InvalidOperationException("Unexpected migration-test provisioning data for the standard test database.");

        await action();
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

    private static bool IsValidProvisioningToken(string? token) =>
        token is not null
        && token.Length == 32
        && token.AsSpan().IndexOfAnyExcept("0123456789abcdef") < 0;
}
