using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public sealed record DiscriminacaoParts(
    string Ticker,
    string? FundName,
    string FundCnpj,
    string? AdministratorName,
    string? AdministratorCnpj,
    string? BrokerLegalName,
    string? BrokerCnpj,
    decimal AverageCost,
    decimal Quantity);

public static partial class DiscriminacaoText
{
    private static readonly NumberFormatInfo BrazilianNumbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static (string Text, DiscriminacaoVariation Variation) Build(DiscriminacaoParts parts)
    {
        var ticker = BaseTicker(parts.Ticker);
        var fundName = Present(parts.FundName);
        var administratorName = Present(parts.AdministratorName);
        var (fund, variation) = administratorName is not null && parts.AdministratorCnpj is { } administratorCnpj
            ? ($"{Joined(ticker, fundName, ", ")}, {administratorName} {CnpjRules.Format(administratorCnpj)}", DiscriminacaoVariation.A)
            : ($"{ticker}, {Joined(fundName, CnpjRules.Format(parts.FundCnpj), " ")}", DiscriminacaoVariation.C);
        var text = $"{fund}{BrokerPart(parts)}. CUSTO MEDIO: R$ {AverageCost(parts.AverageCost)} TOTAL DE COTAS: {Quantity(parts.Quantity)}";
        return (Plain(text), variation);
    }

    public static string BaseTicker(string ticker)
    {
        var upper = ticker.Trim().ToUpperInvariant();
        var code = B3Code().Match(upper);
        return code.Success ? code.Value : upper;
    }

    public static string Plain(string text)
    {
        var withoutMarks = text.Normalize(NormalizationForm.FormKD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(withoutMarks).Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    private static string BrokerPart(DiscriminacaoParts parts) =>
        parts is { BrokerLegalName: { } legalName, BrokerCnpj: { } cnpj }
            ? $", {legalName} {CnpjRules.Format(cnpj)}"
            : string.Empty;

    private static string AverageCost(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("N2", BrazilianNumbers);

    private static string Quantity(decimal value) => value.ToString("0.##########", BrazilianNumbers);

    private static string Joined(string? first, string? second, string separator) =>
        string.Join(separator, new[] { first, second }.Where(part => part is not null));

    private static string? Present(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex("^[A-Z0-9]{4}[0-9]{2}")]
    private static partial Regex B3Code();
}
