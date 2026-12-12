using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using Assembly = System.Reflection.Assembly;

namespace Search.ArchitectureTests;

public class SearchLayerTests
{
    private static readonly Assembly Domain = Search.Domain.AssemblyReference.Assembly;
    private static readonly Assembly Application = typeof(Search.Application.ISearchApplicationRoot).Assembly;
    private static readonly Assembly Api = Search.Api.SearchApiRoot.Assembly;
    private static readonly Assembly Infrastructure = Search.Infrastructure.AssemblyReference.Assembly;
    private static readonly Assembly DataTransfer = Search.DataTransfer.AssemblyReference.Assembly;
    private static readonly Assembly Integrations = Search.Integrations.AssemblyReference.Assembly;

    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(Domain, Application, Api, Infrastructure, DataTransfer, Integrations)
        .Build();

    [Fact]
    public void DomainLayer_Should_NotDependOnHigherLayers() =>
        LayerRules.DomainMustNotDependOn(
            Architecture, Domain, Application, Api, Infrastructure, DataTransfer, Integrations);

    [Fact]
    public void ApplicationLayer_Should_NotDependOnHigherLayers() =>
        LayerRules.ApplicationMustNotDependOn(
            Architecture, Application, Api, Infrastructure, DataTransfer, Integrations);

    [Fact]
    public void ApiLayer_Should_NotDependOnInfrastructure() =>
        LayerRules.ApiMustNotDependOn(Architecture, Api, Infrastructure, Integrations);

    [Fact]
    public void DataTransferLayer_Should_NotDependOnApiOrInfrastructure() =>
        LayerRules.AssemblyShouldNotDependOn(
            Architecture, "Search.DataTransfer", DataTransfer, Api, Infrastructure, Integrations);

    [Fact]
    public void IntegrationsLayer_Should_NotDependOnApiOrInfrastructure() =>
        LayerRules.AssemblyShouldNotDependOn(
            Architecture, "Search.Integrations", Integrations, Api, Infrastructure);
}
