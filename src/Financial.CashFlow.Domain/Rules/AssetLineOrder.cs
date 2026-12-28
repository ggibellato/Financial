using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;

namespace Financial.CashFlow.Domain.Rules;

public static class AssetLineOrder
{
    public static IEnumerable<AssetLine> Of(IEnumerable<AssetLine> lines) => lines.OrderBy(line => line.Section);

    public static AssetLine? NeighbourOf(IEnumerable<AssetLine> lines, AssetLine line, MoveDirection direction)
    {
        var sameSection = lines.Where(candidate => candidate.Section == line.Section);

        return direction == MoveDirection.Up
            ? sameSection.TakeWhile(candidate => candidate.Id != line.Id).LastOrDefault()
            : sameSection.SkipWhile(candidate => candidate.Id != line.Id).Skip(1).FirstOrDefault();
    }
}
