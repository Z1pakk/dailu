using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using Assembly = System.Reflection.Assembly;

namespace AiCoach.ArchitectureTests;

public class AiCoachLayerTests
{
    private static readonly Assembly Domain = AiCoach.Domain.AssemblyReference.Assembly;
    private static readonly Assembly Application = AiCoach.Application.AssemblyReference.Assembly;
    private static readonly Assembly Api = AiCoach.Api.AssemblyReference.Assembly;
    private static readonly Assembly Infrastructure = AiCoach.Infrastructure.AssemblyReference.Assembly;
    private static readonly Assembly Integrations = AiCoach.Integrations.AssemblyReference.Assembly;

    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(Domain, Application, Api, Infrastructure, Integrations)
        .Build();

    [Fact]
    public void DomainLayer_Should_NotDependOnHigherLayers() =>
        LayerRules.DomainMustNotDependOn(
            Architecture, Domain, Application, Api, Infrastructure, Integrations);

    [Fact]
    public void ApplicationLayer_Should_NotDependOnHigherLayers() =>
        LayerRules.ApplicationMustNotDependOn(
            Architecture, Application, Api, Infrastructure, Integrations);

    [Fact]
    public void ApiLayer_Should_NotDependOnInfrastructure() =>
        LayerRules.ApiMustNotDependOn(Architecture, Api, Infrastructure, Integrations);

    [Fact]
    public void IntegrationsLayer_Should_NotDependOnApiOrInfrastructure() =>
        LayerRules.AssemblyShouldNotDependOn(
            Architecture, "AiCoach.Integrations", Integrations, Api, Infrastructure);
}
