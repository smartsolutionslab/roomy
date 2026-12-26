using NetArchTest.Rules;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Api;
using SmartSolutionsLab.Roomy.Identity.Api;
using SmartSolutionsLab.Roomy.Organization.Api;

namespace SmartSolutionsLab.Roomy.ArchitectureTests;

public sealed class EndpointDependencyTests
{
    [Theory]
    [InlineData(typeof(IdentityApiHost))]
    [InlineData(typeof(OrganizationApiHost))]
    [InlineData(typeof(AttendanceApiHost))]
    public void Endpoints_do_not_use_a_domain_repository(Type host)
    {
        var repositories = DomainRepositories();
        var endpoints = Types.InAssembly(host.Assembly)
            .That()
            .ResideInNamespace($"{host.Namespace}.Endpoints");

        repositories.ShouldNotBeEmpty();
        endpoints.GetTypes().ShouldNotBeEmpty();

        var result = endpoints.ShouldNot().HaveDependencyOnAny(repositories).GetResult();

        result.IsSuccessful.ShouldBeTrue(
            SharedKernelPurityTests.FailureMessage("endpoints read through an IQueryHandler, not a repository (ADR-0051)", result));
    }

    private static string[] DomainRepositories() =>
        RoomyAssemblies.All
            .Where(assembly => assembly.GetName().Name!.EndsWith(ArchitectureConventions.DomainSegment, StringComparison.Ordinal))
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsInterface && type.Name.EndsWith("Repository", StringComparison.Ordinal))
            .Select(type => type.FullName!)
            .ToArray();
}
