namespace Financial.Integrations.WebPageParser;

public sealed class GoogleVerificationRequiredException : InvalidOperationException
{
    public GoogleVerificationRequiredException()
        : base("Google Finance answered with its verification page instead of the quote.")
    {
    }
}
