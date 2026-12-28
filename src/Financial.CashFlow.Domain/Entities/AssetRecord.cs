using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Domain.Entities;

public class AssetRecord
{
    public Guid Id { get; private set; }
    public DateOnly Date { get; private set; }
    public IReadOnlyList<AssetValue> Values { get; private set; } = [];

    private AssetRecord() { }

    public static AssetRecord Create(DateOnly date, IReadOnlyCollection<AssetValue> values)
    {
        var record = new AssetRecord { Id = Guid.NewGuid() };
        record.Update(date, values);
        return record;
    }

    public void Update(DateOnly date, IReadOnlyCollection<AssetValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        if (values.Count == 0)
        {
            throw new ArgumentException("Enter at least one value.");
        }

        if (values.DistinctBy(value => value.Line.Id).Count() != values.Count)
        {
            throw new ArgumentException("A line can have only one value in a record.");
        }

        if (values.Any(value => !value.Line.IsActive && !HasValueFor(value.Line.Id)))
        {
            throw new ArgumentException("This line is inactive and has no value in this record.");
        }

        Date = date;
        Values = [.. values];
    }

    public bool HasValueFor(Guid lineId) => ValueOf(lineId) is not null;

    public decimal? ValueOf(Guid lineId) => Values.FirstOrDefault(value => value.Line.Id == lineId)?.Value;
}
