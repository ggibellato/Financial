using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class CashFlowDataTests
{
    private static readonly Account Chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private static readonly Account Barclays = TestAccounts.Bank("Barclays", roundUpEnabled: false);
    private static readonly Account Trading212 = TestAccounts.Bank("Trading212", roundUpEnabled: true);
    private static readonly IncomeSource Lottery = IncomeSource.Create("Lottery", IncomeGroup.NonReportable);
    private static readonly InvestmentAccount ChaseSaveAccount =
        InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false);
    private static readonly Category Casa = Category.Create("Casa");
    private static readonly Pot TestPot = Pot.Create("Investimento", 33.33m);

    private readonly CashFlowData _sut;

    public CashFlowDataTests() {
        _sut = CashFlowData.Create();
    }

    public sealed record CollectionWiring(
        string Name,
        Func<object> CreateItem,
        Action<CashFlowData, object> Add,
        Action<CashFlowData, Guid>? Remove,
        Func<CashFlowData, IReadOnlyCollection<object>> Items,
        Func<object, Guid> IdOf)
    {
        public override string ToString() => Name;
    }

    private static CollectionWiring Wiring<T>(
        string name,
        Func<T> create,
        Action<CashFlowData, T> add,
        Action<CashFlowData, Guid>? remove,
        Func<CashFlowData, IReadOnlyCollection<T>> items,
        Func<T, Guid> idOf) where T : class =>
        new(name, create, (data, item) => add(data, (T)item), remove, data => items(data).Cast<object>().ToArray(), item => idOf((T)item));

    private static readonly CollectionWiring[] AllWirings =
    [
        Wiring("Banks", () => TestAccounts.Bank("Barclays", roundUpEnabled: false), (d, i) => d.AddAccount(i), (d, id) => d.RemoveAccount(id), d => d.Accounts, i => i.Id),
        Wiring("IncomeSources", () => IncomeSource.Create("Gleison", IncomeGroup.Salary), (d, i) => d.AddIncomeSource(i), (d, id) => d.RemoveIncomeSource(id), d => d.IncomeSources, i => i.Id),
        Wiring("Categories", () => Category.Create("Mercado"), (d, i) => d.AddCategory(i), (d, id) => d.RemoveCategory(id), d => d.Categories, i => i.Id),
        Wiring("Expenses", () => Expense.Create(new DateOnly(2026, 7, 1), "Test expense", 10m, Casa, Chase, null), (d, i) => d.AddExpense(i), (d, id) => d.RemoveExpense(id), d => d.Expenses, i => i.Id),
        Wiring("PotTransactions", () => PotTransaction.Create(TestPot, 10m, new DateOnly(2026, 7, 1), "Test movement"), (d, i) => d.AddPotTransaction(i), (d, id) => d.RemovePotTransaction(id), d => d.PotTransactions, i => i.Id),
        Wiring("CardStatements", () => CardStatement.Create(TestAccounts.CreditCard("BarclaysPlatinumVisa8003"), 2026, 7), (d, i) => d.AddCardStatement(i), null, d => d.CardStatements, i => i.Id),
        Wiring("RecurringBills", () => RecurringBill.Create(10, "Test bill", 100m, Area.Brasil, string.Empty, null, null), (d, i) => d.AddRecurringBill(i), (d, id) => d.RemoveRecurringBill(id), d => d.RecurringBills, i => i.Id),
        Wiring("SettlementTransactions", () => SettlementTransaction.Create(TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe"), new DateOnly(2026, 7, 1), "Test entry", string.Empty, SettlementPayer.You, Currency.BRL, 100m, 15m, TestClock.Today), (d, i) => d.AddSettlementTransaction(i), (d, id) => d.RemoveSettlementTransaction(id), d => d.SettlementTransactions, i => i.Id),
        Wiring("InvestmentSnapshots", () => InvestmentSnapshot.Create(ChaseSaveAccount, 2026, 7, 100m), (d, i) => d.AddInvestmentSnapshot(i), null, d => d.InvestmentSnapshots, i => i.Id),
        Wiring("InvestmentAccounts", () => InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false), (d, i) => d.AddInvestmentAccount(i), (d, id) => d.RemoveInvestmentAccount(id), d => d.InvestmentAccounts, i => i.Id),
        Wiring("Incomes", CreateIncome, (d, i) => d.AddIncome(i), (d, id) => d.RemoveIncome(id), d => d.Incomes, i => i.Id),
        Wiring("Transfers", CreateTransfer, (d, i) => d.AddTransfer(i), (d, id) => d.RemoveTransfer(id), d => d.Transfers, i => i.Id),
        Wiring("BalanceAdjustments", CreateBalanceAdjustment, (d, i) => d.AddBalanceAdjustment(i), (d, id) => d.RemoveBalanceAdjustment(id), d => d.BalanceAdjustments, i => i.Id),
        Wiring("AssetLines", () => UnitedKingdomLine("Chip"), (d, i) => d.AddAssetLine(i), (d, id) => d.RemoveAssetLine(id), d => d.AssetLines, i => i.Id),
        Wiring("AssetRecords", () => AssetRecord.Create(new DateOnly(2026, 7, 1), [AssetValue.Create(UnitedKingdomLine("Chip"), 1m)]), (d, i) => d.AddAssetRecord(i), (d, id) => d.RemoveAssetRecord(id), d => d.AssetRecords, i => i.Id),
        Wiring("TitheCarryForwards", () => TitheCarryForward.Create(2026, 8, false), (d, i) => d.AddTitheCarryForward(i), null, d => d.TitheCarryForwards, _ => Guid.Empty),
    ];

    public static TheoryData<CollectionWiring> AddableCollections() => new(AllWirings);

    public static TheoryData<CollectionWiring> RemovableCollections() => new(AllWirings.Where(w => w.Remove is not null));

    [Fact]
    public void Create_StartsWithAllCollectionsEmpty()
    {
        AllWirings.Should().OnlyContain(w => w.Items(_sut).Count == 0);
        _sut.TitheCarryForwardEffectiveFrom.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(AddableCollections))]
    public void Add_AddsOnlyToTheMatchingCollection(CollectionWiring wiring)
    {
        var item = wiring.CreateItem();

        wiring.Add(_sut, item);

        wiring.Items(_sut).Should().ContainSingle().Which.Should().BeSameAs(item);
        AllWirings.Where(other => other != wiring).Should().OnlyContain(other => other.Items(_sut).Count == 0);
    }

    [Theory]
    [MemberData(nameof(RemovableCollections))]
    public void Remove_RemovesOnlyTheMatchingItem(CollectionWiring wiring)
    {
        var toRemove = wiring.CreateItem();
        var toKeep = wiring.CreateItem();
        wiring.Add(_sut, toRemove);
        wiring.Add(_sut, toKeep);

        wiring.Remove!(_sut, wiring.IdOf(toRemove));

        wiring.Items(_sut).Should().ContainSingle().Which.Should().BeSameAs(toKeep);
    }

    [Theory]
    [MemberData(nameof(RemovableCollections))]
    public void Remove_WithUnknownId_LeavesTheCollectionUnchanged(CollectionWiring wiring)
    {
        var item = wiring.CreateItem();
        wiring.Add(_sut, item);

        wiring.Remove!(_sut, Guid.NewGuid());

        wiring.Items(_sut).Should().ContainSingle().Which.Should().BeSameAs(item);
    }

    [Fact]
    public void UpdateTransfer_ReplacesTheMatchingEntry()
    {
        var transfer = CreateTransfer();
        _sut.AddTransfer(transfer);
        transfer.UpdateDetails(new DateOnly(2026, 8, 1), Chase, Trading212, 250m, destinationAmount: null, "Updated", today: TestClock.Today);

        _sut.UpdateTransfer(transfer);

        _sut.Transfers.Should().ContainSingle().Which.Amount.Should().Be(250m);
    }

    [Fact]
    public void UpdateTransfer_WithUnknownId_LeavesCollectionUnchanged()
    {
        _sut.AddTransfer(CreateTransfer());
        var unknown = CreateTransfer();

        _sut.UpdateTransfer(unknown);

        _sut.Transfers.Should().ContainSingle().Which.Id.Should().NotBe(unknown.Id);
    }

    [Fact]
    public void UpdateBalanceAdjustment_ReplacesTheMatchingEntry()
    {
        var adjustment = CreateBalanceAdjustment();
        _sut.AddBalanceAdjustment(adjustment);
        adjustment.UpdateDetails(new DateOnly(2026, 8, 1), 250m, 10m, "Updated");

        _sut.UpdateBalanceAdjustment(adjustment);

        _sut.BalanceAdjustments.Should().ContainSingle().Which.TargetBalance.Should().Be(250m);
    }

    [Fact]
    public void UpdateBalanceAdjustment_WithUnknownId_LeavesCollectionUnchanged()
    {
        _sut.AddBalanceAdjustment(CreateBalanceAdjustment());
        var unknown = CreateBalanceAdjustment();

        _sut.UpdateBalanceAdjustment(unknown);

        _sut.BalanceAdjustments.Should().ContainSingle().Which.Id.Should().NotBe(unknown.Id);
    }

    [Theory]
    [InlineData(MoveDirection.Up, new[] { "XP", "XE", "Life cover", "Chip", "Barclays" })]
    [InlineData(MoveDirection.Down, new[] { "XP", "Chip", "Life cover", "Barclays", "XE" })]
    public void MoveAssetLine_SwapsWithTheNeighbourInItsSectionAndLeavesTheOthersInPlace(MoveDirection direction, string[] expected)
    {
        AddMixedAssetLines();

        var moved = _sut.MoveAssetLine(AssetLineIdOf("XE"), direction);

        moved.Should().BeTrue();
        _sut.AssetLines.Select(line => line.Name).Should().Equal(expected);
    }

    [Theory]
    [InlineData("Chip", MoveDirection.Up)]
    [InlineData("Barclays", MoveDirection.Down)]
    public void MoveAssetLine_AtTheEdgeOfItsSection_ChangesNothing(string name, MoveDirection direction)
    {
        AddMixedAssetLines();

        var moved = _sut.MoveAssetLine(AssetLineIdOf(name), direction);

        moved.Should().BeFalse();
        _sut.AssetLines.Select(line => line.Name).Should().Equal("XP", "Chip", "Life cover", "XE", "Barclays");
    }

    [Fact]
    public void UpdateAssetLine_WithinItsSection_KeepsItsPlace()
    {
        AddMixedAssetLines();

        _sut.UpdateAssetLine(AssetLineIdOf("Chip"), "Chip ISA", AssetSection.UnitedKingdom, Currency.GBP, "Two accounts", isActive: false);

        _sut.AssetLines.Select(line => line.Name).Should().Equal("XP", "Chip ISA", "Life cover", "XE", "Barclays");
    }

    [Fact]
    public void UpdateAssetLine_ToAnotherSection_PutsItLast()
    {
        AddMixedAssetLines();
        var id = AssetLineIdOf("Chip");

        _sut.UpdateAssetLine(id, "Chip", AssetSection.LifeInsurance, Currency.GBP, null, isActive: true);

        _sut.AssetLines.Select(line => line.Name).Should().Equal("XP", "Life cover", "XE", "Barclays", "Chip");
        _sut.AssetLines.Last().Should().Match<AssetLine>(line => line.Id == id && line.Section == AssetSection.LifeInsurance);
    }

    [Theory]
    [InlineData(AssetSection.LifeInsurance, Currency.GBP)]
    [InlineData(AssetSection.LifeInsurance, Currency.BRL)]
    public void UpdateAssetLine_WithSavedValues_RefusesAnotherSectionOrCurrencyOnly(AssetSection section, Currency currency)
    {
        AddMixedAssetLines();
        var chip = _sut.AssetLines.Single(line => line.Name == "Chip");
        var record = AssetRecord.Create(new DateOnly(2026, 7, 1), [AssetValue.Create(chip, 1m)]);
        _sut.AddAssetRecord(record);

        var act = () => _sut.UpdateAssetLine(chip.Id, "Chip", section, currency, null, isActive: true);
        act.Should().Throw<ArgumentException>().WithMessage("The section and currency can't change after a value was saved.");

        _sut.UpdateAssetLine(chip.Id, "Chip ISA", AssetSection.UnitedKingdom, Currency.GBP, "Note", isActive: false);
        chip.Name.Should().Be("Chip ISA");
        record.ValueOf(chip.Id).Should().Be(1m);

        _sut.RemoveAssetRecord(record.Id);
        _sut.UpdateAssetLine(chip.Id, "Chip", section, currency, null, isActive: true);
        chip.Section.Should().Be(section);
    }

    [Fact]
    public void UpdateAssetLine_WithSavedValues_RefusesAnotherCurrencyInTheSameSection()
    {
        AddMixedAssetLines();
        var cover = _sut.AssetLines.Single(line => line.Name == "Life cover");
        _sut.AddAssetRecord(AssetRecord.Create(new DateOnly(2026, 7, 1), [AssetValue.Create(cover, 1m)]));

        var act = () => _sut.UpdateAssetLine(cover.Id, "Life cover", AssetSection.LifeInsurance, Currency.BRL, null, isActive: true);

        act.Should().Throw<ArgumentException>();
        cover.Currency.Should().Be(Currency.GBP);
    }

    private void AddMixedAssetLines()
    {
        _sut.AddAssetLine(AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL));
        _sut.AddAssetLine(UnitedKingdomLine("Chip"));
        _sut.AddAssetLine(AssetLine.Create("Life cover", AssetSection.LifeInsurance, Currency.GBP));
        _sut.AddAssetLine(UnitedKingdomLine("XE"));
        _sut.AddAssetLine(UnitedKingdomLine("Barclays"));
    }

    private Guid AssetLineIdOf(string name) => _sut.AssetLines.Single(line => line.Name == name).Id;

    private static AssetLine UnitedKingdomLine(string name) => AssetLine.Create(name, AssetSection.UnitedKingdom, Currency.GBP);

    private static Income CreateIncome() =>
        Income.Create(new DateOnly(2026, 7, 1), Lottery, null, 10m, Chase);

    private static Transfer CreateTransfer() =>
        Transfer.Create(new DateOnly(2026, 7, 1), Barclays, Trading212, 500m, destinationAmount: null, "Test transfer", today: TestClock.Today);

    private static BalanceAdjustment CreateBalanceAdjustment() =>
        BalanceAdjustment.Create(new DateOnly(2026, 7, 1), Barclays, 100m, 0m, "Test adjustment");
}
