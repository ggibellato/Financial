using Financial.Investment.Application.DTOs;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

internal static class AssetMutationOutcome
{
    public static AssetDetailsDTO? Reject(ITelemetrySpan span, ILogger logger, string operationName)
    {
        span.MarkRejected();
        logger.LogWarning("{Operation} rejected", operationName);
        return null;
    }

    public static AssetDetailsDTO? Complete(ITelemetrySpan span, ILogger logger, string operationName, AssetDetailsDTO? result)
    {
        if (result is null)
        {
            return Reject(span, logger, operationName);
        }

        span.MarkSuccess();
        logger.LogInformation("{Operation} completed", operationName);
        return result;
    }
}
