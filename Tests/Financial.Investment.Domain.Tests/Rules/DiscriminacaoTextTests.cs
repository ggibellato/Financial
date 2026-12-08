using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class DiscriminacaoTextTests
{
    private const string FundCnpj = "09552812000114";
    private const string AdministratorCnpj = "59281253000123";
    private const string BrokerCnpj = "02332886000104";

    [Fact]
    public void Build_WithAdministrator_IsVariationA()
    {
        var (text, variation) = DiscriminacaoText.Build(Parts());

        text.Should().Be("BTCI11, BTG CREDITO IMOB FII, BTG PACTUAL SERVICOS FINANCEIROS 59.281.253/0001-23, "
            + "XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365");
        variation.Should().Be(DiscriminacaoVariation.A);
    }

    [Fact]
    public void Build_WithoutAdministrator_IsVariationCWithTheFundCnpj()
    {
        var (text, variation) = DiscriminacaoText.Build(Parts() with { AdministratorName = null, AdministratorCnpj = null });

        text.Should().Be("BTCI11, BTG CREDITO IMOB FII 09.552.812/0001-14, "
            + "XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365");
        variation.Should().Be(DiscriminacaoVariation.C);
    }

    [Fact]
    public void Build_WithoutFundName_LeavesTheNameOut()
    {
        var (text, _) = DiscriminacaoText.Build(Parts() with { FundName = null, AdministratorName = null, AdministratorCnpj = null });

        text.Should().StartWith("BTCI11, 09.552.812/0001-14, XP INVESTIMENTOS");
    }

    [Theory]
    [InlineData(null, BrokerCnpj)]
    [InlineData("XP Investimentos CCTVM S/A", null)]
    [InlineData("  ", BrokerCnpj)]
    public void Build_WithoutBrokerLegalNameOrCnpj_LeavesTheBrokerPartOut(string? legalName, string? cnpj)
    {
        var (text, _) = DiscriminacaoText.Build(Parts() with { BrokerLegalName = legalName, BrokerCnpj = cnpj });

        text.Should().Be("BTCI11, BTG CREDITO IMOB FII, BTG PACTUAL SERVICOS FINANCEIROS 59.281.253/0001-23. "
            + "CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365");
    }

    [Fact]
    public void Build_RemovesAccentsAndUppercases()
    {
        var (text, _) = DiscriminacaoText.Build(Parts() with { FundName = "Crédito Imobiliário Ação 1ª Emissão Nº 2", AdministratorName = "Serviços Financeiros" });

        text.Should().Contain("CREDITO IMOBILIARIO ACAO 1A EMISSAO NO 2, SERVICOS FINANCEIROS");
        text.Should().NotMatchRegex("[a-z]").And.MatchRegex("^[\\x20-\\x7E]+$");
    }

    [Theory]
    [InlineData("10.26", "10,26")]
    [InlineData("1234.5", "1.234,50")]
    [InlineData("1234567.891", "1.234.567,89")]
    [InlineData("10.125", "10,13")]
    public void Build_AverageCost_HasTwoDecimalsADecimalCommaAndThousandDots(string averageCost, string expected)
    {
        var (text, _) = DiscriminacaoText.Build(Parts() with { AverageCost = decimal.Parse(averageCost, System.Globalization.CultureInfo.InvariantCulture) });

        text.Should().Contain($"CUSTO MEDIO: R$ {expected} TOTAL");
    }

    [Theory]
    [InlineData("365", "365")]
    [InlineData("1250", "1250")]
    [InlineData("12.5", "12,5")]
    [InlineData("10.09000000", "10,09")]
    public void Build_Quantity_HasNoDecimalsWhenWholeAndADecimalCommaOtherwise(string quantity, string expected)
    {
        var (text, _) = DiscriminacaoText.Build(Parts() with { Quantity = decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture) });

        text.Should().EndWith($"TOTAL DE COTAS: {expected}");
    }

    [Theory]
    [InlineData("HGLG11-2", "HGLG11")]
    [InlineData("VILG11-1", "VILG11")]
    [InlineData("RBRR11(OLD)", "RBRR11")]
    [InlineData("hglg11", "HGLG11")]
    [InlineData("AB", "AB")]
    public void BaseTicker_IsTheLeadingB3Code(string ticker, string expected)
    {
        DiscriminacaoText.BaseTicker(ticker).Should().Be(expected);
    }

    private static DiscriminacaoParts Parts() => new(
        "BTCI11",
        "BTG CRÉDITO IMOB FII",
        FundCnpj,
        "BTG PACTUAL SERVICOS FINANCEIROS",
        AdministratorCnpj,
        "XP INVESTIMENTOS CCTVM S/A",
        BrokerCnpj,
        10.26m,
        365m);
}
