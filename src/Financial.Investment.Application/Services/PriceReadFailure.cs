using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;

namespace Financial.Investment.Application.Services;

internal static class PriceReadFailure
{
    public static string Describe(Exception failure) => string.Join(" ", ReasonsIn(failure).Distinct());

    private static IEnumerable<string> ReasonsIn(Exception failure) =>
        failure.InnerException is AggregateException attempts
            ? attempts.InnerExceptions.SelectMany(ReasonsIn)
            : [ReasonFor(failure)];

    private static string ReasonFor(Exception failure) => failure switch
    {
        PriceSourceUnavailableException unavailable => ReasonFor(unavailable.Issue),
        ArgumentException { ParamName: { } parameter } invalid => invalid.Message.Replace($" (Parameter '{parameter}')", string.Empty, StringComparison.Ordinal),
        _ => failure.Message
    };

    private static string ReasonFor(PriceLookupIssue issue) => issue switch
    {
        PriceLookupIssue.SourceUnreachable => "The source could not be reached.",
        PriceLookupIssue.FundHasSubclasses => "The fund has subclasses, so there is no single quota value.",
        _ => "No value was found for this asset."
    };
}
