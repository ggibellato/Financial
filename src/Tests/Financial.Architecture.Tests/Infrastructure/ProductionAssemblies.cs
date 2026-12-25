using System.Reflection;

namespace Financial.Architecture.Tests.Infrastructure;

internal static class ProductionAssemblies
{
    public static readonly Assembly[] Backend =
    [
        Assembly.Load("Financial.Shared.Abstractions"),
        Assembly.Load("Financial.Shared.Infrastructure"),
        Assembly.Load("Financial.CashFlow.Domain"),
        Assembly.Load("Financial.CashFlow.Application"),
        Assembly.Load("Financial.CashFlow.Infrastructure"),
        Assembly.Load("Financial.Investment.Domain"),
        Assembly.Load("Financial.Investment.Application"),
        Assembly.Load("Financial.Investment.Infrastructure"),
        Assembly.Load("Financial.Api"),
    ];
}
