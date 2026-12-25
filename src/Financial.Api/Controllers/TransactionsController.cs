using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages investment transactions (buys, sells, and related adjustments) and their query views.
/// </summary>
[ApiController]
[Route("transactions")]
public sealed class TransactionsController : ApiControllerBase
{
    private readonly ITransactionService _transactionService;
    private readonly ITransactionQueryService _transactionQueryService;
    private readonly IFundQuotaRecalculationService _fundQuotaRecalculationService;

    public TransactionsController(
        ITransactionService transactionService,
        ITransactionQueryService transactionQueryService,
        IFundQuotaRecalculationService fundQuotaRecalculationService)
    {
        _transactionService = transactionService ?? throw new ArgumentNullException(nameof(transactionService));
        _transactionQueryService = transactionQueryService ?? throw new ArgumentNullException(nameof(transactionQueryService));
        _fundQuotaRecalculationService = fundQuotaRecalculationService ?? throw new ArgumentNullException(nameof(fundQuotaRecalculationService));
    }

    /// <summary>Records a new investment transaction.</summary>
    /// <param name="request">The transaction to create.</param>
    /// <returns>200 OK with the updated asset details, or 400 Bad Request if the request is invalid.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetDetailsDTO>> AddTransaction([FromBody] TransactionCreateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var asset = await _transactionService.AddTransactionAsync(request);
        return OkOrBadRequest(asset);
    }

    /// <summary>Updates an existing investment transaction.</summary>
    /// <param name="request">The transaction fields to update.</param>
    /// <returns>200 OK with the updated asset details, or 400 Bad Request if the request is invalid.</returns>
    [HttpPut]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetDetailsDTO>> UpdateTransaction([FromBody] TransactionUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var asset = await _transactionService.UpdateTransactionAsync(request);
        return OkOrBadRequest(asset);
    }

    /// <summary>Deletes an investment transaction.</summary>
    /// <param name="request">Identifies the transaction to delete.</param>
    /// <returns>200 OK with the updated asset details, or 400 Bad Request if the request is invalid.</returns>
    [HttpDelete]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetDetailsDTO>> DeleteTransaction([FromBody] TransactionDeleteDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var asset = await _transactionService.DeleteTransactionAsync(request);
        return OkOrBadRequest(asset);
    }

    /// <summary>Lists transactions for all portfolios under a broker.</summary>
    /// <param name="brokerName">The broker's name.</param>
    /// <param name="scope">Optional investment scope filter (e.g. "all", "active-only").</param>
    /// <returns>200 OK with the matching transactions, or 400 Bad Request if <paramref name="brokerName"/> is missing.</returns>
    [HttpGet("broker/{brokerName}")]
    [ProducesResponseType(typeof(IReadOnlyList<TransactionSummaryItemDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<TransactionSummaryItemDTO>> GetTransactionsByBroker(string brokerName, [FromQuery] string? scope)
    {
        if (string.IsNullOrWhiteSpace(brokerName))
            return BadRequest();

        var result = _transactionQueryService.GetTransactionsByBroker(brokerName, InvestmentScopeParser.ParseOrDefault(scope));
        return Ok(result);
    }

    /// <summary>Lists transactions for a specific portfolio.</summary>
    /// <param name="brokerName">The broker's name.</param>
    /// <param name="portfolioName">The portfolio's name.</param>
    /// <param name="scope">Optional investment scope filter (e.g. "all", "active-only").</param>
    /// <returns>200 OK with the matching transactions, or 400 Bad Request if the broker or portfolio name is missing.</returns>
    [HttpGet("portfolio/{brokerName}/{portfolioName}")]
    [ProducesResponseType(typeof(IReadOnlyList<TransactionSummaryItemDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<TransactionSummaryItemDTO>> GetTransactionsByPortfolio(
        string brokerName,
        string portfolioName,
        [FromQuery] string? scope)
    {
        if (string.IsNullOrWhiteSpace(brokerName) || string.IsNullOrWhiteSpace(portfolioName))
            return BadRequest();

        var result = _transactionQueryService.GetTransactionsByPortfolio(brokerName, portfolioName, InvestmentScopeParser.ParseOrDefault(scope));
        return Ok(result);
    }

    /// <summary>Works out what a withdrawal from a holding tracked by balance would realise, without saving anything:
    /// the balance on its date (excluding the withdrawal being edited) and, once the inputs are valid, the cost removed
    /// and the realised gain gross and net of IR withheld.</summary>
    /// <param name="request">The holding, the withdrawal being edited if any, and the current form values.</param>
    /// <returns>200 OK with the preview, 400 Bad Request if the holding is missing or unknown, or 409 Conflict if the
    /// holding is tracked by quantity.</returns>
    [HttpPost("withdrawal-preview")]
    [ProducesResponseType(typeof(WithdrawalPreviewDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult<WithdrawalPreviewDTO> PreviewWithdrawal([FromBody] WithdrawalPreviewRequestDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        return OkOrBadRequest(_transactionQueryService.PreviewWithdrawal(request));
    }

    /// <summary>Recalculates every purchase of a fund priced from CVM at the quota value on its quota date, keeping
    /// the amount invested and the fees, and optionally replaces the hand-entered prices dated before today with CVM
    /// quotas (deleting those with none). Every change is saved in one write.</summary>
    /// <param name="request">The holding, one quota date per purchase, and whether to replace hand-entered prices.</param>
    /// <returns>200 OK with the updated asset details; 400 Bad Request if the rows are invalid or a purchase has no CVM
    /// quota; 404 Not Found if the holding is unknown; 409 Conflict if the holding isn't priced from CVM, has sales or
    /// income, or its purchases changed; 503 Service Unavailable if CVM could not be reached.</returns>
    [HttpPost("recalculate-quotas")]
    [ProducesResponseType(typeof(AssetDetailsDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AssetDetailsDTO>> RecalculateQuotas([FromBody] FundQuotaRecalculationDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        return Ok(await _fundQuotaRecalculationService.RecalculateAsync(request));
    }

    /// <summary>Lists every transaction type's declared quantity/cash effect, so a client can decide
    /// which fields a given type needs without duplicating the rule itself.</summary>
    /// <returns>200 OK with the type-effect table.</returns>
    [HttpGet("type-effects")]
    [ProducesResponseType(typeof(IReadOnlyList<TransactionTypeEffectDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<TransactionTypeEffectDTO>> GetTransactionTypeEffects()
    {
        var result = _transactionQueryService.GetTransactionTypeEffects();
        return Ok(result);
    }
}
