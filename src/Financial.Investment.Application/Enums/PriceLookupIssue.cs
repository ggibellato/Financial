namespace Financial.Investment.Application.Enums;

public enum PriceLookupIssue
{
    SourceUnreachable,
    NotFound,
    FundHasSubclasses,
    NotSaved,
    BeforeAvailableHistory
}
