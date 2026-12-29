using Financial.Api.Access;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Access;

[Trait("Category", "Unit")]
public class AccessFileTests
{
    private const string Secret = TemporaryAccessFile.Secret;
    private const string Admin = """{ "email": "admin@example.com", "role": "admin" }""";

    [Fact]
    public void Read_AValidFile_GivesThePeopleAndTheSecret()
    {
        var read = AccessFile.TryRead(
            FileWith(Secret, """{ "email": " Admin@Example.com ", "role": "ADMIN" }""", """{ "email": "viewer@example.com", "role": "viewer" }"""),
            out var file,
            out _);

        read.Should().BeTrue();
        using var scope = new AssertionScope();
        file!.Find("admin@example.com").Should().Be(new SignedInPerson("Admin@Example.com", AccessRole.Admin));
        file.Find(" VIEWER@example.com ").Should().Be(new SignedInPerson("viewer@example.com", AccessRole.Viewer));
        file.Find("stranger@example.com").Should().BeNull();
        file.HasSecret(Secret).Should().BeTrue();
        file.HasSecret(Secret.ToUpperInvariant()).Should().BeFalse();
        file.HasSecret(Secret[..^1]).Should().BeFalse();
    }

    [Theory]
    [InlineData(31, false)]
    [InlineData(32, true)]
    public void Read_TheSecret_NeedsAtLeast32Characters(int length, bool valid)
    {
        AccessFile.TryRead(FileWith(new string('s', length), Admin), out _, out var problem).Should().Be(valid);

        problem.Should().Be(valid ? null : AccessFileProblem.NoSecret);
    }

    [Theory]
    [InlineData(TemporaryAccessFile.AdminAndViewer, false)]
    [InlineData(TemporaryAccessFile.PublicAddressNotReadOnly, false)]
    [InlineData(TemporaryAccessFile.PublicAddressReadOnly, true)]
    public void Read_TheSwitchOfThePublicAddress_IsOffUnlessTurnedOn(string json, bool readOnly)
    {
        AccessFile.TryRead(json, out var file, out _).Should().BeTrue();

        file!.IsPublicAddressReadOnly.Should().Be(readOnly);
    }

    public static TheoryData<string, string> InvalidFiles() => new()
    {
        { "", nameof(AccessFileProblem.NotValidJson) },
        { "null", nameof(AccessFileProblem.NotValidJson) },
        { """{ "doorInSecret": """, nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": "admin@example.com" }""", nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": [], "people": [{{Admin}}] }""", nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": [{{Admin}}], "publicAddressReadOnly": "true" }""", nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": [{{Admin}}], "publicAddressReadOnly": 1 }""", nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": [{{Admin}}], "publicAddressReadOnly": null }""", nameof(AccessFileProblem.NotValidJson) },
        { $$"""{ "doorInSecret": "{{Secret}}", "people": [{{Admin}}], "readOnly": true }""", nameof(AccessFileProblem.UnknownKey) },
        { $$"""{ "doorInSecret": "{{Secret}}", "People": [{{Admin}}] }""", nameof(AccessFileProblem.UnknownKey) },
        { FileWith(Secret, Admin, """{ "mail": "viewer@example.com", "role": "viewer" }"""), nameof(AccessFileProblem.UnknownKey) },
        { $$"""{ "people": [{{Admin}}] }""", nameof(AccessFileProblem.NoSecret) },
        { FileWith(Secret, Admin, "null"), nameof(AccessFileProblem.InvalidPerson) },
        { FileWith(Secret, Admin, """{ "email": " ", "role": "viewer" }"""), nameof(AccessFileProblem.InvalidPerson) },
        { FileWith(Secret, Admin, """{ "email": "viewer@example.com" }"""), nameof(AccessFileProblem.InvalidPerson) },
        { FileWith(Secret, Admin, """{ "email": "viewer@example.com", "role": "1" }"""), nameof(AccessFileProblem.InvalidPerson) },
        { FileWith(Secret, Admin, """{ "email": " ADMIN@example.com", "role": "viewer" }"""), nameof(AccessFileProblem.RepeatedEmail) },
        { FileWith(Secret, """{ "email": "viewer@example.com", "role": "viewer" }"""), nameof(AccessFileProblem.NoAdmin) },
        { $$"""{ "doorInSecret": "{{Secret}}" }""", nameof(AccessFileProblem.NoAdmin) }
    };

    [Theory]
    [MemberData(nameof(InvalidFiles))]
    public void Read_AnInvalidFile_SaysWhatIsWrong(string json, string expectedProblem)
    {
        AccessFile.TryRead(json, out var file, out var problem).Should().BeFalse();

        file.Should().BeNull();
        problem.ToString().Should().Be(expectedProblem);
    }

    private static string FileWith(string secret, params string[] people) =>
        $$"""{ "doorInSecret": "{{secret}}", "people": [{{string.Join(", ", people)}}] }""";
}
