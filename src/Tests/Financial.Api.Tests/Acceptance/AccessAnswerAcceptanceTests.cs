using System.Net;
using Financial.Api.Tests.Access;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class AccessAnswerAcceptanceTests
{
    private const string AccessAnswer = "/api/v1/financial/access";
    private const string AdminAnswer = """{"email":"admin@example.com","role":"admin","canSave":true,"readOnlyReason":null}""";
    private const string ViewerAnswer = """{"email":"viewer@example.com","role":"viewer","canSave":false,"readOnlyReason":"readOnlyAccess"}""";
    private const string ViewerMadeAdminAnswer = """{"email":"viewer@example.com","role":"admin","canSave":true,"readOnlyReason":null}""";
    private const string CheckOffAnswer = """{"email":null,"role":"admin","canSave":true,"readOnlyReason":null}""";

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-01")]
    public async Task Admin_CanSave()
    {
        await using var host = new AccessTestHost();

        (await AnswerAsync(host, " ADMIN@example.com ")).Should().Be(AdminAnswer);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-01")]
    public async Task Viewer_CannotSave_WithTheReason()
    {
        await using var host = new AccessTestHost();

        (await AnswerAsync(host, "Viewer@Example.com")).Should().Be(ViewerAnswer);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-06")]
    public async Task WithTheCheckOff_AnswersAdminWithNoEmail()
    {
        await using var host = new AccessTestHost(requirePerson: false);

        using var _ = new AssertionScope();
        (await AnswerAsync(host, email: null)).Should().Be(CheckOffAnswer);
        (await AnswerAsync(host, TemporaryAccessFile.ViewerEmail)).Should().Be(CheckOffAnswer);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-04")]
    public async Task ChangingARoleInTheFile_ChangesTheNextAnswer()
    {
        var twoAdmins = TemporaryAccessFile.AdminAndViewer.Replace("\"viewer\"", "\"admin\"");
        await using var host = new AccessTestHost(twoAdmins);
        var before = await AnswerAsync(host, TemporaryAccessFile.ViewerEmail);

        host.AccessFile.Write(TemporaryAccessFile.AdminAndViewer);
        var after = await AnswerAsync(host, TemporaryAccessFile.ViewerEmail);

        using var _ = new AssertionScope();
        before.Should().Be(ViewerMadeAdminAnswer);
        after.Should().Be(ViewerAnswer);
    }

    private static async Task<string> AnswerAsync(AccessTestHost host, string? email)
    {
        using var response = await host.GetAsync(AccessAnswer, email);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }
}
