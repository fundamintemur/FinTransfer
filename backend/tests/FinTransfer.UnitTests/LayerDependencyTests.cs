using System.Reflection;
using FinTransfer.Application;

namespace FinTransfer.UnitTests;

public class LayerDependencyTests
{
    [Fact]
    public void Domain_has_no_dependency_on_other_solution_projects()
    {
        var referencedNames = AssemblyReference.DomainAssembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name);

        Assert.DoesNotContain(
            referencedNames,
            name => name is not null && name.StartsWith("FinTransfer.", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_references_domain_and_not_the_host_or_database()
    {
        var referencedNames = typeof(DependencyInjection).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("FinTransfer.Domain", referencedNames);
        Assert.DoesNotContain("FinTransfer.Infrastructure", referencedNames);
        Assert.DoesNotContain("FinTransfer.Api", referencedNames);
        Assert.DoesNotContain(
            referencedNames,
            name => name is not null && (
                name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
                name.StartsWith("Npgsql", StringComparison.Ordinal)));
    }

    [Fact]
    public void Unit_tests_do_not_reference_the_http_host()
    {
        var referencedNames = typeof(LayerDependencyTests).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("FinTransfer.Domain", referencedNames);
        Assert.Contains("FinTransfer.Application", referencedNames);
        Assert.Contains("FinTransfer.Infrastructure", referencedNames);
        Assert.DoesNotContain("FinTransfer.Api", referencedNames);
    }
}
