using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class AssetLineTests
{
    [Fact]
    public void Create_KeepsTheTrimmedFieldsAndAssignsAnId()
    {
        var line = AssetLine.Create("  Chip ", AssetSection.UnitedKingdom, Currency.GBP, " Two ISA accounts ");

        using (new AssertionScope())
        {
            line.Id.Should().NotBeEmpty();
            line.Name.Should().Be("Chip");
            line.Section.Should().Be(AssetSection.UnitedKingdom);
            line.Currency.Should().Be(Currency.GBP);
            line.Note.Should().Be("Two ISA accounts");
            line.IsActive.Should().BeTrue();
        }
    }

    [Fact]
    public void Update_ChangesEveryFieldAndKeepsTheId()
    {
        var line = CreateChip();
        var id = line.Id;

        line.Update(" Cover ", AssetSection.LifeInsurance, Currency.BRL, " Family ", isActive: false, hasValues: false);

        using (new AssertionScope())
        {
            line.Id.Should().Be(id);
            line.Name.Should().Be("Cover");
            line.Section.Should().Be(AssetSection.LifeInsurance);
            line.Currency.Should().Be(Currency.BRL);
            line.Note.Should().Be("Family");
            line.IsActive.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutAName_Throws(string? name)
    {
        var act = () => AssetLine.Create(name!, AssetSection.Brazil, Currency.BRL);

        act.Should().Throw<ArgumentException>().WithMessage("Name is required.");
    }

    [Fact]
    public void Create_WithNameAndNoteAtTheirLimits_IsAccepted()
    {
        var line = AssetLine.Create(new string('n', 100), AssetSection.Brazil, Currency.BRL, new string('o', 500));

        line.Name.Should().HaveLength(100);
        line.Note.Should().HaveLength(500);
    }

    [Fact]
    public void Create_WithNameOverTheLimit_Throws()
    {
        var act = () => AssetLine.Create(new string('n', 101), AssetSection.Brazil, Currency.BRL);

        act.Should().Throw<ArgumentException>().WithMessage("Name can have at most 100 characters.");
    }

    [Fact]
    public void Create_WithNoteOverTheLimit_Throws()
    {
        var act = () => AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, new string('o', 501));

        act.Should().Throw<ArgumentException>().WithMessage("Note can have at most 500 characters.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithABlankNote_StoresNone(string? note)
    {
        AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, note).Note.Should().BeNull();
    }

    [Theory]
    [InlineData(AssetSection.Brazil, Currency.BRL)]
    [InlineData(AssetSection.UnitedKingdom, Currency.GBP)]
    [InlineData(AssetSection.LifeInsurance, Currency.BRL)]
    [InlineData(AssetSection.LifeInsurance, Currency.GBP)]
    public void Create_WithACurrencyOfItsSection_IsAccepted(AssetSection section, Currency currency)
    {
        AssetLine.Create("Line", section, currency).Currency.Should().Be(currency);
    }

    [Theory]
    [InlineData(AssetSection.Brazil, Currency.GBP, "A line in Brazil must be in BRL.")]
    [InlineData(AssetSection.UnitedKingdom, Currency.BRL, "A line in United Kingdom must be in GBP.")]
    [InlineData(AssetSection.LifeInsurance, Currency.USD, "A line in Life insurance must be in BRL or GBP.")]
    public void Create_WithACurrencyOutsideItsSection_Throws(AssetSection section, Currency currency, string message)
    {
        var act = () => AssetLine.Create("Line", section, currency);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void Create_WithAnUndefinedSection_Throws()
    {
        var act = () => AssetLine.Create("Line", (AssetSection)99, Currency.GBP);

        act.Should().Throw<ArgumentException>().WithMessage("Asset section '99' is not defined.");
    }

    [Theory]
    [InlineData("", Currency.GBP, null)]
    [InlineData("Renamed", Currency.BRL, null)]
    [InlineData("Renamed", Currency.GBP, 501)]
    public void Update_WhenRefused_ChangesNothing(string name, Currency currency, int? noteLength)
    {
        var line = CreateChip();
        var note = noteLength is { } length ? new string('o', length) : null;

        var act = () => line.Update(name, AssetSection.UnitedKingdom, currency, note, isActive: false, hasValues: false);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>();
            line.Name.Should().Be("Chip");
            line.Currency.Should().Be(Currency.GBP);
            line.Note.Should().Be("Two ISA accounts");
            line.IsActive.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(AssetSection.UnitedKingdom, Currency.GBP)]
    [InlineData(AssetSection.LifeInsurance, Currency.BRL)]
    public void Update_WithValues_RefusesAnotherSectionOrCurrency(AssetSection section, Currency currency)
    {
        var cover = AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.GBP);

        var act = () => cover.Update("Renamed", section, currency, null, isActive: true, hasValues: true);

        act.Should().Throw<ArgumentException>().WithMessage("The section and currency can't change after a value was saved.");
        cover.Name.Should().Be("Cover");
    }

    [Fact]
    public void Update_WithValues_StillChangesTheOtherFields()
    {
        var chip = CreateChip();

        chip.Update("Chip ISA", AssetSection.UnitedKingdom, Currency.GBP, null, isActive: false, hasValues: true);

        chip.Name.Should().Be("Chip ISA");
        chip.IsActive.Should().BeFalse();
    }

    public static TheoryData<Account> AccountsThatSuggestAValue =>
        [TestAccounts.Bank("Chase"), TestAccounts.Savings("Rainy day"), TestAccounts.Pots("Reserva")];

    [Theory]
    [MemberData(nameof(AccountsThatSuggestAValue))]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-01")]
    public void SourceAccount_BankSavingsOrPots_IsLinkedAndUnlinked(Account account)
    {
        var chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: account);
        var linked = chip.SourceAccount;

        LinkTo(chip, null);

        linked.Should().BeSameAs(account);
        chip.SourceAccount.Should().BeNull();
    }

    [Fact]
    public void SourceAccount_CardOrSettlement_IsRefused()
    {
        var chip = CreateChip();

        var card = () => LinkTo(chip, TestAccounts.CreditCard("Chase Card"));
        var settlement = () => LinkTo(chip, TestAccounts.Settlement("Family", [Currency.BRL, Currency.GBP], "Ariana"));

        using (new AssertionScope())
        {
            card.Should().Throw<ArgumentException>().WithMessage("Chase Card can't suggest a value.");
            settlement.Should().Throw<ArgumentException>().WithMessage("Family can't suggest a value.");
            chip.SourceAccount.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-01")]
    public void Update_ToACurrencyItsSourceIsNotIn_IsRefusedUnlessTheLinkGoesToo()
    {
        var chase = TestAccounts.Bank("Chase");
        var cover = AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.GBP, sourceAccount: chase);

        var keepingTheLink = () => cover.Update("Renamed", AssetSection.LifeInsurance, Currency.BRL, null, isActive: true, hasValues: false, chase);

        using (new AssertionScope())
        {
            keepingTheLink.Should().Throw<ArgumentException>().WithMessage("Chase isn't in BRL.");
            cover.Name.Should().Be("Cover");
            cover.Currency.Should().Be(Currency.GBP);
            cover.SourceAccount.Should().BeSameAs(chase);
        }

        cover.Update("Cover", AssetSection.LifeInsurance, Currency.BRL, null, isActive: true, hasValues: false);

        cover.Currency.Should().Be(Currency.BRL);
        cover.SourceAccount.Should().BeNull();
    }

    [Fact]
    public void SourceAccount_Inactive_IsRefusedWhenNewAndKeptWhenAlreadyLinked()
    {
        var chase = TestAccounts.Bank("Chase");
        var chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: chase);
        chase.SetActive(false);

        var newLink = () => AssetLine.Create("XE", AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: chase);
        LinkTo(chip, chase);

        newLink.Should().Throw<ArgumentException>().WithMessage("Chase is inactive.");
        chip.SourceAccount.Should().BeSameAs(chase);
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public void SourceBroker_IsLinkedAndUnlinked()
    {
        var xpi = BrokerPortfolios.Create("XPI", ["FII"]);
        var line = AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL, sourceBroker: xpi);
        var linked = line.SourceBroker;

        LinkTo(line, null);

        linked.Should().BeSameAs(xpi);
        line.SourceBroker.Should().BeNull();
    }

    [Fact]
    public void Update_WithAnAccountAndABroker_IsRefusedAndChangesNothing()
    {
        var chase = TestAccounts.Bank("Chase");
        var chip = AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: chase);

        var act = () => chip.Update(
            "Renamed", chip.Section, chip.Currency, null, isActive: true, hasValues: false, chase, BrokerPortfolios.Create("FreeTrade", ["ETF"]));

        act.Should().Throw<ArgumentException>().WithMessage("A line can have only one source.");
        chip.Name.Should().Be("Chip");
        chip.SourceBroker.Should().BeNull();
    }

    private static void LinkTo(AssetLine line, Account? account) =>
        line.Update(line.Name, line.Section, line.Currency, line.Note, line.IsActive, hasValues: false, account);

    private static AssetLine CreateChip() => AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, "Two ISA accounts");
}
