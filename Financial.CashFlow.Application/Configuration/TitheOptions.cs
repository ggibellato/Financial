using System.Globalization;

namespace Financial.CashFlow.Application.Configuration;

public sealed class TitheOptions
{
    public const string SectionName = "CashFlow:Tithe";
    public const string InvalidInvestmentIncomeFromMessage = "CashFlow:Tithe:InvestmentIncomeFrom must be a month in the yyyy-MM format.";
    private const string MonthFormat = "yyyy-MM";

    public string? InvestmentIncomeFrom { get; init; }

    public bool IsValid => !HasInvestmentIncomeFrom || TryParseMonth(out _);

    public DateOnly? InvestmentIncomeStartMonth => HasInvestmentIncomeFrom && TryParseMonth(out var month) ? month : null;

    private bool HasInvestmentIncomeFrom => !string.IsNullOrWhiteSpace(InvestmentIncomeFrom);

    private bool TryParseMonth(out DateOnly month) =>
        DateOnly.TryParseExact(InvestmentIncomeFrom, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out month);
}
