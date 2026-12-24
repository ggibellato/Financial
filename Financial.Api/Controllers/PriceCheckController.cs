using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Reads the current price of every active asset for review, and records the reviewed prices.
/// </summary>
[ApiController]
[Route("price-check")]
public sealed class PriceCheckController : ApiControllerBase
{
    private readonly IPriceCheckService _priceCheckService;

    public PriceCheckController(IPriceCheckService priceCheckService)
    {
        _priceCheckService = priceCheckService ?? throw new ArgumentNullException(nameof(priceCheckService));
    }

    /// <summary>Lists every active asset, those whose price can be read automatically first. No price is read.</summary>
    /// <returns>200 OK with the assets.</returns>
    [HttpGet("assets")]
    [ProducesResponseType(typeof(IReadOnlyList<PriceCheckAssetDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PriceCheckAssetDTO>> GetAssets() => Ok(_priceCheckService.GetAssets());

    /// <summary>
    /// Reads one asset's current price from its source, with the usual fallback sources. Nothing is
    /// recorded. When no source answers, <c>failureReason</c> says why and the response is still 200.
    /// </summary>
    /// <param name="brokerName">The asset's broker. Required.</param>
    /// <param name="portfolioName">The asset's portfolio. Required.</param>
    /// <param name="assetName">The asset's name. Required.</param>
    /// <returns>200 OK with the price or the failure reason; 400 Bad Request if a name is blank;
    /// 404 Not Found if the asset doesn't exist.</returns>
    [HttpGet("quote")]
    [ProducesResponseType(typeof(PriceCheckQuoteDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PriceCheckQuoteDTO> ReadPrice(
        [FromQuery] string? brokerName,
        [FromQuery] string? portfolioName,
        [FromQuery] string? assetName)
    {
        if (string.IsNullOrWhiteSpace(brokerName) || string.IsNullOrWhiteSpace(portfolioName) || string.IsNullOrWhiteSpace(assetName))
        {
            return BadRequest();
        }

        return Ok(_priceCheckService.ReadPrice(brokerName, portfolioName, assetName));
    }

    /// <summary>
    /// Records the reviewed prices in the price history in one save, replacing any entry for the same
    /// asset and date. A price without a source is a manual one, recorded for today. A price that
    /// can't be recorded is listed in <c>failures</c> and doesn't stop the others.
    /// </summary>
    /// <param name="request">The prices to record.</param>
    /// <returns>200 OK with the saved count and the failures; 400 Bad Request if there are no prices.</returns>
    [HttpPut("prices")]
    [ProducesResponseType(typeof(SaveCheckedPricesResultDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SaveCheckedPricesResultDTO>> SavePrices([FromBody] SaveCheckedPricesDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        return Ok(await _priceCheckService.SavePricesAsync(request));
    }
}
