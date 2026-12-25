using FsCheck;
using FsCheck.Xunit;
using Library.Api.Endpoints;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Data;
using Library.Worker;
using NetArchTest.Rules;
using Xunit;

namespace Library.Tests;

public class PropertyBasedAndArchitectureTests
{
    // ==================== PROPERTY-BASED TESTS (FsCheck) ====================

    [Property(MaxTest = 100)]
    public Property LogSanitizer_Clean_NeverContainsCrOrLf_AndNeverExceedsMaxLength(string? rawInput, PositiveInt maxLen)
    {
        var limit = Math.Min(maxLen.Get, 512);
        var cleaned = LogSanitizer.Clean(rawInput, limit);

        var noCr = !cleaned.Contains('\r');
        var noLf = !cleaned.Contains('\n');
        var withinLimit = cleaned.Length <= limit;

        return (noCr && noLf && withinLimit).ToProperty();
    }

    [Property(MaxTest = 50)]
    public Property RabbitMqTopology_GetSignalRUserGroup_AlwaysMatchesFormat(Guid userId)
    {
        var group = RabbitMqTopology.GetSignalRUserGroup(userId);
        return (group.StartsWith("user:", StringComparison.Ordinal) && group.EndsWith(userId.ToString("D"), StringComparison.Ordinal)).ToProperty();
    }

    [Property(MaxTest = 50)]
    public Property RabbitMqTopology_GetDeadLetterQueue_AlwaysEndsWithDlqSuffix(NonEmptyString queueName)
    {
        var dlq = RabbitMqTopology.GetDeadLetterQueue(queueName.Get);
        return dlq.EndsWith(RabbitMqTopology.DeadLetterQueueSuffix, StringComparison.Ordinal).ToProperty();
    }

    // ==================== ARCHITECTURE TESTS (NetArchTest.Rules) ====================

    [Fact]
    public void Architecture_LibraryContracts_ShouldNotDependOnHigherLayers()
    {
        var result = Types.InAssembly(typeof(RabbitMqTopology).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Library.Data", "Library.Api", "Library.Worker", "Library.WebClient")
            .GetResult();

        Assert.True(result.IsSuccessful, $"Library.Contracts violated layer boundary: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    [Fact]
    public void Architecture_LibraryData_ShouldNotDependOnApiWorkerOrWebClient()
    {
        var result = Types.InAssembly(typeof(LibraryDbContext).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Library.Api", "Library.Worker", "Library.WebClient")
            .GetResult();

        Assert.True(result.IsSuccessful, $"Library.Data violated layer boundary: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    [Fact]
    public void Architecture_LibraryWorker_ShouldNotDependOnApiOrWebClient()
    {
        var result = Types.InAssembly(typeof(HoldExpirationSweeper).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Library.Api", "Library.WebClient")
            .GetResult();

        Assert.True(result.IsSuccessful, $"Library.Worker violated microservice boundary: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    [Fact]
    public void Architecture_LibraryApi_ShouldNotDependOnWorkerOrWebClient()
    {
        var result = Types.InAssembly(typeof(BookEndpoints).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Library.Worker", "Library.WebClient")
            .GetResult();

        Assert.True(result.IsSuccessful, $"Library.Api violated microservice boundary: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }
}
