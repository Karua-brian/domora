namespace Domora.API.Tests.Infrastructure;

public sealed class ApiTestDatabaseTargetTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void Allows_domora_test_for_the_regular_safe_test_workflow()
    {
        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName("domora_test", null, null, null));
    }

    [Fact]
    public async Task Standard_test_database_path_runs_without_a_provisioning_marker()
    {
        var actionInvoked = false;

        await ApiTestDatabaseTarget.RunAfterProvisioningValidationAsync(
            false,
            null,
            null,
            () =>
            {
                actionInvoked = true;
                return Task.CompletedTask;
            });

        Assert.True(actionInvoked);
    }

    [Fact]
    public void Allows_valid_wrapper_handoff_for_the_exact_generated_database_and_explicit_scenario()
    {
        const string databaseName = "domora_migration_test_0123456789abcdef0123456789abcdef";

        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up", Token));
        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "down", Token));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName("domora_test", databaseName, "up", Token));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName("Domora", databaseName, "up", Token));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, null, Token));
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up", null));
    }

    [Theory]
    [InlineData("Domora")]
    [InlineData("postgres")]
    [InlineData("domora_migration_test_../Domora")]
    [InlineData("domora_migration_test_0123456789ABCDEF0123456789ABCDEF")]
    public void Rejects_protected_or_malformed_migration_database_names(string databaseName)
    {
        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up", Token));
    }

    [Fact]
    public void Missing_marker_is_rejected()
    {
        Assert.False(ApiTestDatabaseTarget.IsValidProvisioningMarker(Token, null));
    }

    [Fact]
    public void Missing_provisioning_token_is_rejected_for_disposable_database()
    {
        const string databaseName = "domora_migration_test_0123456789abcdef0123456789abcdef";

        Assert.False(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up", null));
    }

    [Fact]
    public void Incorrect_token_is_rejected()
    {
        var markerHash = ApiTestDatabaseTarget.ComputeProvisioningMarkerHash(Token);

        Assert.False(ApiTestDatabaseTarget.IsValidProvisioningMarker(
            "fedcba9876543210fedcba9876543210", markerHash));
    }

    [Fact]
    public async Task Matching_database_name_without_a_valid_marker_is_rejected_before_migration()
    {
        const string databaseName = "domora_migration_test_0123456789abcdef0123456789abcdef";
        Assert.True(ApiTestDatabaseTarget.IsAllowedDatabaseName(databaseName, databaseName, "up", Token));

        var migrationInvoked = false;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApiTestDatabaseTarget.RunAfterProvisioningValidationAsync(
                true,
                Token,
                null,
                () =>
                {
                    migrationInvoked = true;
                    return Task.CompletedTask;
                }));

        Assert.NotNull(exception);
        Assert.False(migrationInvoked);
    }

    [Fact]
    public async Task Matching_marker_allows_migration_action()
    {
        var markerHash = ApiTestDatabaseTarget.ComputeProvisioningMarkerHash(Token);
        var migrationInvoked = false;

        await ApiTestDatabaseTarget.RunAfterProvisioningValidationAsync(
            true,
            Token,
            markerHash,
            () =>
            {
                migrationInvoked = true;
                return Task.CompletedTask;
            });

        Assert.True(migrationInvoked);
    }
}
