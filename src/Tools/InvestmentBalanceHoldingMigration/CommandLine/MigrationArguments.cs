using System.Diagnostics.CodeAnalysis;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Rules;

namespace Financial.Investment.BalanceHoldingMigration.CommandLine;

public sealed record MigrationArguments(string DataPath, IReadOnlyList<HoldingReference> Holdings, bool Write, MigratedQuantityBasis? QuantityBasis)
{
    private const string DataFlag = "--data";
    private const string HoldingFlag = "--holding";
    private const string WriteFlag = "--write";
    private const string QuantityAtFlag = "--quantity-at";

    private static readonly Dictionary<string, MigratedQuantityBasis> Bases = new()
    {
        ["snapshot-date"] = MigratedQuantityBasis.SnapshotDate,
        ["retrieved-at"] = MigratedQuantityBasis.RetrievedAt,
    };

    public static readonly string UsageLine =
        $"Usage: InvestmentBalanceHoldingMigration {DataFlag} <path> {HoldingFlag} <broker>/<portfolio>/<asset> [{HoldingFlag} ...] [{WriteFlag}] [{QuantityAtFlag} snapshot-date|retrieved-at]";

    public static bool TryParse(
        string[] args,
        [NotNullWhen(true)] out MigrationArguments? arguments,
        [NotNullWhen(false)] out string? refusal)
    {
        arguments = null;
        refusal = UsageLine;

        string? dataPath = null;
        var holdings = new List<HoldingReference>();
        var write = false;
        MigratedQuantityBasis? basis = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == WriteFlag)
            {
                if (write)
                {
                    return false;
                }

                write = true;
                continue;
            }

            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                return false;
            }

            var value = args[++i];
            switch (args[i - 1])
            {
                case DataFlag when dataPath is null && !string.IsNullOrWhiteSpace(value):
                    dataPath = Path.GetFullPath(value);
                    break;
                case HoldingFlag when TryParseHolding(value) is { } holding:
                    holdings.Add(holding);
                    break;
                case QuantityAtFlag when basis is null && Bases.TryGetValue(value, out var chosen):
                    basis = chosen;
                    break;
                default:
                    return false;
            }
        }

        if (dataPath is null || holdings.Count == 0)
        {
            return false;
        }

        arguments = new MigrationArguments(dataPath, holdings, write, basis);
        refusal = null;
        return true;
    }

    private static HoldingReference? TryParseHolding(string value)
    {
        var parts = value.Split('/', 3);
        return parts.Length == 3 && parts.All(part => !string.IsNullOrWhiteSpace(part))
            ? new HoldingReference(parts[0], parts[1], parts[2])
            : null;
    }
}
