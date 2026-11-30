using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Architecture.Tests;

public sealed class ApplicationBoundaryTests
{
    private const string InfrastructureSuffix = ".Infrastructure";
    private const string WebApiGatewayAssemblyName = "WebApi.Gateway";
    private const string GameServerHostAssemblyName = "GameServer.Host";

    private static readonly string[] ForbiddenApplicationDependencies =
    [
        "Core.Infrastructure",
        "Identity.Kyc.Infrastructure",
        "Finance.Ledger.Infrastructure",
        "Games.Poker.Infrastructure",
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "StackExchange.Redis",
        WebApiGatewayAssemblyName,
        GameServerHostAssemblyName
    ];

    private static readonly string[] ForbiddenGatewayInfrastructureDependencies =
    [
        "Core.Infrastructure",
        "Identity.Kyc.Infrastructure",
        "Finance.Ledger.Infrastructure",
        "Games.Poker.Infrastructure"
    ];

    [Theory]
    [InlineData("Identity.Kyc.Application")]
    [InlineData("Finance.Ledger.Application")]
    [InlineData("Games.Poker.Application")]
    public void ApplicationLayer_ShouldNeverDependOnInfrastructureOrDeliveryHosts(string assemblyName)
    {
        Assembly assembly = Assembly.Load(assemblyName);

        TestResult ruleResult = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenApplicationDependencies)
            .GetResult();

        Assert.True(
            ruleResult.IsSuccessful,
            $"Violación BETA en {assemblyName}: {string.Join(", ", ruleResult.FailingTypeNames ?? [])}");

        string[] forbiddenReferences = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name =>
                name is not null &&
                (name.EndsWith(InfrastructureSuffix, StringComparison.Ordinal) ||
                 string.Equals(name, WebApiGatewayAssemblyName, StringComparison.Ordinal) ||
                 string.Equals(name, GameServerHostAssemblyName, StringComparison.Ordinal)))
            .Cast<string>()
            .ToArray();

        Assert.Empty(forbiddenReferences);
    }

    [Fact]
    public void WebApiGateway_ShouldNeverDependOnInfrastructureAssemblies()
    {
        Assembly gatewayAssembly = Assembly.Load(WebApiGatewayAssemblyName);

        TestResult ruleResult = Types.InAssembly(gatewayAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenGatewayInfrastructureDependencies)
            .GetResult();

        Assert.True(
            ruleResult.IsSuccessful,
            $"Violación BETA en {WebApiGatewayAssemblyName}: {string.Join(", ", ruleResult.FailingTypeNames ?? [])}");

        string[] infrastructureReferences = gatewayAssembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name is not null && name.EndsWith(InfrastructureSuffix, StringComparison.Ordinal))
            .Cast<string>()
            .ToArray();

        Assert.Empty(infrastructureReferences);
    }
}
