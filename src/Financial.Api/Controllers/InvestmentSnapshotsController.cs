using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages month-end investment account balance snapshots used for cash flow tracking.
/// </summary>
[ApiController]
[Route("investment-snapshots")]
public sealed class InvestmentSnapshotsController : ControllerBase
{
    private readonly IInvestmentSnapshotService _investmentSnapshotService;

    public InvestmentSnapshotsController(IInvestmentSnapshotService investmentSnapshotService)
    {
        _investmentSnapshotService = investmentSnapshotService ?? throw new ArgumentNullException(nameof(investmentSnapshotService));
    }

    /// <summary>Lists the snapshot value of every investment account tracked in a given month, zero for an account with none recorded.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month (1-12).</param>
    /// <returns>200 OK with the matching snapshots.</returns>
    [HttpGet("{year:int}/{month:int}")]
    [ProducesResponseType(typeof(IReadOnlyList<InvestmentSnapshotDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<InvestmentSnapshotDTO>> GetSnapshotsForMonth(int year, int month) =>
        Ok(_investmentSnapshotService.GetSnapshotsForMonth(year, month));

    /// <summary>Computes suggested values for a given month's investment snapshots, based on each
    /// account's configured Source (F01).</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month (1-12).</param>
    /// <returns>200 OK with the computed suggestions and skipped accounts.</returns>
    [HttpGet("{year:int}/{month:int}/suggestions")]
    [ProducesResponseType(typeof(InvestmentSnapshotSuggestionsDTO), StatusCodes.Status200OK)]
    public ActionResult<InvestmentSnapshotSuggestionsDTO> GetSuggestionsForMonth(int year, int month) =>
        Ok(_investmentSnapshotService.GetSuggestionsForMonth(year, month));

    /// <summary>Records an investment account's value for a month, creating its snapshot when there is none.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month (1-12).</param>
    /// <param name="accountId">The investment account's identifier.</param>
    /// <param name="request">The new value.</param>
    /// <returns>200 OK with the saved snapshot, 400 Bad Request if the request is invalid or the account is not tracked in that year, or 404 Not Found if the account doesn't exist.</returns>
    [HttpPut("{year:int}/{month:int}/accounts/{accountId:guid}")]
    [ProducesResponseType(typeof(InvestmentSnapshotDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvestmentSnapshotDTO>> SaveSnapshotValue(int year, int month, Guid accountId, [FromBody] InvestmentSnapshotValueUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var result = await _investmentSnapshotService.SaveSnapshotValueAsync(year, month, accountId, request);
        return Ok(result);
    }
}
