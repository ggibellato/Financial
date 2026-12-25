using System.Globalization;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Looks up current market prices for individual assets.
/// </summary>
[ApiController]
[Route("prices")]
public sealed class AssetPricesController : ApiControllerBase
{
    private readonly IAssetPriceHistoryService _priceHistoryService;
    private readonly IAssetPriceLookupService _priceLookupService;

    public AssetPricesController(IAssetPriceHistoryService priceHistoryService, IAssetPriceLookupService priceLookupService)
    {
        _priceHistoryService = priceHistoryService ?? throw new ArgumentNullException(nameof(priceHistoryService));
        _priceLookupService = priceLookupService ?? throw new ArgumentNullException(nameof(priceLookupService));
    }

    /// <summary>
    /// Returns the current market price for an asset. When <paramref name="portfolioName"/> and
    /// <paramref name="assetName"/> are both supplied, a successful fetch is recorded into the
    /// asset's Price History as an automatic entry, and a failed fetch falls back to today's
    /// Price History entry (manual or automatic) instead of failing.
    /// </summary>
    /// <param name="exchange">Optional exchange code.</param>
    /// <param name="ticker">The stock/ETF ticker symbol. Required.</param>
    /// <param name="assetClass">Optional asset class (e.g. "Stock", "Crypto"); defaults to "Unknown" if omitted or unrecognized.</param>
    /// <param name="brokerName">Optional broker name, used for broker-specific pricing sources.</param>
    /// <param name="name">Optional display name, used as a lookup fallback.</param>
    /// <param name="portfolioName">Optional portfolio name; enables the Price History fallback/record path when supplied together with <paramref name="assetName"/>.</param>
    /// <param name="assetName">Optional asset name; enables the Price History fallback/record path when supplied together with <paramref name="portfolioName"/>.</param>
    /// <param name="valuationMethod">Optional valuation method (e.g. "BondQuote", "ProviderValue"); overrides <paramref name="assetClass"/> for fetch routing when supplied and the asset can't be resolved from broker/portfolio/asset name.</param>
    /// <returns>200 OK with the current price; 400 Bad Request if <paramref name="ticker"/> is missing or invalid;
    /// 422 Unprocessable Entity if no price source supports the asset's class.</returns>
    [HttpGet("current")]
    [ProducesResponseType(typeof(AssetPriceDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AssetPriceDTO>> GetCurrentPrice(
        [FromQuery] string? exchange,
        [FromQuery] string? ticker,
        [FromQuery] string? assetClass,
        [FromQuery] string? brokerName,
        [FromQuery] string? name,
        [FromQuery] string? portfolioName,
        [FromQuery] string? assetName,
        [FromQuery] string? valuationMethod)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return BadRequest();
        }

        var parsedAssetClass = Enum.TryParse<GlobalAssetClass>(assetClass, ignoreCase: true, out var parsed)
            ? parsed
            : GlobalAssetClass.Unknown;

        var parsedValuationMethod = Enum.TryParse<ValuationMethod>(valuationMethod, ignoreCase: true, out var parsedMethod)
            ? parsedMethod
            : ValuationMethod.Unspecified;

        var result = await _priceLookupService.GetCurrentPriceAsync(new AssetPriceRequestDTO
        {
            Exchange = exchange?.Trim() ?? string.Empty,
            Ticker = ticker.Trim(),
            AssetClass = parsedAssetClass,
            ValuationMethod = parsedValuationMethod,
            BrokerName = brokerName?.Trim(),
            Name = name?.Trim(),
            PortfolioName = portfolioName?.Trim(),
            AssetName = assetName?.Trim()
        });

        return Ok(result);
    }

    /// <summary>
    /// Returns a holding's price on a date from a source that publishes dated prices (the CVM daily
    /// quota): the value on the date, or the nearest earlier one within five calendar days. Nothing
    /// is recorded. When no value is available, <c>issue</c> says why and the response is still 200.
    /// </summary>
    /// <param name="brokerName">The holding's broker. Required.</param>
    /// <param name="portfolioName">The holding's portfolio. Required.</param>
    /// <param name="assetName">The holding's name. Required.</param>
    /// <param name="date">The date wanted, as yyyy-MM-dd; not after today. Required.</param>
    /// <returns>200 OK with the price or the issue; 400 Bad Request if a name is blank, or the date is
    /// missing, not yyyy-MM-dd or in the future; 404 Not Found if the holding doesn't exist;
    /// 422 Unprocessable Entity if no dated price source covers the holding.</returns>
    [HttpGet("on-date")]
    [ProducesResponseType(typeof(AssetPriceOnDateDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public ActionResult<AssetPriceOnDateDTO> GetPriceOnDate(
        [FromQuery] string? brokerName,
        [FromQuery] string? portfolioName,
        [FromQuery] string? assetName,
        [FromQuery] string? date)
    {
        if (string.IsNullOrWhiteSpace(brokerName)
            || string.IsNullOrWhiteSpace(portfolioName)
            || string.IsNullOrWhiteSpace(assetName)
            || !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return BadRequest();
        }

        return Ok(_priceLookupService.GetPriceOnDate(brokerName.Trim(), portfolioName.Trim(), assetName.Trim(), parsedDate));
    }

    /// <summary>
    /// Returns every dated price a source publishes for a holding in the months asked for (the CVM
    /// daily quotas of the fund's class), in date order, so a client can resolve several dates from
    /// one request. Nothing is recorded. Months before the source's history and months not yet
    /// published add nothing; when the source can't be reached or the fund has only subclass quotas,
    /// <c>issue</c> says why and the response is still 200.
    /// </summary>
    /// <param name="brokerName">The holding's broker. Required.</param>
    /// <param name="portfolioName">The holding's portfolio. Required.</param>
    /// <param name="assetName">The holding's name. Required.</param>
    /// <param name="months">The months wanted, each as yyyy-MM, repeated; 1 to 24 from January 2021 on, none after
    /// the current month. Required.</param>
    /// <returns>200 OK with the prices or the issue; 400 Bad Request if a name is blank, no month is given, a month
    /// is not yyyy-MM or is after the current month, or more than 24 months are asked for; 404 Not Found if the
    /// holding doesn't exist; 422 Unprocessable Entity if no dated price source covers the holding.</returns>
    [HttpGet("series")]
    [ProducesResponseType(typeof(AssetPriceSeriesDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public ActionResult<AssetPriceSeriesDTO> GetPriceSeries(
        [FromQuery] string? brokerName,
        [FromQuery] string? portfolioName,
        [FromQuery] string? assetName,
        [FromQuery] string[]? months)
    {
        if (string.IsNullOrWhiteSpace(brokerName)
            || string.IsNullOrWhiteSpace(portfolioName)
            || string.IsNullOrWhiteSpace(assetName)
            || months is not { Length: > 0 })
        {
            return BadRequest();
        }

        var monthStarts = new List<DateOnly>(months.Length);
        foreach (var month in months)
        {
            if (!DateOnly.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var monthStart))
            {
                return BadRequest();
            }

            monthStarts.Add(monthStart);
        }

        return Ok(_priceLookupService.GetPriceSeries(brokerName.Trim(), portfolioName.Trim(), assetName.Trim(), monthStarts));
    }

    /// <summary>Records a manual price for an asset on a given date, replacing any existing entry for that date.</summary>
    /// <param name="request">The asset, date, and price to record.</param>
    /// <returns>200 OK with the updated asset details, or 400 Bad Request if the request is invalid.</returns>
    [HttpPut]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetDetailsDTO>> SetPrice([FromBody] SetAssetPriceDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var asset = await _priceHistoryService.SetPriceAsync(request);
        return OkOrBadRequest(asset);
    }

    /// <summary>Deletes a manually-entered price for an asset on a given date. A missing date is a no-op; an automatic entry can't be deleted this way.</summary>
    /// <param name="request">Identifies the asset and date to clear.</param>
    /// <returns>200 OK with the updated asset details, or 400 Bad Request if the request is invalid.</returns>
    [HttpDelete]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetDetailsDTO>> DeletePrice([FromBody] DeleteAssetPriceDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var asset = await _priceHistoryService.DeletePriceAsync(request);
        return OkOrBadRequest(asset);
    }
}
