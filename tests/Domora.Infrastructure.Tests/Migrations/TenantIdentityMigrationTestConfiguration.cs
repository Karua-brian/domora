using Npgsql;

namespace Domora.Infrastructure.Tests.Migrations;

internal static class TenantIdentityMigrationTestConfiguration
{
    private const string Prefix = "domora_migration_test_";
    private static readonly string[] Modes = ["up", "down"];

    public static string RequireDatabaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            !System.Text.RegularExpressions.Regex.IsMatch(name, $"^{Prefix}[0-9a-f]{{32}}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            throw new InvalidOperationException("A wrapper-generated disposable migration-test database name is required.");
        return name;
    }

    public static string RequireMode(string? mode)
    {
        if (mode is null || !Modes.Contains(mode, StringComparer.Ordinal))
            throw new InvalidOperationException("Migration scenario must be explicitly set to 'up' or 'down'.");
        return mode;
    }

    public static string BuildApplicationConnection(string? restrictedConnection, string? databaseName)
    {
        var name = RequireDatabaseName(databaseName);
        if (string.IsNullOrWhiteSpace(restrictedConnection))
            throw new InvalidOperationException("Restricted DomoraTest application connection is required.");
        var builder = new NpgsqlConnectionStringBuilder(restrictedConnection);
        if (!string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase) || builder.Port != 5432 ||
            !string.Equals(builder.Username, "domora_app", StringComparison.Ordinal))
            throw new InvalidOperationException("Migration tests require domora_app on localhost:5432.");
        builder.Database = name;
        return builder.ConnectionString;
    }
}
