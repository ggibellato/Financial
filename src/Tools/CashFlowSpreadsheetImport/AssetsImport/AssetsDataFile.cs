using System.Text.Json.Nodes;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Infrastructure.Persistence;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.AssetsImport;

public static class AssetsDataFile
{
    private const string AlreadyImportedRefusal = "This file already has asset lines or records.";

    private static readonly CashFlowSerializerAdapter Serializer = new();

    public static void EnsureHasNoAssets(string json)
    {
        var data = Serializer.Deserialize(json);
        if (data.AssetLines.Count > 0 || data.AssetRecords.Count > 0)
        {
            throw new InvalidDataException(AlreadyImportedRefusal);
        }
    }

    public static string WithAssets(string json, CashFlowData assets)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        var imported = JsonNode.Parse(Serializer.Serialize(assets))!.AsObject();
        foreach (var list in new[] { nameof(CashFlowData.AssetLines), nameof(CashFlowData.AssetRecords) })
        {
            root[list] = imported[list]!.DeepClone();
        }

        return root.ToJsonString();
    }
}
