using System;
using System.Collections.Generic;
using System.Linq;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public static class BalanceHistoryCalculator
{
    public static IReadOnlyDictionary<DateOnly, decimal> NetFlowsSincePrevious(
        IEnumerable<AssetPriceSnapshot> entries, IEnumerable<DatedBalanceFlow> flows)
    {
        var sortedFlows = flows.OrderBy(flow => flow.Date).ToList();
        var netFlowsByEntry = new Dictionary<DateOnly, decimal>();
        var next = 0;
        DateOnly? previousEntryDate = null;

        foreach (var entry in entries.OrderBy(entry => entry.Date))
        {
            var netFlows = 0m;
            for (; next < sortedFlows.Count && sortedFlows[next].Date <= entry.Date; next++)
            {
                if (previousEntryDate is { } previous && sortedFlows[next].Date > previous)
                {
                    netFlows += sortedFlows[next].Amount;
                }
            }

            if (previousEntryDate is not null)
            {
                netFlowsByEntry[entry.Date] = netFlows;
            }

            previousEntryDate = entry.Date;
        }

        return netFlowsByEntry;
    }
}
