using Npgsql;

namespace Domora.Infrastructure.Tests.Migrations;

public sealed class TenantIdentityMigrationHarnessTests
{
    private const string ValidName = "domora_migration_test_0123456789abcdef0123456789abcdef";

    [Fact]
    public void Requires_wrapper_generated_database_name()
    {
        Assert.Equal(ValidName, TenantIdentityMigrationTestConfiguration.RequireDatabaseName(ValidName));
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.RequireDatabaseName(null));
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.RequireDatabaseName("domora_test"));
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.RequireDatabaseName("domora_migration_test_../../Domora"));
    }

    [Theory]
    [InlineData("up")]
    [InlineData("down")]
    public void Accepts_only_explicit_scenarios(string mode) =>
        Assert.Equal(mode, TenantIdentityMigrationTestConfiguration.RequireMode(mode));

    [Fact]
    public void Rejects_missing_or_invalid_scenario()
    {
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.RequireMode(null));
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.RequireMode("both"));
    }

    [Fact]
    public void Overrides_only_database_name_and_keeps_restricted_app_identity()
    {
        var baseline = new NpgsqlConnectionStringBuilder
        {
            Host = "localhost", Port = 5432, Username = "domora_app", Password = "not-logged-test-only", Database = "domora_test"
        }.ConnectionString;

        var result = new NpgsqlConnectionStringBuilder(
            TenantIdentityMigrationTestConfiguration.BuildApplicationConnection(baseline, ValidName));

        Assert.Equal(ValidName, result.Database);
        Assert.Equal("localhost", result.Host);
        Assert.Equal(5432, result.Port);
        Assert.Equal("domora_app", result.Username);
        Assert.Equal("not-logged-test-only", result.Password);
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.BuildApplicationConnection(null, ValidName));
        Assert.Throws<InvalidOperationException>(() => TenantIdentityMigrationTestConfiguration.BuildApplicationConnection(
            new NpgsqlConnectionStringBuilder { Host = "localhost", Port = 5432, Username = "postgres" }.ConnectionString, ValidName));
    }
}
