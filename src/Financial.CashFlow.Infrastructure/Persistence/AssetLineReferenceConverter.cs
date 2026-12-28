using Financial.CashFlow.Domain.Entities;

namespace Financial.CashFlow.Infrastructure.Persistence;

public sealed class AssetLineReferenceConverter(Dictionary<Guid, AssetLine>? lookup)
    : ReferenceConverter<AssetLine>(lookup, line => line.Id);
