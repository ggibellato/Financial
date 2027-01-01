using System.Diagnostics.CodeAnalysis;

namespace Financial.Integrations.GoogleSignIn;

public enum GoogleProofProblem
{
    Invalid,
    Expired,
    MadeForAnotherClient,
    KeysUnavailable
}

public sealed class GoogleProofAnswer
{
    private GoogleProofAnswer(string? email, GoogleProofProblem? problem)
    {
        Email = email;
        Problem = problem;
    }

    public string? Email { get; }

    public GoogleProofProblem? Problem { get; }

    [MemberNotNullWhen(true, nameof(Email))]
    [MemberNotNullWhen(false, nameof(Problem))]
    public bool IsGood => Email is not null;

    public static GoogleProofAnswer Of(string email) => new(email, problem: null);

    public static GoogleProofAnswer Refused(GoogleProofProblem problem) => new(email: null, problem);
}
