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
        var variation = administratorName is not null && parts.AdministratorCnpj is not null ? DiscriminacaoVariation.A : DiscriminacaoVariation.C;
        var fund = variation == DiscriminacaoVariation.A
            ? $"{Joined(ticker, fundName)}, {administratorName} {CnpjRules.Format(parts.AdministratorCnpj!)}"
            : $"{ticker}, {Joined(fundName, CnpjRules.Format(parts.FundCnpj), separator: " ")}";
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
        Present(parts.BrokerLegalName) is { } legalName && parts.BrokerCnpj is not null
            ? $", {legalName} {CnpjRules.Format(parts.BrokerCnpj)}"
            : string.Empty;

    private static string AverageCost(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("N2", BrazilianNumbers);

    private static string Quantity(decimal value) => value.ToString("0.##########", BrazilianNumbers);

    private static string Joined(string? first, string? second, string separator = ", ") =>
        string.Join(separator, new[] { first, second }.Where(part => part is not null));

    private static string? Present(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex("^[A-Z0-9]{4}[0-9]{2}")]
    private static partial Regex B3Code();
}
