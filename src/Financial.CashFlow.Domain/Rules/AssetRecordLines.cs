using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Rules;

public static class AssetRecordLines
{
    public static IEnumerable<AssetLine> Of(IEnumerable<AssetLine> lines, IReadOnlyCollection<AssetRecord> records) =>
        AssetLineOrder.Of(lines.Where(line => line.IsActive || HasValue(records, line.Id)));

    public static IReadOnlyList<AssetValue> StartingValues(IEnumerable<AssetRecord> records) =>
        records.MaxBy(record => record.Date)?.Values.Where(value => value.Line.IsActive).ToList() ?? [];

    public static bool HasValue(IEnumerable<AssetRecord> records, Guid lineId) => records.Any(record => record.HasValueFor(lineId));
}
