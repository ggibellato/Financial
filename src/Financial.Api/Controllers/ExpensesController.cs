using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages cash flow expenses.
/// </summary>
[ApiController]
[Route("expenses")]
public sealed class ExpensesController : ControllerBase
{
    private readonly IExpenseService _expenseService;
    private readonly ICardRefundService _cardRefundService;

    public ExpensesController(IExpenseService expenseService, ICardRefundService cardRefundService)
    {
        _expenseService = expenseService ?? throw new ArgumentNullException(nameof(expenseService));
        _cardRefundService = cardRefundService ?? throw new ArgumentNullException(nameof(cardRefundService));
    }

    /// <summary>Records a new expense.</summary>
    /// <param name="request">The expense to create.</param>
    /// <returns>200 OK with the created expense, 400 Bad Request if the request is invalid or missing.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(ExpenseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseDTO>> AddExpense([FromBody] ExpenseCreateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var expense = await _expenseService.AddExpenseAsync(request);
        return Ok(expense);
    }

    /// <summary>Updates an existing expense.</summary>
    /// <param name="id">The expense's identifier.</param>
    /// <param name="request">The new expense fields.</param>
    /// <returns>200 OK with the updated expense, 400 Bad Request if the request is invalid, or 404 Not Found if the expense doesn't exist.</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ExpenseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDTO>> UpdateExpense(Guid id, [FromBody] ExpenseUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var expense = await _expenseService.UpdateExpenseAsync(id, request);
        return Ok(expense);
    }

    /// <summary>Deletes an expense.</summary>
    /// <param name="id">The expense's identifier.</param>
    /// <returns>200 OK if deleted, or 404 Not Found if the expense doesn't exist.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteExpense(Guid id)
    {
        await _expenseService.DeleteExpenseAsync(id);
        return Ok();
    }

    [HttpPost("{id:guid}/move-to-statement")]
    [ProducesResponseType(typeof(ExpenseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDTO>> MoveToStatement(Guid id, [FromBody] MoveChargeToStatementDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var expense = await _expenseService.MoveToStatementAsync(id, request);
        return Ok(expense);
    }

    [HttpPost("{id:guid}/confirm")]
    [ProducesResponseType(typeof(ExpenseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDTO>> ConfirmExpense(Guid id)
    {
        var expense = await _expenseService.ConfirmExpenseAsync(id);
        return Ok(expense);
    }

    /// <summary>Returns where a card refund can go, the suggested amounts and the choice already made, if any.</summary>
    /// <param name="id">The refund's identifier.</param>
    /// <returns>200 OK with the refund and its targets, 400 Bad Request if the expense isn't a refund that can be applied, or 404 Not Found if the expense doesn't exist.</returns>
    [HttpGet("{id:guid}/refund-application")]
    [ProducesResponseType(typeof(RefundApplicationDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RefundApplicationDTO> GetRefundApplication(Guid id)
    {
        var application = _cardRefundService.GetApplication(id);
        return Ok(application);
    }

    /// <summary>Stores where a card refund goes, replacing any earlier choice.</summary>
    /// <param name="id">The refund's identifier.</param>
    /// <param name="request">The chosen targets and amounts; an empty list leaves the refund not applied.</param>
    /// <returns>200 OK with the refund and its new choice, 400 Bad Request if the choice isn't allowed (nothing is stored), or 404 Not Found if the expense doesn't exist.</returns>
    [HttpPut("{id:guid}/refund-application")]
    [ProducesResponseType(typeof(RefundApplicationDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RefundApplicationDTO>> ApplyRefund(Guid id, [FromBody] RefundApplicationUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var application = await _cardRefundService.ApplyAsync(id, request);
        return Ok(application);
    }

    /// <summary>Removes the choice made for a card refund, which makes it not decided again.</summary>
    /// <param name="id">The refund's identifier.</param>
    /// <returns>200 OK with the refund and its targets, 400 Bad Request if the expense isn't a refund that can be applied, or 404 Not Found if the expense doesn't exist.</returns>
    [HttpDelete("{id:guid}/refund-application")]
    [ProducesResponseType(typeof(RefundApplicationDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RefundApplicationDTO>> RemoveRefundChoice(Guid id)
    {
        var application = await _cardRefundService.RemoveChoiceAsync(id);
        return Ok(application);
    }

    /// <summary>Returns expense totals grouped by category for a given month.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month (1-12).</param>
    /// <returns>200 OK with the per-category totals.</returns>
    [HttpGet("month/{year:int}/{month:int}/category-totals")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryTotalDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<CategoryTotalDTO>> GetCategoryTotalsByMonth(int year, int month)
    {
        var result = _expenseService.GetCategoryTotalsByMonth(year, month);
        return Ok(result);
    }
}
