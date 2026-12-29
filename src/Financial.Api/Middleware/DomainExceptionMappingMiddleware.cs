using Financial.CashFlow.Application.Exceptions;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Resilience;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Financial.Api.Middleware;

/// <summary>
/// Maps domain exceptions raised by Application services to the HTTP status code controllers
/// used to translate by hand, so no controller needs its own try/catch for these cases.
/// <para>
/// Both bounded contexts are mapped here. The BCL cases below already covered Investment, but a
/// condition Investment alone can raise needs its own entry or it falls through to a 500.
/// </para>
/// </summary>
internal sealed class DomainExceptionMappingMiddleware
{
    internal const string ProblemCodeKey = "code";

    private const string TransientRetryAfterSeconds = "30";
    private const string OverdraftProblemCode = "overdraftConfirmationRequired";
    private const string DuplicateNameProblemCode = "duplicateName";
    private const string PriceSourceUnavailableProblemCode = "priceSourceUnavailable";
    private const string ProblemPotNameKey = "potName";
    private const string ProblemBalanceKey = "balance";

    private readonly RequestDelegate _next;
    private readonly ILogger<DomainExceptionMappingMiddleware> _logger;

    public DomainExceptionMappingMiddleware(RequestDelegate next, ILogger<DomainExceptionMappingMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        // A well-formed request the domain refuses on its own rules - an overdraft not confirmed, a
        // still-referenced entity, a duplicate name, moving an asset onto itself or into a portfolio
        // that already holds one by that name. 409 rather than 400 because the request is not
        // malformed, and the distinction is what tells a client whether re-sending the same body
        // could ever succeed.
        //
        // InvestmentRuleViolationException is deliberately its own type rather than
        // InvalidOperationException: Infrastructure already throws that for genuine upstream faults
        // (an unreadable Yahoo Finance response, a missing price fetcher), and catching it here
        // would relabel those as client conflicts and hide real defects behind a 409.
        catch (Exception ex) when (ex is OverdraftConfirmationRequiredException
            or ReserveMovementLinkedToIncomeException
            or StatementPaymentConflictException
            or LinkedOperationConflictException
            or EntityInUseException
            or DuplicateNameException
            or DuplicateRecordDateException
            or InvestmentRuleViolationException)
        {
            await HandleAsync(context, ex, StatusCodes.Status409Conflict);
        }
        catch (UnsupportedAssetClassException ex)
        {
            // 422 rather than 400: the request is well formed and the asset is real, there is just
            // no price source for its class. 400 would invite the client to fix the request, and a
            // 500 - what this used to be - invites a retry that can never succeed.
            await HandleAsync(context, ex, StatusCodes.Status422UnprocessableEntity);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or DividendNotFoundException)
        {
            await HandleAsync(context, ex, StatusCodes.Status404NotFound);
        }
        catch (ArgumentException ex)
        {
            await HandleAsync(context, ex, StatusCodes.Status400BadRequest);
        }
        catch (PriceSourceUnavailableException ex)
        {
            await HandleAsync(context, ex, StatusCodes.Status503ServiceUnavailable);
        }
        catch (TransientStorageException ex)
        {
            context.Response.Headers.RetryAfter = TransientRetryAfterSeconds;
            await HandleAsync(context, ex, StatusCodes.Status503ServiceUnavailable);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception, int statusCode)
    {
        // Log the exception *type* only, never its message. Domain exception messages embed
        // financial values and entity names (e.g. "exceeds Ariana's balance of 654.27"), which
        // must stay out of the log stream. The caller still gets the full message in the
        // response body - only the log is redacted.
        _logger.LogWarning(
            "Request {RequestMethod} {RequestRoute} rejected with {StatusCode} by {ErrorType}",
            LogValue.SingleLine(context.Request.Method),
            RoutePatternOf(context),
            statusCode,
            exception.GetType().Name);

        await WriteProblemAsync(context, statusCode, exception.Message, ProblemExtensionsOf(exception));
    }

    private static Dictionary<string, object?> ProblemExtensionsOf(Exception exception) =>
        exception switch
        {
            OverdraftConfirmationRequiredException overdraft => new()
            {
                [ProblemCodeKey] = OverdraftProblemCode,
                [ProblemPotNameKey] = overdraft.PotName,
                [ProblemBalanceKey] = overdraft.Balance
            },
            DuplicateNameException or InvestmentDuplicateNameException => new() { [ProblemCodeKey] = DuplicateNameProblemCode },
            PriceSourceUnavailableException => new() { [ProblemCodeKey] = PriceSourceUnavailableProblemCode },
            _ => []
        };

    internal static string RoutePatternOf(HttpContext context) =>
        (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";

    internal static async Task WriteProblemAsync(HttpContext context, int statusCode, string detail, Dictionary<string, object?> extensions)
    {
        context.Response.StatusCode = statusCode;

        var problemDetailsService = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = statusCode, Detail = detail, Extensions = extensions }
        });
    }
}
