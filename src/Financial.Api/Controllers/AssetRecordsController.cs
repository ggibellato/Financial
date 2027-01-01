using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages the dated records of assets and insurance.
/// </summary>
[ApiController]
[Route("asset-records")]
public sealed class AssetRecordsController : ControllerBase
{
    private readonly IAssetRecordService _assetRecordService;
    private readonly IAssetSuggestionService _assetSuggestionService;

    public AssetRecordsController(IAssetRecordService assetRecordService, IAssetSuggestionService assetSuggestionService)
    {
        _assetRecordService = assetRecordService ?? throw new ArgumentNullException(nameof(assetRecordService));
        _assetSuggestionService = assetSuggestionService ?? throw new ArgumentNullException(nameof(assetSuggestionService));
    }

    /// <summary>Lists the date of every asset record.</summary>
    /// <returns>200 OK with the records, newest first.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AssetRecordSummaryDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AssetRecordSummaryDTO>> GetAssetRecords() => Ok(_assetRecordService.GetAssetRecords());

    /// <summary>Gets the lines of a new asset record. Saves nothing.</summary>
    /// <returns>200 OK with a record without id or date: the active lines, with their values in the newest record.</returns>
    [HttpGet("new")]
    [ProducesResponseType(typeof(AssetRecordDTO), StatusCodes.Status200OK)]
    public ActionResult<AssetRecordDTO> GetNewAssetRecord() => Ok(_assetRecordService.GetNewAssetRecord());

    /// <summary>Suggests the value on a date of every line linked to an account. Saves nothing.</summary>
    /// <param name="date">The record's date.</param>
    /// <returns>200 OK with the suggested values, and the linked lines without one with the reason, or 400 Bad Request if the date is missing or invalid.</returns>
    [HttpGet("suggestions")]
    [ProducesResponseType(typeof(AssetSuggestionsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<AssetSuggestionsDTO> GetSuggestions([FromQuery, BindRequired] DateOnly date) =>
        Ok(_assetSuggestionService.GetSuggestions(date));

    /// <summary>Gets an asset record.</summary>
    /// <param name="id">The record's identifier.</param>
    /// <returns>200 OK with the active lines and the lines with a value in the record, or 404 Not Found if no such record exists.</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AssetRecordDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<AssetRecordDTO> GetAssetRecord(Guid id) => Ok(_assetRecordService.GetAssetRecord(id));

    /// <summary>Creates an asset record.</summary>
    /// <param name="request">The record's date and the value of each line that has one.</param>
    /// <returns>200 OK with the created record, 400 Bad Request if the request is invalid, or 409 Conflict if the date already has a record.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(AssetRecordDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssetRecordDTO>> CreateAssetRecord([FromBody] AssetRecordSaveDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        return Ok(await _assetRecordService.CreateAssetRecordAsync(request));
    }

    /// <summary>Replaces an asset record's date and values.</summary>
    /// <param name="id">The record's identifier.</param>
    /// <param name="request">The record's date and the value of each line that has one.</param>
    /// <returns>200 OK with the updated record, 400 Bad Request if the request is invalid, 404 Not Found if no such record exists, or 409 Conflict if another record has the date.</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AssetRecordDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssetRecordDTO>> UpdateAssetRecord(Guid id, [FromBody] AssetRecordSaveDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        return Ok(await _assetRecordService.UpdateAssetRecordAsync(id, request));
    }

    /// <summary>Deletes an asset record.</summary>
    /// <param name="id">The record's identifier.</param>
    /// <returns>200 OK if deleted, or 404 Not Found if no such record exists.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAssetRecord(Guid id)
    {
        await _assetRecordService.DeleteAssetRecordAsync(id);
        return Ok();
    }
}
