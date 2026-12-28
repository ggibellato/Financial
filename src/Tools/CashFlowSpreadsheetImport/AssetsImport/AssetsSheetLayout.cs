using Financial.CashFlow.Domain.Enums;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.AssetsImport;

internal sealed record AssetsSheetSection(string Heading, AssetSection Section);

internal static class AssetsSheetLayout
{
    public const string NameColumn = "A";
    public const string NoteColumn = "J";
    public const string RealSuffix = "(R$)";
    public const string PoundSuffix = "(£)";

    private static readonly DateOnly UnitedKingdomSheetDate = new(2025, 6, 30);
    private static readonly DateOnly UnitedKingdomRecordDate = new(2025, 7, 1);

    public static IReadOnlyList<string> ValueColumns { get; } = ["B", "D", "F", "G", "H", "I"];

    public static IReadOnlyList<AssetsSheetSection> Sections { get; } =
    [
        new("Brasil", AssetSection.Brazil),
        new("Reino Unido", AssetSection.UnitedKingdom),
        new("Seguros de Vida", AssetSection.LifeInsurance)
    ];

    public static IReadOnlyList<(AssetSection Section, string Name)> EndedLines { get; } =
    [
        (AssetSection.Brazil, "Apartamento Debora"),
        (AssetSection.LifeInsurance, "FundApps")
    ];

    public static DateOnly RecordDateOf(AssetSection section, DateOnly sheetDate) =>
        section == AssetSection.UnitedKingdom && sheetDate == UnitedKingdomSheetDate ? UnitedKingdomRecordDate : sheetDate;
}
