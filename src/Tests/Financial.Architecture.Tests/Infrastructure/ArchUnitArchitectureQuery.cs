using Assembly = System.Reflection.Assembly;
using AssemblyName = System.Reflection.AssemblyName;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Loader;

namespace Financial.Architecture.Tests.Infrastructure;

internal sealed class ArchUnitArchitectureQuery : IArchitectureQuery
{
    public IReadOnlyCollection<string> ReferencedAssemblies(string assemblyName)
    {
        var architecture = Load([Assembly.Load(assemblyName)]);

        return architecture.Assemblies
            .Single(assembly => !assembly.IsOnlyReferenced && SimpleName(assembly.FullName) == assemblyName)
            .ReferencedAssemblyNames
            .Select(SimpleName)
            .ToArray();
    }

    public IReadOnlyCollection<string> TypesDependingOn(IEnumerable<Assembly> assemblies, Func<string, bool> isTarget)
    {
        ArgumentNullException.ThrowIfNull(isTarget);

        return Load(assemblies).Types
            .Where(type => type.Dependencies.Any(dependency => TargetNames(dependency).Any(isTarget)))
            .Select(type => OutermostTypeName(type.FullName))
            .Distinct()
            .ToArray();
    }

    public IReadOnlyCollection<ImplementingType> TypesImplementing(IEnumerable<Assembly> assemblies, Func<string, bool> isInterface)
    {
        ArgumentNullException.ThrowIfNull(isInterface);

        return Load(assemblies).Classes
            .Where(type => type.ImplementedInterfaces.Any(implemented => isInterface(implemented.FullName)))
            .Select(type => new ImplementingType(type.FullName, SimpleName(type.Assembly.FullName)))
            .ToArray();
    }

    private static ArchUnitNET.Domain.Architecture Load(IEnumerable<Assembly> assemblies) => new ArchLoader().LoadAssemblies([.. assemblies]).Build();

    private static IEnumerable<string> TargetNames(ITypeDependency dependency)
    {
        yield return dependency.Target.FullName;

        if (dependency is IMemberMemberDependency memberDependency)
        {
            yield return memberDependency.TargetMember.FullName;
        }
    }

    private static string SimpleName(string assemblyFullName) => new AssemblyName(assemblyFullName).Name!;

    private static string OutermostTypeName(string fullName) => fullName.Split('+', '/')[0];
}
