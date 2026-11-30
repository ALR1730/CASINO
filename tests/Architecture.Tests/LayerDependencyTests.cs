using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Architecture.Tests;

public sealed class LayerDependencyTests
{
    private static readonly string[] ForbiddenDomainDependencies =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "StackExchange.Redis",
        "Amazon.GameLift",
        "WebApi.Gateway",
        "GameServer.Host",
        "Core.Infrastructure"
    ];

    [Theory]
    [InlineData("Core.Domain")]
    [InlineData("Identity.Kyc.Domain")]
    [InlineData("Finance.Ledger.Domain")]
    [InlineData("Games.Poker.Domain")]
    public void DomainLayer_ShouldNeverDependOnInfrastructureOrDelivery(string assemblyName)
    {
        Assembly assembly = Assembly.Load(assemblyName);

        TestResult result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenDomainDependencies)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Violación BETA detectada en {assemblyName}: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void WebApiGateway_ShouldNotDependDirectlyOnNpgsqlOrRedis()
    {
        Assembly webApiAssembly = Assembly.Load("WebApi.Gateway");

        TestResult result = Types.InAssembly(webApiAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Npgsql", "StackExchange.Redis")
            .GetResult();

        Assert.True(result.IsSuccessful, "WebApi.Gateway no puede saltar la capa Application.");
    }
}
