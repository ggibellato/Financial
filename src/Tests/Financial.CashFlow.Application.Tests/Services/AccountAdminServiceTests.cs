using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AccountAdminServiceTests
{
    private static readonly DateOnly Today = TestClock.Today;

    private readonly StubCashFlowRepository _repository = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly FakeCreditCardCalendarSyncService _calendarSyncTrigger = new();
    private readonly AccountAdminService _sut;
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Account _chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private readonly Category _holidays = Category.Create("Holidays");
    private readonly Category _retired = Category.Create("Retired", isActive: false);
    private readonly Category _investimento = Category.Create("Investimento", isInvestment: true);

    public AccountAdminServiceTests()
    {
        _repository.Accounts.AddRange([_barclays, _chase]);
        _repository.Categories.AddRange([_holidays, _retired, _investimento]);
        _repository.BalanceAdjustments.Add(BalanceAdjustment.Create(new DateOnly(2026, 9, 3), _barclays, 0m, 0m, null));
        _sut = new AccountAdminService(_repository, _calendarSyncTrigger, TestClock.At(), _tracer, NullLogger<AccountAdminService>.Instance);
    }

    private static AccountCreateDTO NewBank(
        string name = "Monzo",
        string currency = "GBP",
        decimal? openingBalance = 250m,
        DateOnly? balanceStartDate = null,
        bool? roundUpEnabled = true,
        string templateName = "Bank") => new()
    {
        TemplateName = templateName,
        Name = name,
        Currency = currency,
        OpeningBalance = openingBalance,
        BalanceStartDate = balanceStartDate ?? Today,
        RoundUpEnabled = roundUpEnabled
    };

    private static AccountCreateDTO NewPots(Guid? categoryId) => new()
    {
        TemplateName = "Pots",
        Name = "Holiday pots",
        Currency = "GBP",
        CategoryId = categoryId
    };

    private static AccountUpdateDTO EditPots(Account account, Guid? categoryId) => new()
    {
        TemplateName = "Pots",
        Name = account.Name,
        Currency = "GBP",
        CategoryId = categoryId,
        IsActive = true
    };

    private static AccountUpdateDTO Edit(
        Account account,
        string? name = null,
        string currency = "GBP",
        bool isActive = true,
        decimal? openingBalance = 0m,
        bool? roundUpEnabled = false) => new()
    {
        TemplateName = "Bank",
        Name = name ?? account.Name,
        Currency = currency,
        OpeningBalance = openingBalance,
        BalanceStartDate = new DateOnly(2026, 1, 1),
        RoundUpEnabled = roundUpEnabled,
        IsActive = isActive
    };

    [Fact]
    public void GetTemplates_ListsEveryTemplateWithItsCurrenciesAndCapabilitiesInOrder()
    {
        var templates = _sut.GetTemplates();

        using (new AssertionScope())
        {
            templates.Select(template => template.Name).Should().Equal("Bank", "CreditCard", "Pots", "Settlement", "Savings");
            var bank = templates[0];
            bank.Currencies.Should().Equal("GBP");
            bank.Capabilities.Should().Equal(
                "HasOpeningBalance", "ReceivesIncome", "HasCategories", "CanSendTransfers",
                "CanReceiveTransfers", "CanReconcile", "CanPayBills", "SupportsRoundUp", "SupportsCashback", "HasExternalPayments");
            var card = templates[1];
            card.Currencies.Should().Equal("GBP");
            card.Capabilities.Should().Equal("HasCategories", "HasStatements", "ReceivesPayments");
            var pots = templates[2];
            pots.Currencies.Should().Equal("GBP");
            pots.Capabilities.Should().Equal("HasPots", "ReceivesIncomeSplit", "CanWithdraw");
            var settlement = templates[3];
            settlement.Currencies.Should().Equal("BRL", "GBP");
            settlement.Capabilities.Should().Equal("HasParticipants", "MultiCurrency", "CanSettle");
            var savings = templates[4];
            savings.Currencies.Should().Equal("GBP");
            savings.Capabilities.Should().Equal(
                "HasOpeningBalance", "ReceivesIncome", "HasCategories", "CanSendTransfers", "CanReceiveTransfers", "CanReconcile", "EarnsInterest", "HasExternalPayments");
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountAdminService.GetAccountTemplates");
        }
    }

    [Fact]
    public async Task CreateAsync_ValidBank_AddsAndSavesIt()
    {
        var result = await _sut.CreateAsync(NewBank(name: "  Monzo  "));

        using (new AssertionScope())
        {
            var created = _repository.Accounts.Should().ContainSingle(account => account.Name == "Monzo").Which;
            created.Template.Should().Be(AccountTemplate.Bank);
            created.OpeningBalance.Should().Be(OpeningBalance.Create(250m, Today));
            created.RoundsUp.Should().BeTrue();
            result.Id.Should().Be(created.Id);
            result.HasRecords.Should().BeFalse();
            result.OpeningBalance.Should().Be(250m);
            result.BalanceStartDate.Should().Be(Today);
            result.RoundUpEnabled.Should().BeTrue();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountAdminService.CreateAccount").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Theory]
    [InlineData("Barclays")]
    [InlineData("barclays")]
    [InlineData(" BARCLAYS ")]
    public async Task CreateAsync_DuplicateNameInAnyCase_ThrowsAndWritesNothing(string name)
    {
        var act = () => _sut.CreateAsync(NewBank(name: name));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage("An account named \"Barclays\" already exists.");
            _repository.Accounts.Should().HaveCount(2);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Theory]
    [InlineData("Cash", "GBP", "Unknown account template 'Cash'.")]
    [InlineData("Bank", "EUR", "Unknown currency 'EUR'.")]
    [InlineData("Bank", "BRL", "Bank accounts must be GBP.")]
    public async Task CreateAsync_UnknownTemplateOrNotAllowedCurrency_Throws(string templateName, string currency, string message)
    {
        var act = () => _sut.CreateAsync(NewBank(templateName: templateName, currency: currency));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(message);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task CreateAsync_MissingCapabilityFields_ThrowsTheFieldMessage()
    {
        var withoutOpening = () => _sut.CreateAsync(NewBank(openingBalance: null));
        var withoutStartDate = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Monzo", Currency = "GBP", OpeningBalance = 0m, RoundUpEnabled = false
        });
        var withoutRoundUp = () => _sut.CreateAsync(NewBank(roundUpEnabled: null));

        using (new AssertionScope())
        {
            (await withoutOpening.Should().ThrowAsync<ArgumentException>()).WithMessage("Opening balance is required.");
            (await withoutStartDate.Should().ThrowAsync<ArgumentException>()).WithMessage("Balance start date is required.");
            (await withoutRoundUp.Should().ThrowAsync<ArgumentException>()).WithMessage("Round-up is required.");
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task CreateAsync_FutureStartDate_Throws()
    {
        var act = () => _sut.CreateAsync(NewBank(balanceStartDate: Today.AddDays(1)));

        (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Balance start date can't be in the future.");
    }

    [Fact]
    public async Task UpdateAsync_ValidRequest_RenamesDeactivatesAndSaves()
    {
        var result = await _sut.UpdateAsync(_chase.Id, Edit(_chase, name: "Chase Saver", isActive: false, openingBalance: 80m));

        using (new AssertionScope())
        {
            _chase.Name.Should().Be("Chase Saver");
            _chase.IsActive.Should().BeFalse();
            _chase.OpeningBalance.Should().Be(OpeningBalance.Create(80m, new DateOnly(2026, 1, 1)));
            _chase.RoundsUp.Should().BeFalse();
            result.IsActive.Should().BeFalse();
            result.HasRecords.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountAdminService.UpdateAccount").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_chase.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateAsync_InactiveAccount_CanBeReactivated()
    {
        _barclays.SetActive(false);

        var result = await _sut.UpdateAsync(_barclays.Id, Edit(_barclays));

        using (new AssertionScope())
        {
            _barclays.IsActive.Should().BeTrue();
            result.HasRecords.Should().BeTrue();
        }
    }

    [Fact]
    public async Task UpdateAsync_KeepingItsOwnNameInAnotherCase_Succeeds()
    {
        await _sut.UpdateAsync(_chase.Id, Edit(_chase, name: "CHASE"));

        _chase.Name.Should().Be("CHASE");
    }

    [Fact]
    public async Task UpdateAsync_RenameToAnotherAccountInAnyCase_ThrowsAndWritesNothing()
    {
        var act = () => _sut.UpdateAsync(_chase.Id, Edit(_chase, name: "barclays"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<DuplicateNameException>()).WithMessage("An account named \"barclays\" already exists.");
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_CurrencyChangeWithRecords_ThrowsAndWritesNothing()
    {
        var act = () => _sut.UpdateAsync(_barclays.Id, Edit(_barclays, currency: "BRL"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>())
                .WithMessage("Template and currency can't change once the account has transactions or is linked.");
            _barclays.Currency.Should().Be(Currency.GBP);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_MissingOrFutureCapabilityFields_ThrowsAndLeavesTheAccountUntouched()
    {
        var withoutRoundUp = () => _sut.UpdateAsync(_chase.Id, Edit(_chase, name: "Chase Saver", roundUpEnabled: null));
        var futureStart = () => _sut.UpdateAsync(_chase.Id, new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase Saver", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today.AddDays(1), RoundUpEnabled = false, IsActive = true
        });

        using (new AssertionScope())
        {
            (await withoutRoundUp.Should().ThrowAsync<ArgumentException>()).WithMessage("Round-up is required.");
            (await futureStart.Should().ThrowAsync<ArgumentException>()).WithMessage("Balance start date can't be in the future.");
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_InvalidCashback_ThrowsBeforeChangingTheAccountAndRecordsAFailedSpan()
    {
        var request = new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase Saver", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, IsActive = true, CashbackEnabled = true
        };

        var act = () => _sut.UpdateAsync(_chase.Id, request);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Enter the cashback rate.");
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    private static readonly SavingsTerms RoundUpOnlyTerms =
        SavingsTerms.Create(InterestFrequency.Monthly, 1, isTaxFree: false, [InterestRate.Create(5m, new DateOnly(2026, 1, 1))], roundUpOnly: true);

    private static AccountUpdateDTO EditSavings(Account account, bool roundUpOnly, bool isActive = true) => new()
    {
        TemplateName = "Savings",
        Name = account.Name,
        Currency = "GBP",
        OpeningBalance = 0m,
        BalanceStartDate = Today,
        IsActive = isActive,
        Savings = new SavingsTermsDTO
        {
            InterestFrequency = "Monthly",
            PaymentDay = 1,
            IsTaxFree = false,
            Rates = [new InterestRateDTO { AnnualPercent = 5m, EffectiveFrom = new DateOnly(2026, 1, 1) }],
            RoundUpOnly = roundUpOnly
        }
    };

    private Account AddRoundUpSaverChaseRoutesTo()
    {
        var saver = TestAccounts.Savings("Round-up saver", RoundUpOnlyTerms);
        _repository.Accounts.Add(saver);
        _chase.SetRoundUpDestination(MoneyDestination.ToAccount(saver.Id), saver);
        return saver;
    }

    [Fact]
    public async Task UpdateAsync_RoundUpDestinationThatIsNotRoundUpOnly_ThrowsAndRecordsAFailedSpan()
    {
        var chaseSave = TestAccounts.Savings("Chase Save");
        _repository.Accounts.Add(chaseSave);
        var withDestination = new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase", Currency = "GBP", OpeningBalance = 0m, BalanceStartDate = Today,
            RoundUpEnabled = true, IsActive = true,
            RoundUpDestination = new MoneyDestinationDTO { Kind = "Account", AccountId = chaseSave.Id }
        };

        var act = () => _sut.UpdateAsync(_chase.Id, withDestination);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(Account.RoundUpDestinationMessage);
            _chase.RoundUpDestination.Should().Be(MoneyDestination.None);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_SwitchingRoundUpOnlyOnWithATransferIn_ThrowsAndRecordsAFailedSpan()
    {
        var chaseSave = TestAccounts.Savings("Chase Save");
        _repository.Accounts.Add(chaseSave);
        _repository.Transfers.Add(Transfer.Create(Today, _barclays, chaseSave, 50m, null, null, Today));

        var act = () => _sut.UpdateAsync(chaseSave.Id, EditSavings(chaseSave, roundUpOnly: true));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Chase Save already has money in that isn't a round-up or interest.");
            chaseSave.ReceivesOnlyRoundUps.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_DeactivatingARoundUpDestination_ThrowsAndRecordsAFailedSpan()
    {
        var saver = AddRoundUpSaverChaseRoutesTo();

        var act = () => _sut.UpdateAsync(saver.Id, EditSavings(saver, roundUpOnly: true, isActive: false));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Round-up saver receives Chase's round-ups.");
            saver.IsActive.Should().BeTrue();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task DeleteAsync_ARoundUpDestination_ThrowsAndKeepsIt()
    {
        var saver = AddRoundUpSaverChaseRoutesTo();

        var act = () => _sut.DeleteAsync(saver.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Round-up saver receives Chase's round-ups.");
            _repository.Accounts.Should().Contain(saver);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.DeleteAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_CapabilityFieldTheTemplateLacks_Throws()
    {
        var wallet = Account.CreateWithCapabilities("Wallet", Currency.GBP, new HashSet<Capability>());
        _repository.Accounts.Add(wallet);
        var request = new AccountUpdateDTO
        {
            TemplateName = wallet.TemplateName, Name = "Wallet", Currency = "GBP", OpeningBalance = 10m, IsActive = true
        };

        var act = () => _sut.UpdateAsync(wallet.Id, request);

        (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Wallet has no opening balance.");
    }

    [Fact]
    public async Task UpdateAsync_RoundUpOnATemplateWithoutIt_Throws()
    {
        var wallet = Account.CreateWithCapabilities("Wallet", Currency.GBP, new HashSet<Capability>());
        _repository.Accounts.Add(wallet);
        var request = new AccountUpdateDTO
        {
            TemplateName = wallet.TemplateName, Name = "Wallet", Currency = "GBP", RoundUpEnabled = true, IsActive = true
        };

        var act = () => _sut.UpdateAsync(wallet.Id, request);

        (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Wallet does not support round-up.");
    }

    [Fact]
    public async Task UpdateAsync_UnknownId_ThrowsKeyNotFound()
    {
        var act = () => _sut.UpdateAsync(Guid.NewGuid(), Edit(_chase));

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task DeleteAsync_UnusedAccount_RemovesAndSaves()
    {
        await _sut.DeleteAsync(_chase.Id);

        using (new AssertionScope())
        {
            _repository.Accounts.Should().NotContain(_chase);
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountAdminService.DeleteAccount").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_chase.Id.ToString());
        }
    }

    [Fact]
    public async Task DeleteAsync_AccountWithRecords_ThrowsEntityInUseAndKeepsIt()
    {
        var act = () => _sut.DeleteAsync(_barclays.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Barclays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(_barclays);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteAsync_PotsAccountNamedByAnInvestmentAccount_ThrowsEntityInUseAndKeepsIt()
    {
        var holidays = TestAccounts.Pots("Holidays", category: _holidays);
        _repository.Accounts.Add(holidays);
        _repository.InvestmentAccounts.Add(InvestmentAccount.Create(
            "Holiday savings", isActive: true, isLiability: false, InvestmentAccountSource.PotsAccountTotal, potsAccount: holidays));

        var act = () => _sut.DeleteAsync(holidays.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Holidays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(holidays);
            _tracer.ShouldHaveFailedSpan<EntityInUseException>("CashFlow.AccountAdminService.DeleteAccount");
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-08")]
    public async Task DeleteAsync_SavingsAccountNamedByAnInvestmentAccount_ThrowsEntityInUseAndKeepsIt()
    {
        var rainyDay = TestAccounts.Savings("Rainy day");
        _repository.Accounts.Add(rainyDay);
        _repository.InvestmentAccounts.Add(InvestmentAccount.Create(
            "Rainy day savings", isActive: true, isLiability: false, InvestmentAccountSource.SavingsAccountBalance, savingsAccount: rainyDay));

        var act = () => _sut.DeleteAsync(rainyDay.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<EntityInUseException>();
            _repository.Accounts.Should().Contain(rainyDay);
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-08")]
    public async Task DeleteAsync_AccountLinkedToAnAssetLine_ThrowsEntityInUseAndKeepsIt()
    {
        LinkToAnAssetLine(_chase);

        var act = () => _sut.DeleteAsync(_chase.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>()).WithMessage(
                "Chase has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(_chase);
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-08")]
    public async Task UpdateAsync_AccountLinkedToAnAssetLine_CantBecomeACard()
    {
        LinkToAnAssetLine(_chase);

        var act = () => _sut.UpdateAsync(
            _chase.Id, new AccountUpdateDTO { TemplateName = "CreditCard", Name = "Chase", Currency = "GBP", IsActive = true });

        (await act.Should().ThrowAsync<ArgumentException>())
            .WithMessage("Template and currency can't change once the account has transactions or is linked.");
        _chase.Template.Should().Be(AccountTemplate.Bank);
    }

    private void LinkToAnAssetLine(Account account) =>
        _repository.AddAssetLine(AssetLine.Create("Chip", AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: account));

    [Fact]
    public async Task DeleteAsync_PotsAccountNamedByAnIncomeSource_ThrowsEntityInUseAndKeepsIt()
    {
        var holidays = TestAccounts.Pots("Holidays", category: _holidays);
        _repository.Accounts.Add(holidays);
        _repository.IncomeSources.Add(IncomeSource.Create("Ariana", IncomeGroup.Salary, potsAccount: holidays));

        var act = () => _sut.DeleteAsync(holidays.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Holidays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(holidays);
        }
    }

    [Fact]
    public async Task DeleteAsync_PotsAccountNamedOnlyByAnIncome_ThrowsEntityInUseAndKeepsIt()
    {
        var reserva = _repository.EnsureReserva();
        var holidays = TestAccounts.Pots("Holidays", category: _holidays);
        _repository.Accounts.Add(holidays);
        var ariana = IncomeSource.Create("Ariana", IncomeGroup.Salary, potsAccount: reserva);
        _repository.IncomeSources.Add(ariana);
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 10, 1), ariana, null, 1000m, null, potsAccount: holidays));

        var act = () => _sut.DeleteAsync(holidays.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Holidays has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(holidays);
        }
    }

    [Fact]
    public async Task DeleteAsync_UnknownId_ThrowsKeyNotFoundAndRecordsAFailedSpan()
    {
        var act = () => _sut.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountAdminService.DeleteAccount");
    }

    [Fact]
    public async Task CreateAsync_WhenTheSaveFails_RecordsAFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextSave = true;

        var act = () => _sut.CreateAsync(NewBank());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountAdminService.CreateAccount");
    }

    [Fact]
    public async Task CreateAsync_CreditCard_AddsAGbpCardAccountWithoutBankFields()
    {
        var result = await _sut.CreateAsync(new AccountCreateDTO { TemplateName = "CreditCard", Name = "Nubank", Currency = "GBP" });

        var card = _repository.Accounts.Single(account => account.Id == result.Id);
        using (new AssertionScope())
        {
            card.Template.Should().Be(AccountTemplate.CreditCard);
            card.OpeningBalance.Should().BeNull();
            card.RoundUp.Should().BeNull();
            result.TemplateName.Should().Be("CreditCard");
        }
    }

    private static AccountUpdateDTO EditCard(Account card, int? closingDay, int? dueDays, string? name = null) => new()
    {
        TemplateName = "CreditCard",
        Name = name ?? card.Name,
        Currency = "GBP",
        IsActive = true,
        StatementClosingDay = closingDay,
        PaymentDueDays = dueDays
    };

    [Fact]
    public async Task CreateAsync_CreditCardWithAStatementSchedule_SavesAndReturnsIt()
    {
        var result = await _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "CreditCard", Name = "Paypal Credit", Currency = "GBP", StatementClosingDay = 5, PaymentDueDays = 25
        });

        var card = _repository.Accounts.Single(account => account.Id == result.Id);
        using (new AssertionScope())
        {
            card.StatementSchedule.Should().Be(StatementSchedule.Create(5, 25));
            result.StatementClosingDay.Should().Be(5);
            result.PaymentDueDays.Should().Be(25);
        }
    }

    [Fact]
    public async Task UpdateAsync_CardScheduleChangedThenCleared_SavesEachValue()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        _repository.Accounts.Add(card);

        var changed = await _sut.UpdateAsync(card.Id, EditCard(card, 20, null));
        var changedSchedule = card.StatementSchedule;
        var cleared = await _sut.UpdateAsync(card.Id, EditCard(card, null, null));

        using (new AssertionScope())
        {
            changedSchedule.Should().Be(StatementSchedule.Create(20, null));
            changed.StatementClosingDay.Should().Be(20);
            changed.PaymentDueDays.Should().BeNull();
            card.StatementSchedule.Should().BeNull();
            cleared.StatementClosingDay.Should().BeNull();
            _repository.SaveChangesCallCount.Should().Be(2);
        }
    }

    [Theory]
    [InlineData(0, null, "Enter a day from 1 to 28.")]
    [InlineData(29, null, "Enter a day from 1 to 28.")]
    [InlineData(5, 0, "Enter a number of days from 1 to 60.")]
    [InlineData(5, 61, "Enter a number of days from 1 to 60.")]
    [InlineData(null, 25, "Set the statement closing day before the due days.")]
    public async Task UpdateAsync_InvalidStatementSchedule_ThrowsAndSavesNothing(int? closingDay, int? dueDays, string message)
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(5, 25));
        _repository.Accounts.Add(card);

        var act = () => _sut.UpdateAsync(card.Id, EditCard(card, closingDay, dueDays, name: "Paypal"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(message);
            card.Name.Should().Be("Paypal Credit");
            card.StatementSchedule.Should().Be(StatementSchedule.Create(5, 25));
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task CreateAndUpdate_StatementScheduleOnABank_ThrowAndSaveNothing()
    {
        var create = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Monzo", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, PaymentDueDays = 25
        });
        var update = () => _sut.UpdateAsync(_chase.Id, new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase Saver", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, IsActive = true, StatementClosingDay = 5
        });

        using (new AssertionScope())
        {
            (await create.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards have a statement closing day.");
            (await update.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards have a statement closing day.");
            _repository.Accounts.Should().HaveCount(2);
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task TracksPendingCharges_ForABank_ThrowsAndSavesNothing()
    {
        var create = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Trading 212", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, TracksPendingCharges = true
        });
        var update = () => _sut.UpdateAsync(_chase.Id, new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase Saver", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, IsActive = true, TracksPendingCharges = true
        });

        using (new AssertionScope())
        {
            (await create.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards can track pending charges.");
            (await update.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards can track pending charges.");
            _repository.Accounts.Should().HaveCount(2);
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    private static AccountUpdateDTO EditTrackedCard(
        bool tracks, decimal? minimumPurchase, int? months, string name = "Paypal Credit", int? closingDay = null) => new()
    {
        TemplateName = "CreditCard",
        Name = name,
        Currency = "GBP",
        IsActive = true,
        TracksZeroPercentOffers = tracks,
        ZeroPercentOfferMinimumPurchase = minimumPurchase,
        ZeroPercentOfferMonths = months,
        StatementClosingDay = closingDay
    };

    private Account AddTrackedCard()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        _repository.Accounts.Add(card);
        return card;
    }

    private Account TrackedCardWithAnOffer()
    {
        var card = AddTrackedCard();
        var offer = Expense.Create(new DateOnly(2026, 10, 4), "Robert Dyas", 102.94m, _holidays, null, card);
        offer.SetOfferEndDate(new DateOnly(2027, 2, 4));
        _repository.Expenses.Add(offer);
        return card;
    }

    [Fact]
    public async Task CreateAsync_CreditCardTrackingZeroPercentOffers_SavesAndReturnsTheRule()
    {
        var result = await _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "CreditCard", Name = "Paypal Credit", Currency = "GBP",
            TracksZeroPercentOffers = true, ZeroPercentOfferMinimumPurchase = 99m, ZeroPercentOfferMonths = 4
        });

        var card = _repository.Accounts.Single(account => account.Id == result.Id);
        using (new AssertionScope())
        {
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
            result.TracksZeroPercentOffers.Should().BeTrue();
            result.ZeroPercentOfferMinimumPurchase.Should().Be(99m);
            result.ZeroPercentOfferMonths.Should().Be(4);
            result.HasZeroPercentOfferCharges.Should().BeFalse();
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackingOff_ClearsTheRuleAndIgnoresItsValues()
    {
        var card = AddTrackedCard();

        var result = await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: false, minimumPurchase: -5m, months: 0));

        using (new AssertionScope())
        {
            card.ZeroPercentOffers.Should().BeNull();
            result.TracksZeroPercentOffers.Should().BeFalse();
            result.ZeroPercentOfferMinimumPurchase.Should().BeNull();
            result.ZeroPercentOfferMonths.Should().BeNull();
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Theory]
    [InlineData(-0.01, 4, ZeroPercentOfferRule.MinimumPurchaseRangeMessage)]
    [InlineData(100000.01, 4, ZeroPercentOfferRule.MinimumPurchaseRangeMessage)]
    [InlineData(99.001, 4, ZeroPercentOfferRule.MinimumPurchaseRangeMessage)]
    [InlineData(null, 4, ZeroPercentOfferRule.MinimumPurchaseRangeMessage)]
    [InlineData(99.0, 0, ZeroPercentOfferRule.LengthMonthsRangeMessage)]
    [InlineData(99.0, 121, ZeroPercentOfferRule.LengthMonthsRangeMessage)]
    [InlineData(99.0, null, ZeroPercentOfferRule.LengthMonthsRangeMessage)]
    public async Task UpdateAsync_InvalidZeroPercentOfferRule_ThrowsAndSavesNothing(double? minimumPurchase, int? months, string message)
    {
        var card = AddTrackedCard();

        var act = () => _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: true, (decimal?)minimumPurchase, months, name: "Paypal"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(message);
            card.Name.Should().Be("Paypal Credit");
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackingOffWithZeroPercentCharges_ThrowsAndSavesNothing()
    {
        var card = TrackedCardWithAnOffer();

        var act = () => _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: false, minimumPurchase: null, months: null, name: "Paypal"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>())
                .WithMessage("This card has 0% offers or part payments. Remove them before turning tracking off.");
            card.Name.Should().Be("Paypal Credit");
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    private Account UntrackedCardWithAPotWithdrawal()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        _repository.Accounts.Add(card);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 4), "Flights", 120m, _holidays, null, card, operationId: Guid.NewGuid()));
        return card;
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-09")]
    public async Task TurnTrackingOn_WithUnpaidPotWithdrawals_IsAllowed()
    {
        var card = UntrackedCardWithAPotWithdrawal();

        var result = await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: true, minimumPurchase: 99m, months: 4));

        using (new AssertionScope())
        {
            result.TracksZeroPercentOffers.Should().BeTrue();
            card.TracksPartPayments.Should().BeTrue();
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-05")]
    [InlineData(5, true)]
    [InlineData(2, false)]
    public async Task UpdateAsync_ClosingDayOfATrackedCard_KeepsOnlyTheEntriesItsPaymentStillCovers(int closingDay, bool isKept)
    {
        var card = TestAccounts.TrackedPaypal();
        var paidOn = new DateOnly(2026, 10, 3);
        _repository.Accounts.Add(card);
        var withdrawal = TestPotWithdrawals.SeedOnCard(_repository, card, 30m, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 1));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 4), "Argos", 20m, _holidays, null, card));
        _repository.Transfers.Add(Transfer.CreateCardPayment(paidOn, _barclays, card, 30m, null, paidOn));
        var entry = TestPotWithdrawals.SeedRecorded(_repository, withdrawal, _barclays, paidOn);

        await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: true, minimumPurchase: 99m, months: 4, closingDay: closingDay));

        using (new AssertionScope())
        {
            TestPotWithdrawals.RecordedIn(_repository).Should().Equal(isKept ? [entry] : []);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackedCardWithZeroPercentCharges_ChangesTheRuleAndReportsTheCharges()
    {
        var card = TrackedCardWithAnOffer();

        var result = await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: true, minimumPurchase: 150m, months: 6));

        using (new AssertionScope())
        {
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(150m, 6));
            result.HasZeroPercentOfferCharges.Should().BeTrue();
        }
    }

    private static AccountUpdateDTO EditMinimumPayment(bool tracks, decimal? percentage, decimal? lowestAmount) => new()
    {
        TemplateName = "CreditCard",
        Name = "Paypal Credit",
        Currency = "GBP",
        IsActive = true,
        TracksZeroPercentOffers = tracks,
        ZeroPercentOfferMinimumPurchase = 99m,
        ZeroPercentOfferMonths = 4,
        MinimumPaymentPercentage = percentage,
        LowestMinimumPayment = lowestAmount
    };

    [Fact]
    public async Task CreateAsync_TrackedCardWithAMinimumPaymentRule_SavesAndReturnsIt()
    {
        var result = await _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "CreditCard", Name = "Paypal Credit", Currency = "GBP",
            TracksZeroPercentOffers = true, ZeroPercentOfferMinimumPurchase = 99m, ZeroPercentOfferMonths = 4,
            MinimumPaymentPercentage = 2m, LowestMinimumPayment = 5m
        });

        using (new AssertionScope())
        {
            _repository.Accounts.Single(account => account.Id == result.Id).MinimumPayment.Should().Be(MinimumPaymentRule.Create(2m, 5m));
            result.MinimumPaymentPercentage.Should().Be(2m);
            result.LowestMinimumPayment.Should().Be(5m);
            result.HasRecordedCardPayments.Should().BeFalse();
            result.ZeroPercentOffersOwed.Should().Be(0m);
        }
    }

    [Theory]
    [InlineData(null, 5.0)]
    [InlineData(2.5, 0.0)]
    public async Task UpdateAsync_TrackedCard_SavesTheMinimumPaymentRule(double? percentage, double lowestAmount)
    {
        var card = AddTrackedCard();

        var result = await _sut.UpdateAsync(card.Id, EditMinimumPayment(tracks: true, (decimal?)percentage, (decimal)lowestAmount));

        using (new AssertionScope())
        {
            card.MinimumPayment.Should().Be(MinimumPaymentRule.Create((decimal?)percentage, (decimal)lowestAmount));
            result.MinimumPaymentPercentage.Should().Be((decimal?)percentage);
            result.LowestMinimumPayment.Should().Be((decimal)lowestAmount);
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackedCardWithoutMinimumPaymentValues_ClearsTheRule()
    {
        var card = AddTrackedCard();
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        var result = await _sut.UpdateAsync(card.Id, EditMinimumPayment(tracks: true, percentage: null, lowestAmount: null));

        using (new AssertionScope())
        {
            card.MinimumPayment.Should().BeNull();
            result.LowestMinimumPayment.Should().BeNull();
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackingOff_IgnoresTheMinimumPaymentValuesAndClearsTheRule()
    {
        var card = AddTrackedCard();
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        var result = await _sut.UpdateAsync(card.Id, EditMinimumPayment(tracks: false, percentage: 0m, lowestAmount: -1m));

        using (new AssertionScope())
        {
            card.MinimumPayment.Should().BeNull();
            result.MinimumPaymentPercentage.Should().BeNull();
            result.LowestMinimumPayment.Should().BeNull();
            result.ZeroPercentOffersOwed.Should().BeNull();
        }
    }

    [Theory]
    [InlineData(2.0, null, MinimumPaymentRule.AmountRangeMessage)]
    [InlineData(null, 10000.01, MinimumPaymentRule.AmountRangeMessage)]
    [InlineData(0.0, 5.0, MinimumPaymentRule.PercentageRangeMessage)]
    [InlineData(100.01, 5.0, MinimumPaymentRule.PercentageRangeMessage)]
    public async Task UpdateAsync_InvalidMinimumPaymentRule_ThrowsAndSavesNothing(double? percentage, double? lowestAmount, string message)
    {
        var card = AddTrackedCard();

        var act = () => _sut.UpdateAsync(card.Id, EditMinimumPayment(tracks: true, (decimal?)percentage, (decimal?)lowestAmount));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(message);
            card.MinimumPayment.Should().BeNull();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackingOffWithARecordedCardPayment_ThrowsAndSavesNothing()
    {
        var card = AddTrackedCard();
        _repository.Transfers.Add(Transfer.CreateCardPayment(Today, _barclays, card, 20m, null, Today));

        var act = () => _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: false, minimumPurchase: null, months: null));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>())
                .WithMessage("This card has 0% offers or part payments. Remove them before turning tracking off.");
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_TrackedCardWithARecordedPaymentAndAnOffer_ReportsThemOnTheResult()
    {
        var card = TrackedCardWithAnOffer();
        _repository.Transfers.Add(Transfer.CreateCardPayment(Today, _barclays, card, 20m, null, Today));

        var result = await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: true, minimumPurchase: 99m, months: 4));

        using (new AssertionScope())
        {
            result.HasRecordedCardPayments.Should().BeTrue();
            result.ZeroPercentOffersOwed.Should().Be(82.94m);
        }
    }

    [Fact]
    public async Task CreateAndUpdate_ZeroPercentOffersOnABank_ThrowAndSaveNothing()
    {
        var create = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Monzo", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false,
            TracksZeroPercentOffers = true, ZeroPercentOfferMinimumPurchase = 99m, ZeroPercentOfferMonths = 4
        });
        var update = () => _sut.UpdateAsync(_chase.Id, new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase Saver", Currency = "GBP", OpeningBalance = 0m,
            BalanceStartDate = Today, RoundUpEnabled = false, IsActive = true,
            TracksZeroPercentOffers = true, ZeroPercentOfferMinimumPurchase = 99m, ZeroPercentOfferMonths = 4
        });

        using (new AssertionScope())
        {
            (await create.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards can track 0% offers.");
            (await update.Should().ThrowAsync<ArgumentException>()).WithMessage("Only credit cards can track 0% offers.");
            _repository.Accounts.Should().HaveCount(2);
            _chase.Name.Should().Be("Chase");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_Pots_AddsAnEmptyGbpPotsAccountWithoutBankFields()
    {
        var result = await _sut.CreateAsync(NewPots(_holidays.Id));

        var pots = _repository.Accounts.Single(account => account.Id == result.Id);
        using (new AssertionScope())
        {
            pots.Template.Should().Be(AccountTemplate.Pots);
            pots.Has(Capability.HasPots).Should().BeTrue();
            pots.OpeningBalance.Should().BeNull();
            pots.RoundUp.Should().BeNull();
            pots.Category.Should().BeSameAs(_holidays);
            result.TemplateName.Should().Be("Pots");
            result.CategoryId.Should().Be(_holidays.Id);
            result.Capabilities.Should().Equal("HasPots", "ReceivesIncomeSplit", "CanWithdraw");
            result.HasRecords.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSyncTrigger.TriggeredCreditCardIds.Should().BeEmpty();
        }
    }

    private static SavingsTermsDTO MonthlySavingsTerms() => new()
    {
        InterestFrequency = "Monthly",
        PaymentDay = 5,
        IsTaxFree = true,
        Rates = [new InterestRateDTO { AnnualPercent = 4.5m, EffectiveFrom = new DateOnly(2026, 9, 1) }]
    };

    [Fact]
    public async Task CreateAsync_SavingsWithTerms_SavesThemOnTheAccount()
    {
        var result = await _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Savings",
            Name = "Chase Save",
            Currency = "GBP",
            OpeningBalance = 500m,
            BalanceStartDate = new DateOnly(2026, 9, 1),
            Savings = MonthlySavingsTerms()
        });

        using (new AssertionScope())
        {
            var saved = _repository.Accounts.Single(account => account.Id == result.Id).Savings!;
            saved.Frequency.Should().Be(InterestFrequency.Monthly);
            saved.PaymentDay.Should().Be(5);
            saved.IsTaxFree.Should().BeTrue();
            saved.Rates.Should().Equal(InterestRate.Create(4.5m, new DateOnly(2026, 9, 1)));
            result.Savings.Should().BeEquivalentTo(MonthlySavingsTerms());
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_UnusedBankToSavings_ChangesTheTemplateAndSetsTheTerms()
    {
        var created = await _sut.CreateAsync(NewBank(name: "Monzo"));

        var result = await _sut.UpdateAsync(created.Id, new AccountUpdateDTO
        {
            TemplateName = "Savings",
            Name = "Monzo",
            Currency = "GBP",
            OpeningBalance = 0m,
            BalanceStartDate = new DateOnly(2026, 9, 1),
            IsActive = true,
            Savings = MonthlySavingsTerms()
        });

        using (new AssertionScope())
        {
            result.TemplateName.Should().Be("Savings");
            result.RoundUpEnabled.Should().BeNull();
            result.Savings!.PaymentDay.Should().Be(5);
        }
    }

    [Fact]
    public async Task CreateAsync_SavingsWithoutItsTerms_ThrowsAndWritesNothing()
    {
        var act = () => _sut.CreateAsync(new AccountCreateDTO { TemplateName = "Savings", Name = "Chase Save", Currency = "GBP" });

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage(Account.MissingSavingsTermsMessage);
            _repository.Accounts.Should().HaveCount(2);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_PotsWithoutACategory_ThrowsAndWritesNothing()
    {
        var act = () => _sut.CreateAsync(NewPots(categoryId: null));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Choose the category for this account's bank expenses.");
            _repository.Accounts.Should().HaveCount(2);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_PotsWithASubLevelOfAnInactiveCategory_Throws()
    {
        var emergency = Category.Create("Emergency", parent: _retired);
        _repository.Categories.Add(emergency);

        var act = () => _sut.CreateAsync(NewPots(emergency.Id));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Category '{emergency.Id}' is not recognized.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_PotsWithAnInactiveCategory_Throws()
    {
        var act = () => _sut.CreateAsync(NewPots(_retired.Id));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Category '{_retired.Id}' is not recognized.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_PotsWithAnInvestmentCategory_Throws()
    {
        var act = () => _sut.CreateAsync(NewPots(_investimento.Id));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Category '{_investimento.Id}' is not recognized.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_PotsWithAnUnknownCategory_Throws()
    {
        var unknownId = Guid.NewGuid();

        var act = () => _sut.CreateAsync(NewPots(unknownId));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Category '{unknownId}' is not recognized.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task CreateAsync_BankWithACategory_Throws()
    {
        var request = NewBank();

        var act = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = request.TemplateName,
            Name = request.Name,
            Currency = request.Currency,
            OpeningBalance = request.OpeningBalance,
            BalanceStartDate = request.BalanceStartDate,
            RoundUpEnabled = request.RoundUpEnabled,
            CategoryId = _holidays.Id
        });

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Monzo has no category setting.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.CreateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_PotsKeepingItsNowInactiveCategory_SavesIt()
    {
        var pots = TestAccounts.Pots("Holiday pots", category: _retired);
        _repository.Accounts.Add(pots);

        var result = await _sut.UpdateAsync(pots.Id, EditPots(pots, _retired.Id));

        using (new AssertionScope())
        {
            pots.Category.Should().BeSameAs(_retired);
            result.CategoryId.Should().Be(_retired.Id);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_PotsChangingItsCategory_SetsTheNewOne()
    {
        var pots = TestAccounts.Pots("Holiday pots", category: _retired);
        _repository.Accounts.Add(pots);

        await _sut.UpdateAsync(pots.Id, EditPots(pots, _holidays.Id));

        using (new AssertionScope())
        {
            pots.Category.Should().BeSameAs(_holidays);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_PotsSwitchingToAnotherInactiveCategory_ThrowsAndKeepsItsOwn()
    {
        var pots = TestAccounts.Pots("Holiday pots", category: _holidays);
        _repository.Accounts.Add(pots);

        var act = () => _sut.UpdateAsync(pots.Id, EditPots(pots, _retired.Id));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Category '{_retired.Id}' is not recognized.");
            pots.Category.Should().BeSameAs(_holidays);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_BankWithoutRecordsBecomingPots_RequiresACategory()
    {
        var spare = TestAccounts.Bank("Spare");
        _repository.Accounts.Add(spare);

        var withoutCategory = () => _sut.UpdateAsync(spare.Id, EditPots(spare, categoryId: null));
        await withoutCategory.Should().ThrowAsync<ArgumentException>().WithMessage("Choose the category for this account's bank expenses.");

        await _sut.UpdateAsync(spare.Id, EditPots(spare, _holidays.Id));

        using (new AssertionScope())
        {
            spare.Template.Should().Be(AccountTemplate.Pots);
            spare.Category.Should().BeSameAs(_holidays);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_PotsClearingItsCategory_ThrowsAndKeepsIt()
    {
        var pots = TestAccounts.Pots("Holiday pots", category: _holidays);
        _repository.Accounts.Add(pots);

        var act = () => _sut.UpdateAsync(pots.Id, EditPots(pots, categoryId: null));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Choose the category for this account's bank expenses.");
            pots.Category.Should().BeSameAs(_holidays);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-05")]
    public async Task CardChanges_TriggerCalendarSync()
    {
        var created = await _sut.CreateAsync(new AccountCreateDTO { TemplateName = "CreditCard", Name = "Nubank", Currency = "GBP" });
        await _sut.UpdateAsync(created.Id, new AccountUpdateDTO { TemplateName = "CreditCard", Name = "Nubank Gold", Currency = "GBP", IsActive = false });
        await _sut.DeleteAsync(created.Id);

        _calendarSyncTrigger.TriggeredCreditCardIds.Should().Equal(created.Id, created.Id, created.Id);
    }

    [Fact]
    public async Task BankChanges_DoNotTriggerCalendarSync()
    {
        var created = await _sut.CreateAsync(NewBank());
        await _sut.UpdateAsync(_chase.Id, Edit(_chase, name: "Chase UK"));
        await _sut.DeleteAsync(created.Id);

        _calendarSyncTrigger.TriggeredCreditCardIds.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAsync_UnusedCardChangedToBank_TriggersCalendarSyncSoItsEventIsRemoved()
    {
        var card = TestAccounts.CreditCard("Nubank");
        _repository.Accounts.Add(card);

        await _sut.UpdateAsync(card.Id, Edit(card));

        using (new AssertionScope())
        {
            card.Template.Should().Be(AccountTemplate.Bank);
            _calendarSyncTrigger.TriggeredCreditCardIds.Should().Equal(card.Id);
        }
    }

    public static TheoryData<string> CardUses => new() { "charge", "statement", "investment account" };

    [Theory]
    [MemberData(nameof(CardUses))]
    public async Task DeleteAsync_CardInUse_ThrowsTheDeactivateMessageAndKeepsIt(string use)
    {
        var card = TestAccounts.CreditCard("BA Amex");
        _repository.Accounts.Add(card);
        switch (use)
        {
            case "charge":
                _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 3), "Taxi", 30m, Category.Create("Mercado"), null, card));
                break;
            case "statement":
                _repository.CardStatements.Add(CardStatement.Create(card, 2026, 9));
                break;
            default:
                _repository.InvestmentAccounts.Add(InvestmentAccount.Create("Amex balance", true, true, InvestmentAccountSource.CreditCard, card));
                break;
        }

        var act = async () => await _sut.DeleteAsync(card.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<EntityInUseException>()
                .WithMessage("BA Amex has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(card);
            _calendarSyncTrigger.TriggeredCreditCardIds.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<EntityInUseException>("CashFlow.AccountAdminService.DeleteAccount");
        }
    }

    public static TheoryData<string> BankUses => new() { "income", "expense", "transfer out", "transfer in" };

    [Theory]
    [MemberData(nameof(BankUses))]
    public async Task DeleteAsync_BankUsedByARecord_ThrowsEntityInUseAndKeepsIt(string use)
    {
        var other = TestAccounts.Bank("Monzo");
        _repository.Accounts.Add(other);
        switch (use)
        {
            case "income":
                _repository.Incomes.Add(Income.Create(new DateOnly(2026, 9, 1), IncomeSource.Create("Salary", IncomeGroup.Salary), null, 100m, _chase));
                break;
            case "expense":
                _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 3), "Taxi", 30m, Category.Create("Mercado"), _chase, null));
                break;
            case "transfer out":
                _repository.Transfers.Add(Transfer.Create(new DateOnly(2026, 9, 4), _chase, other, 10m, null, null, TestClock.Today));
                break;
            case "transfer in":
                _repository.Transfers.Add(Transfer.Create(new DateOnly(2026, 9, 4), other, _chase, 10m, null, null, TestClock.Today));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(use), use, null);
        }

        var act = async () => await _sut.DeleteAsync(_chase.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<EntityInUseException>();
            _repository.Accounts.Should().Contain(_chase);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteAsync_PotsAccountThatOwnsPots_ThrowsTheDeactivateMessageAndKeepsIt()
    {
        var reserva = _repository.EnsureReserva();
        reserva.AddPot(Pot.Create("Investimento", 100m));

        var act = () => _sut.DeleteAsync(reserva.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Reserva has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(reserva);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_TemplateChangeOfAPotsAccountThatOwnsPots_ThrowsAndKeepsItsPots()
    {
        var reserva = _repository.EnsureReserva();
        reserva.AddPot(Pot.Create("Investimento", 100m));

        var act = () => _sut.UpdateAsync(reserva.Id, Edit(reserva));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>())
                .WithMessage("Template and currency can't change once the account has transactions or is linked.");
            reserva.Template.Should().Be(AccountTemplate.Pots);
            reserva.Pots.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task DeleteAsync_PotsAccountWithoutPots_RemovesAndSaves()
    {
        var holidays = TestAccounts.Pots("Holidays");
        _repository.Accounts.Add(holidays);

        await _sut.DeleteAsync(holidays.Id);

        using (new AssertionScope())
        {
            _repository.Accounts.Should().NotContain(holidays);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    private static AccountCreateDTO NewSettlement(string currency, string? currencies, string? otherParticipant = "Mãe") => new()
    {
        TemplateName = "Settlement",
        Name = "Mãe",
        Currency = currency,
        Currencies = currencies?.Split(',', StringSplitOptions.RemoveEmptyEntries),
        OtherParticipant = otherParticipant
    };

    private static AccountUpdateDTO EditSettlement(Account account, string currency, IReadOnlyList<string> currencies, string? otherParticipant) => new()
    {
        TemplateName = "Settlement",
        Name = account.Name,
        Currency = currency,
        Currencies = currencies,
        OtherParticipant = otherParticipant,
        IsActive = true
    };

    [Fact]
    public async Task CreateAsync_SettlementInTwoCurrencies_StoresBothWithTheFirstAsMainAndTheTrimmedOtherParticipant()
    {
        var result = await _sut.CreateAsync(NewSettlement("GBP", "GBP,BRL", otherParticipant: "  Mãe  "));

        using (new AssertionScope())
        {
            var created = _repository.Accounts.Should().ContainSingle(account => account.Name == "Mãe").Which;
            created.Template.Should().Be(AccountTemplate.Settlement);
            created.Currency.Should().Be(Currency.BRL);
            created.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            created.OtherParticipant.Should().Be("Mãe");
            result.Currency.Should().Be("BRL");
            result.Currencies.Should().Equal("BRL", "GBP");
            result.OtherParticipant.Should().Be("Mãe");
            result.Capabilities.Should().Equal("HasParticipants", "MultiCurrency", "CanSettle");
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task CreateAsync_GbpOnlySettlement_HasOneCurrency()
    {
        var result = await _sut.CreateAsync(NewSettlement("GBP", "GBP", otherParticipant: "Samuel"));

        using (new AssertionScope())
        {
            result.Currency.Should().Be("GBP");
            result.Currencies.Should().Equal("GBP");
            result.OtherParticipant.Should().Be("Samuel");
        }
    }

    [Theory]
    [InlineData("BRL", null, "Mãe", "Choose at least one currency.")]
    [InlineData("BRL", "", "Mãe", "Choose at least one currency.")]
    [InlineData("USD", "USD", "Mãe", "Settlement accounts must be BRL or GBP.")]
    [InlineData("BRL", "BRL,USD", "Mãe", "Settlement accounts must be BRL or GBP.")]
    [InlineData("BRL", "BRL,XYZ", "Mãe", "Unknown currency 'XYZ'.")]
    [InlineData("GBP", "BRL", "Mãe", "Currency must be one of the account's currencies.")]
    [InlineData("BRL", "BRL", null, "Enter the other participant's name.")]
    [InlineData("BRL", "BRL", "   ", "Enter the other participant's name.")]
    [InlineData("BRL", "BRL", "you", "The other participant can't be called You.")]
    public async Task CreateAsync_SettlementWithAnInvalidField_ThrowsAndWritesNothing(
        string currency, string? currencies, string? otherParticipant, string message)
    {
        var act = () => _sut.CreateAsync(NewSettlement(currency, currencies, otherParticipant));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(message);
            _repository.Accounts.Should().HaveCount(2);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task CreateAsync_BankEchoingItsOwnCurrency_Succeeds()
    {
        var request = NewBank();

        var result = await _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = request.TemplateName, Name = request.Name, Currency = "GBP", Currencies = ["GBP"],
            OpeningBalance = request.OpeningBalance, BalanceStartDate = request.BalanceStartDate, RoundUpEnabled = request.RoundUpEnabled
        });

        using (new AssertionScope())
        {
            result.Currencies.Should().Equal("GBP");
            result.OtherParticipant.Should().BeNull();
        }
    }

    [Fact]
    public async Task CreateAsync_BankWithSeveralCurrenciesOrAnOtherParticipant_ThrowsAndWritesNothing()
    {
        var request = NewBank();
        var withCurrencies = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Monzo", Currency = "GBP", Currencies = ["GBP", "BRL"],
            OpeningBalance = request.OpeningBalance, BalanceStartDate = request.BalanceStartDate, RoundUpEnabled = request.RoundUpEnabled
        });
        var withParticipant = () => _sut.CreateAsync(new AccountCreateDTO
        {
            TemplateName = "Bank", Name = "Monzo", Currency = "GBP", OtherParticipant = "Mãe",
            OpeningBalance = request.OpeningBalance, BalanceStartDate = request.BalanceStartDate, RoundUpEnabled = request.RoundUpEnabled
        });

        using (new AssertionScope())
        {
            (await withCurrencies.Should().ThrowAsync<ArgumentException>()).WithMessage("Monzo has one currency.");
            (await withParticipant.Should().ThrowAsync<ArgumentException>()).WithMessage("Monzo has no participants.");
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_TwoCurrencySettlement_KeepsBothCurrenciesWhileRenamingAndChangingTheOtherParticipant()
    {
        var mae = TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe");
        _repository.Accounts.Add(mae);

        var result = await _sut.UpdateAsync(mae.Id, EditSettlement(mae, "BRL", ["BRL", "GBP"], "Mother"));

        using (new AssertionScope())
        {
            mae.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            mae.Currency.Should().Be(Currency.BRL);
            mae.OtherParticipant.Should().Be("Mother");
            result.Currencies.Should().Equal("BRL", "GBP");
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateAsync_SettlementChangingItsCurrenciesWithoutRecords_StoresTheNewSet()
    {
        var samuel = TestAccounts.Settlement("Samuel", [Currency.GBP], "Samuel");
        _repository.Accounts.Add(samuel);

        await _sut.UpdateAsync(samuel.Id, EditSettlement(samuel, "GBP", ["GBP", "BRL"], "Samuel"));

        using (new AssertionScope())
        {
            samuel.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            samuel.Currency.Should().Be(Currency.BRL);
            samuel.OtherParticipant.Should().Be("Samuel");
        }
    }

    [Fact]
    public async Task UpdateAsync_SettlementWithoutCurrencies_ThrowsAndKeepsThem()
    {
        var mae = TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe");
        _repository.Accounts.Add(mae);

        var act = () => _sut.UpdateAsync(mae.Id, EditSettlement(mae, "BRL", [], "Mãe"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Choose at least one currency.");
            mae.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_BankBecomingSettlement_RequiresAnOtherParticipant()
    {
        var act = () => _sut.UpdateAsync(_chase.Id, EditSettlement(_chase, "GBP", ["GBP"], otherParticipant: null));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Enter the other participant's name.");
            _chase.Template.Should().Be(AccountTemplate.Bank);
            _chase.OpeningBalance.Should().NotBeNull();
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_SettlementBecomingBank_ClearsItsCurrenciesAndOtherParticipant()
    {
        var samuel = TestAccounts.Settlement("Samuel", [Currency.GBP], "Samuel");
        _repository.Accounts.Add(samuel);

        await _sut.UpdateAsync(samuel.Id, Edit(samuel));

        using (new AssertionScope())
        {
            samuel.Template.Should().Be(AccountTemplate.Bank);
            samuel.Currencies.Should().Equal(Currency.GBP);
            samuel.OtherParticipant.Should().BeNull();
        }
    }

    [Fact]
    public async Task UpdateAsync_BankWithAnOtherParticipant_ThrowsAndWritesNothing()
    {
        var act = () => _sut.UpdateAsync(_chase.Id, new AccountUpdateDTO
        {
            TemplateName = "Bank", Name = "Chase", Currency = "GBP", OtherParticipant = "Mãe",
            OpeningBalance = 0m, BalanceStartDate = new DateOnly(2026, 1, 1), RoundUpEnabled = false, IsActive = true
        });

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Chase has no participants.");
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_SettlementWithAnEntryChangingItsCurrencies_ThrowsAndKeepsThem()
    {
        var mae = MaeWithAnEntry();

        var act = () => _sut.UpdateAsync(mae.Id, EditSettlement(mae, "GBP", ["GBP"], "Mãe"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("Template and currency can't change once the account has transactions or is linked.");
            mae.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateAsync_SettlementWithAnEntry_KeepsTheOtherParticipantEditableAndReportsRecords()
    {
        var mae = MaeWithAnEntry();

        var result = await _sut.UpdateAsync(mae.Id, EditSettlement(mae, "BRL", ["BRL", "GBP"], "Mother"));

        using (new AssertionScope())
        {
            mae.OtherParticipant.Should().Be("Mother");
            result.HasRecords.Should().BeTrue();
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task DeleteAsync_SettlementWithAnEntry_ThrowsTheDeactivateMessageAndKeepsIt()
    {
        var mae = MaeWithAnEntry();

        var act = () => _sut.DeleteAsync(mae.Id);

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<EntityInUseException>())
                .WithMessage("Mãe has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
            _repository.Accounts.Should().Contain(mae);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    private Account MaeWithAnEntry()
    {
        var mae = TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe");
        _repository.Accounts.Add(mae);
        _repository.SettlementTransactions.Add(
            SettlementTransaction.Create(mae, new DateOnly(2026, 7, 1), "Entry", null, SettlementPayer.You, Currency.BRL, 100m, 15m, TestClock.Today));
        return mae;
    }

    private Account CardWithAPendingCharge()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetTracksPendingCharges(true);
        _repository.Accounts.Add(card);
        var charge = Expense.Create(new DateOnly(2026, 10, 4), "Train tickets", 50m, _holidays, null, card);
        charge.SetPending(true);
        _repository.Expenses.Add(charge);
        return card;
    }

    private static AccountUpdateDTO EditPendingCard(bool tracks) => new()
    {
        TemplateName = "CreditCard", Name = "Paypal", Currency = "GBP", IsActive = true, TracksPendingCharges = tracks
    };

    [Fact]
    public async Task UpdateAsync_PendingChargesOffWithAPendingCharge_ThrowsAndSavesNothing()
    {
        var card = CardWithAPendingCharge();

        var act = () => _sut.UpdateAsync(card.Id, EditPendingCard(tracks: false));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>())
                .WithMessage("Confirm this card's pending charges before turning pending charges off.");
            card.Name.Should().Be("Paypal Credit");
            card.TracksPendingCharges.Should().BeTrue();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    public async Task UpdateAsync_PendingChargesKeptOnWithAPendingCharge_SavesAndReportsThem()
    {
        var card = CardWithAPendingCharge();

        var result = await _sut.UpdateAsync(card.Id, EditPendingCard(tracks: true));

        using (new AssertionScope())
        {
            card.Name.Should().Be("Paypal");
            result.HasPendingCharges.Should().BeTrue();
        }
    }

    private Expense AddRefundTo(Account card)
    {
        var refund = Expense.Create(new DateOnly(2026, 10, 10), "Refund", -20m, _holidays, null, card);
        _repository.Expenses.Add(refund);
        return refund;
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-13")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TurnTrackingOff_WithADecidedRefund_IsRefused(bool applied)
    {
        var card = TrackedCardWithAnOffer();
        AddRefundTo(card).DecideRefund(applied ? [RefundTarget.ForCardCredit(20m)] : []);

        var act = () => _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: false, minimumPurchase: null, months: null, name: "Paypal"));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithMessage(
                "This card has refunds you've applied or left not applied. Remove those choices before turning tracking off.");
            card.Name.Should().Be("Paypal Credit");
            card.TracksPartPayments.Should().BeTrue();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountAdminService.UpdateAccount");
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-13")]
    public async Task TurnTrackingOff_OnceTheRefundChoiceIsRemoved_IsAccepted()
    {
        var card = AddTrackedCard();
        var refund = AddRefundTo(card);
        refund.DecideRefund([]);
        refund.ClearRefundChoice();

        await _sut.UpdateAsync(card.Id, EditTrackedCard(tracks: false, minimumPurchase: null, months: null));

        card.TracksPartPayments.Should().BeFalse();
    }
}
