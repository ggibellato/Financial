using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;

namespace Financial.CashFlow.Domain.Rules;

public static class AssetRecordLines
{
    public static IEnumerable<AssetLine> Of(IEnumerable<AssetLine> lines, IReadOnlyCollection<AssetRecord> records) =>
        AssetLineOrder.Of(lines.Where(line => line.IsActive || HasValue(records, line.Id)));

    public static bool HasValue(IEnumerable<AssetRecord> records, Guid lineId) => records.Any(record => record.HasValueFor(lineId));
}
