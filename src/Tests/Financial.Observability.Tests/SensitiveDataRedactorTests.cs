using Financial.Integrations.Observability;
using FluentAssertions;

namespace Financial.Observability.Tests;

[Trait("Category", "Unit")]
public class SensitiveDataRedactorTests
{
    private readonly SensitiveDataRedactor _sut = new([]);

    [Theory]
    [InlineData("password")]
    [InlineData("newPassword")]
    [InlineData("client_secret")]
    [InlineData("refresh-token")]
    [InlineData("ApiKey")]
    [InlineData("Authorization")]
    [InlineData("cardNumber")]
    [InlineData("iban")]
    [InlineData("sortCode")]
    [InlineData("cvv")]
    [InlineData("key")]
    public void RedactJson_MasksField_WhenNameIsSensitive(string fieldName)
    {
        var result = _sut.RedactJson($$"""{"{{fieldName}}":"hunter2","note":"kept"}""");

        result.Should().Be($$"""{"{{fieldName}}":"[REDACTED]","note":"kept"}""");
    }

    [Fact]
    public void RedactJson_KeepsAmountDescriptionIdsAndDates()
    {
        const string json =
            """{"date":"2026-07-15","description":"Weekly groceries","value":54.32,"categoryId":"8f3b1c1a-2e3a-4b1a-9a7f-600000000008","code":"VWRL","isPaid":true,"creditCardId":null}""";

        _sut.RedactJson(json).Should().Be(json);
    }

    [Fact]
    public void RedactJson_MasksSensitiveFields_InsideNestedObjectsAndArrays()
    {
        var result = _sut.RedactJson("""{"items":[{"token":"abc","value":1}],"auth":{"secret":"x"}}""");

        result.Should().Be("""{"items":[{"token":"[REDACTED]","value":1}],"auth":{"secret":"[REDACTED]"}}""");
    }

    [Theory]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMifQ.c2lnbmF0dXJl")]
    [InlineData("Bearer abc.def")]
    [InlineData("basic dXNlcjpwYXNz")]
    [InlineData("ya29a0AfH6SMBx3kQ9vLmN2pRtY7uW1zXcV5bN8")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("4111-1111-1111-1111")]
    public void RedactJson_MasksSecretLookingValue_UnderHarmlessName(string value)
    {
        var result = _sut.RedactJson($$"""{"notes":"{{value}}"}""");

        result.Should().Be("""{"notes":"[REDACTED]"}""");
    }

    [Fact]
    public void RedactJson_MasksCardNumber_SentAsJsonNumber()
    {
        _sut.RedactJson("""{"reference":4111111111111111}""").Should().Be("""{"reference":"[REDACTED]"}""");
    }

    [Theory]
    [InlineData("4111111111111112")]
    [InlineData("Supermarket weekly shop at Tesco")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefgh")]
    public void RedactJson_KeepsValue_ThatOnlyResemblesASecret(string value)
    {
        var json = $$"""{"notes":"{{value}}"}""";

        _sut.RedactJson(json).Should().Be(json);
    }

    [Fact]
    public void RedactJson_MasksAdditionalConfiguredField_IgnoringCaseAndSeparators()
    {
        var sut = new SensitiveDataRedactor(["holder_name"]);

        sut.RedactJson("""{"HolderName":"Jane","value":10}""").Should().Be("""{"HolderName":"[REDACTED]","value":10}""");
    }

    [Fact]
    public void RedactJson_MasksSecretsInTopLevelArray()
    {
        _sut.RedactJson("""[{"password":"p"},"Bearer x"]""").Should().Be("""[{"password":"[REDACTED]"},"[REDACTED]"]""");
    }

    [Fact]
    public void RedactJson_ReturnsPlaceholder_WhenObjectRepeatsAKey()
    {
        _sut.RedactJson("""{"description":"a","description":"b"}""").Should().Be("[REDACTED: invalid JSON]");
    }

    [Theory]
    [InlineData("{\"password\":\"p\"")]
    [InlineData("password=p")]
    public void RedactJson_ReturnsPlaceholder_WhenBodyIsNotValidJson(string body)
    {
        _sut.RedactJson(body).Should().Be("[REDACTED: invalid JSON]");
    }
}
