using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public sealed record AssetQuote(DateOnly Date, decimal Price, string SourceReference);

public sealed record AssetQuoteOnDate(AssetQuote? Quote, PriceLookupIssue? Issue)
{
    public static AssetQuoteOnDate Found(DateOnly date, decimal price, string sourceReference) => new(new AssetQuote(date, price, sourceReference), null);

    public static AssetQuoteOnDate Missing(PriceLookupIssue issue) => new(null, issue);
}
