using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.DTOs;

public sealed record BensEDireitosDTO(
    string Ticker,
    string? FundCnpj,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] DiscriminacaoVariation? Variation,
    string? Text,
    string? Message,
    FundPositionOnDateDTO? YearEnd,
    FundPositionOnDateDTO? PreviousYearEnd,
    IReadOnlyList<string> CombinedAssets,
    IReadOnlyList<string> Warnings);
