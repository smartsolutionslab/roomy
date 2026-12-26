using Shouldly;

namespace SmartSolutionsLab.Roomy.ArchitectureTests;

public sealed class NamespaceConventionTests
{
    [Fact]
    public void No_Roomy_library_declares_a_type_in_a_Microsoft_namespace()
    {
        RoomyAssemblies.All.ShouldNotBeEmpty();

        var offenders = RoomyAssemblies.All
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Namespace is "Microsoft" || type.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) is true)
            .Where(type => !HasCompilerMangledName(type))
            .Select(type => type.FullName)
            .ToArray();

        offenders.ShouldBeEmpty($"Roomy types belong under '{ArchitectureConventions.RootNamespace}'.");
    }

    // Source generators such as the ASP.NET Core OpenAPI one emit file-local types into Microsoft namespaces.
    private static bool HasCompilerMangledName(Type type) => type.FullName!.Contains('<');
}
