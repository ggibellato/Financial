using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages the lines of the assets and insurance record.
/// </summary>
[ApiController]
[Route("asset-lines")]
public sealed class AssetLinesController : ControllerBase
{
    private readonly IAssetLineService _assetLineService;

    public AssetLinesController(IAssetLineService assetLineService)
    {
        _assetLineService = assetLineService ?? throw new ArgumentNullException(nameof(assetLineService));
    }

    /// <summary>Lists all asset lines, active and inactive.</summary>
    /// <returns>200 OK with the lines, sections in display order and each section's lines in their own order.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AssetLineDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AssetLineDTO>> GetAssetLines()
    {
        var result = _assetLineService.GetAssetLines();
        return Ok(result);
    }

    /// <summary>Lists the Investment brokers a line can take its suggested value from, with their portfolios.</summary>
    /// <returns>200 OK with one entry per broker name and currency.</returns>
    [HttpGet("brokers")]
    [ProducesResponseType(typeof(IReadOnlyList<AssetLineBrokerDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AssetLineBrokerDTO>> GetBrokers()
    {
        var result = _assetLineService.GetBrokers();
        return Ok(result);
    }

    /// <summary>Creates an asset line, last in its section.</summary>
    /// <param name="request">The line's name, section, currency, note, active flag and source of its suggested value.</param>
    /// <returns>200 OK with the created line, 400 Bad Request if the request is invalid, or 409 Conflict if the section already has a line with that name.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(AssetLineDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssetLineDTO>> CreateAssetLine([FromBody] AssetLineCreateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var line = await _assetLineService.CreateAssetLineAsync(request);
        return Ok(line);
    }

    /// <summary>Updates an asset line. A line that changes section goes last in the new one.</summary>
    /// <param name="id">The line's identifier.</param>
    /// <param name="request">The new field values.</param>
    /// <returns>200 OK with the updated line, 400 Bad Request if the request is invalid, 404 Not Found if no such line exists, or 409 Conflict if the section already has another line with that name.</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AssetLineDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssetLineDTO>> UpdateAssetLine(Guid id, [FromBody] AssetLineUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var line = await _assetLineService.UpdateAssetLineAsync(id, request);
        return Ok(line);
    }

    /// <summary>Moves an asset line one place up or down within its section.</summary>
    /// <param name="id">The line's identifier.</param>
    /// <param name="request">The direction, Up or Down.</param>
    /// <returns>200 OK, also when the line is already first or last, 400 Bad Request if the direction is invalid, or 404 Not Found if no such line exists.</returns>
    [HttpPost("{id:guid}/move")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MoveAssetLine(Guid id, [FromBody] AssetLineMoveDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        await _assetLineService.MoveAssetLineAsync(id, request);
        return Ok();
    }

    /// <summary>Deletes an asset line that has no value in any record.</summary>
    /// <param name="id">The line's identifier.</param>
    /// <returns>200 OK if deleted, 404 Not Found if no such line exists, or 409 Conflict if it has values in saved records.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAssetLine(Guid id)
    {
        await _assetLineService.DeleteAssetLineAsync(id);
        return Ok();
    }
}
