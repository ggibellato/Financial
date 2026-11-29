using Financial.Investment.Application.Enums;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.Exceptions;

public sealed class PriceSourceUnavailableException : Exception
{
    public PriceSourceUnavailableException(PriceSource source, PriceLookupIssue issue, Exception? innerException = null)
        : base("The price source could not provide a price.", innerException)
    {
        PriceSource = source;
        Issue = issue;
    }

    public PriceSource PriceSource { get; }

    public PriceLookupIssue Issue { get; }
}
