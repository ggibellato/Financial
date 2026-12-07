using Financial.Investment.Domain.Rules;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CnpjRulesTests
{
    [Theory]
    [InlineData("11222333000181", "11222333000181")]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData(" 11.222.333/0001-81 ", "11222333000181")]
    [InlineData("11444777000161", "11444777000161")]
    public void Normalize_ValidDigitsOrMask_ReturnsTheFourteenDigits(string input, string expected)
    {
        CnpjRules.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_Blank_ReturnsNull(string? input)
    {
        CnpjRules.Normalize(input).Should().BeNull();
    }

    [Theory]
    [InlineData("11222333000182")]
    [InlineData("11222333000191")]
    [InlineData("1122233300018")]
    [InlineData("112223330001811")]
    [InlineData("00000000000000")]
    [InlineData("11111111111111")]
    [InlineData("1122233300018A")]
    public void Normalize_Invalid_Throws(string input)
    {
        var act = () => CnpjRules.Normalize(input);

        act.Should().Throw<ArgumentException>().WithMessage("Enter a valid 14-digit CNPJ.");
    }

    [Fact]
    public void Format_FourteenDigits_ReturnsTheMask()
    {
        CnpjRules.Format("11222333000181").Should().Be("11.222.333/0001-81");
    }

    [Theory]
    [InlineData("1122233300018")]
    [InlineData("11.222.333/0001-81")]
    [InlineData("")]
    public void Format_InvalidInput_Throws(string input)
    {
        var act = () => CnpjRules.Format(input);

        act.Should().Throw<ArgumentException>().WithMessage("Enter a valid 14-digit CNPJ.");
    }

    [Theory]
    [InlineData("11222333000181", true)]
    [InlineData("59281253000123", true)]
    [InlineData("59281252000123", false)]
    [InlineData("1122233300018", false)]
    [InlineData("11.222.333/0001-81", false)]
    [InlineData("11111111111111", false)]
    public void IsValid_ChecksDigitsLengthAndCheckDigits(string digits, bool expected)
    {
        CnpjRules.IsValid(digits).Should().Be(expected);
    }
}