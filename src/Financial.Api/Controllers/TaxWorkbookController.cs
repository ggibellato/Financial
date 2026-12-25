using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

[ApiController]
[Route("tax-workbook")]
public sealed class TaxWorkbookController : ControllerBase
{
    private readonly ITaxWorkbookService _taxWorkbookService;
    private readonly IBensEDireitosService _bensEDireitosService;

    public TaxWorkbookController(ITaxWorkbookService taxWorkbookService, IBensEDireitosService bensEDireitosService)
    {
        _taxWorkbookService = taxWorkbookService ?? throw new ArgumentNullException(nameof(taxWorkbookService));
        _bensEDireitosService = bensEDireitosService ?? throw new ArgumentNullException(nameof(bensEDireitosService));
    }

    [HttpGet("options")]
    [ProducesResponseType(typeof(IReadOnlyList<TaxWorkbookOptionDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<TaxWorkbookOptionDTO>> GetWorkbookOptions()
    {
        return Ok(_taxWorkbookService.GetWorkbookOptions());
    }

    [HttpGet]
    [ProducesResponseType(typeof(TaxWorkbookDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<TaxWorkbookDTO> GetWorkbook([FromQuery] string? jurisdiction, [FromQuery] string? taxYear)
    {
        return Ok(_taxWorkbookService.GetWorkbook(jurisdiction ?? string.Empty, taxYear ?? string.Empty));
    }

    /// <summary>Builds the IRPF Bens e Direitos Discriminação text and 31/12 values for one FII in a BR tax year.</summary>
    /// <param name="brokerName">The asset's broker name.</param>
    /// <param name="portfolioName">The asset's portfolio name.</param>
    /// <param name="assetName">The asset's name.</param>
    /// <param name="jurisdiction">The tax jurisdiction; only BR is accepted.</param>
    /// <param name="taxYear">The BR tax year, for example 2025.</param>
    /// <param name="scope">Which broker record (Active or Historic) holds the asset; defaults to Active.</param>
    /// <returns>200 OK with the text, or with a message when the FII has no fund CNPJ; 400 Bad Request for a non-FII asset or a tax year that is not a BR year; 404 Not Found if the asset doesn't exist.</returns>
    [HttpGet("bens-e-direitos/{brokerName}/{portfolioName}/{assetName}")]
    [ProducesResponseType(typeof(BensEDireitosDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BensEDireitosDTO>> GetBensEDireitos(
        string brokerName,
        string portfolioName,
        string assetName,
        [FromQuery] string? jurisdiction,
        [FromQuery] string? taxYear,
        [FromQuery] string? scope)
    {
        return Ok(await _bensEDireitosService.GetAsync(
            brokerName, portfolioName, assetName, InvestmentScopeParser.ParseOrDefault(scope), jurisdiction ?? string.Empty, taxYear ?? string.Empty));
    }
}
