using System.Reflection;

namespace Financial.Architecture.Tests.Infrastructure;

internal interface IArchitectureQuery
{
    IReadOnlyCollection<string> ReferencedAssemblies(string assemblyName);

    IReadOnlyCollection<string> TypesDependingOn(IEnumerable<Assembly> assemblies, Func<string, bool> isTarget);

    IReadOnlyCollection<ImplementingType> TypesImplementing(IEnumerable<Assembly> assemblies, Func<string, bool> isInterface);
}

internal sealed record ImplementingType(string TypeName, string AssemblyName);
