namespace Financial.Integrations.GoogleSignIn;

public interface IGoogleProofChecker
{
    Task<GoogleProofAnswer> CheckAsync(string proof);
}
