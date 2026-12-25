using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

[ApiController]
[Route("accounts")]
public sealed class StatementMinimumPaymentsController : ControllerBase
{
    private readonly IStatementMinimumPaymentService _statementMinimumPaymentService;

    public StatementMinimumPaymentsController(IStatementMinimumPaymentService statementMinimumPaymentService)
    {
        _statementMinimumPaymentService = statementMinimumPaymentService ?? throw new ArgumentNullException(nameof(statementMinimumPaymentService));
    }

    [HttpPut("{accountId:guid}/statements/{year:int}/{month:int}/minimum-payment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetMinimumPayment(Guid accountId, int year, int month, [FromBody] StatementMinimumPaymentUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        await _statementMinimumPaymentService.SetMinimumPaymentAsync(accountId, year, month, request);
        return NoContent();
    }
}
