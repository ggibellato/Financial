using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.Investment.Domain.Rules;

public sealed record DatedBalanceFlow(DateOnly Date, decimal Amount);

public static class BalanceFlowCalculator
{
    public static decimal NetBetween(IEnumerable<DatedBalanceFlow> flows, DateOnly entryDate, DateOnly date) =>
        date >= entryDate
            ? flows.Where(flow => flow.Date > entryDate && flow.Date <= date).Sum(flow => flow.Amount)
            : -flows.Where(flow => flow.Date > date && flow.Date <= entryDate).Sum(flow => flow.Amount);
}
