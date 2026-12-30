namespace Domora.API.Tests.Infrastructure;

public sealed class ApiTestDatabaseTargetTests
{
    [Fact]
    public void Allows_domora_test_for_the_regular_safe_test_workflow()
    {
        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName("domora_test", null, null));
    }

    [Fact]
    public void Allows_only_the_exact_generated_database_for_an_explicit_migration_scenario()
    {
        const string databaseName = "domora_migration_test_0123456789abcdef0123456789abcdef";

        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up"));
        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "down"));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName("domora_test", databaseName, "up"));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, null));
    }

    [Theory]
    [InlineData("Domora")]
    [InlineData("postgres")]
    [InlineData("domora_migration_test_../Domora")]
    [InlineData("domora_migration_test_0123456789ABCDEF0123456789ABCDEF")]
    public void Rejects_protected_or_malformed_migration_database_names(string databaseName)
    {
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up"));
    }
}
