using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetLineServiceTests
{
    private readonly StubCashFlowRepository _repository;
    private readonly StubBrokerHoldingsReader _brokerHoldingsReader;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AssetLineService> _logger;
    private readonly AssetLineService _sut;

    public AssetLineServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _brokerHoldingsReader = new StubBrokerHoldingsReader();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AssetLineService>();
        _sut = new AssetLineService(_repository, _brokerHoldingsReader, _tracer, _logger);
    }

    [Fact]
    public void GetAssetLines_ReturnsEveryFieldWithSectionsInDisplayOrder()
    {
        var cover = AddLine("Cover", AssetSection.LifeInsurance, Currency.BRL, "Family", isActive: false);
        AddLine("Chip");
        AddLine("XP", AssetSection.Brazil, Currency.BRL);
        AddLine("Barclays");

        var result = _sut.GetAssetLines();

        using (new AssertionScope())
        {
            result.Select(line => line.Name).Should().Equal("XP", "Chip", "Barclays", "Cover");
            result[3].Should().BeEquivalentTo(new AssetLineDTO
            {
                Id = cover.Id, Name = "Cover", Section = "LifeInsurance", Currency = "BRL", Note = "Family", IsActive = false, HasValues = false
            });
            _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.GetAssetLines");
        }
    }

    [Fact]
    public void GetAssetLines_WhenTheReadFails_RecordsTheFailedSpan()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("Simulated read failure.");

        var act = () => _sut.GetAssetLines();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AssetLineService.GetAssetLines");
    }

    [Fact]
    public async Task CreateAssetLineAsync_AddsTheLineLastInItsSectionAndSaves()
    {
        AddLine("Chip");
        AddLine("Cover", AssetSection.LifeInsurance);

        var result = await _sut.CreateAssetLineAsync(CreateRequest(" XE ", note: " Four times salary "));

        using (new AssertionScope())
        {
            result.Name.Should().Be("XE");
            result.Note.Should().Be("Four times salary");
            _sut.GetAssetLines().Select(line => line.Name).Should().Equal("Chip", "XE", "Cover");
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.CreateAssetLine")
                .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Theory]
    [InlineData("Chip")]
    [InlineData("CHIP")]
    [InlineData("  chip ")]
    public async Task CreateAssetLineAsync_WithANameAlreadyInTheSection_IsRefused(string name)
    {
        AddLine("Chip");

        var act = async () => await _sut.CreateAssetLineAsync(CreateRequest(name));

        await act.Should().ThrowAsync<DuplicateNameException>()
            .WithMessage($"An asset line named \"{name.Trim()}\" already exists under United Kingdom.");
        _repository.SaveChangesCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<DuplicateNameException>("CashFlow.AssetLineService.CreateAssetLine");
        _logger.Entries.Select(entry => entry.Message).Should().Equal("CreateAssetLine started");
    }

    [Fact]
    public async Task CreateAssetLineAsync_WithANameUsedInAnotherSection_IsAccepted()
    {
        AddLine("Chip");

        await _sut.CreateAssetLineAsync(CreateRequest("Chip", section: "LifeInsurance"));

        _repository.AssetLines.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(" ", "UnitedKingdom", "GBP", "Name is required.")]
    [InlineData("Chip", "France", "GBP", "Section 'France' is not recognized.")]
    [InlineData("Chip", "1", "GBP", "Section '1' is not recognized.")]
    [InlineData("Chip", "UnitedKingdom", "Peso", "Currency 'Peso' is not recognized.")]
    [InlineData("Chip", "UnitedKingdom", "7", "Currency '7' is not recognized.")]
    [InlineData("Chip", "UnitedKingdom", "BRL", "A line in United Kingdom must be in GBP.")]
    public async Task CreateAssetLineAsync_WithAnInvalidField_IsRefused(string name, string section, string currency, string message)
    {
        var act = async () => await _sut.CreateAssetLineAsync(CreateRequest(name, section, currency));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        _repository.AssetLines.Should().BeEmpty();
        _repository.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateAssetLineAsync_ChangesTheFieldsAndKeepsItsPlace()
    {
        var chip = AddLine("Chip");
        AddLine("Barclays");

        var result = await _sut.UpdateAssetLineAsync(chip.Id, UpdateRequest("CHIP", note: "Two accounts", isActive: false));

        using (new AssertionScope())
        {
            result.Should().BeEquivalentTo(new AssetLineDTO
            {
                Id = chip.Id, Name = "CHIP", Section = "UnitedKingdom", Currency = "GBP", Note = "Two accounts", IsActive = false, HasValues = false
            });
            _repository.AssetLines.Select(line => line.Name).Should().Equal("CHIP", "Barclays");
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.UpdateAssetLine");
        }
    }

    [Fact]
    public async Task UpdateAssetLineAsync_ToAnotherSection_PutsTheLineLastThere()
    {
        var chip = AddLine("Chip");
        AddLine("Cover", AssetSection.LifeInsurance);

        await _sut.UpdateAssetLineAsync(chip.Id, UpdateRequest("Chip", section: "LifeInsurance"));

        _sut.GetAssetLines().Select(line => line.Name).Should().Equal("Cover", "Chip");
    }

    [Theory]
    [InlineData("Barclays", "UnitedKingdom", "An asset line named \"Barclays\" already exists under United Kingdom.")]
    [InlineData(" cover ", "LifeInsurance", "An asset line named \"cover\" already exists under Life insurance.")]
    public async Task UpdateAssetLineAsync_WithAnotherLinesNameInTheTargetSection_IsRefused(string name, string section, string message)
    {
        var chip = AddLine("Chip");
        AddLine("Barclays");
        AddLine("Cover", AssetSection.LifeInsurance);

        var act = async () => await _sut.UpdateAssetLineAsync(chip.Id, UpdateRequest(name, section));

        await act.Should().ThrowAsync<DuplicateNameException>().WithMessage(message);
        chip.Name.Should().Be("Chip");
        _repository.SaveChangesCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<DuplicateNameException>("CashFlow.AssetLineService.UpdateAssetLine");
    }

    [Fact]
    public async Task UpdateAssetLineAsync_WithoutAName_IsRefused()
    {
        var chip = AddLine("Chip");

        var act = async () => await _sut.UpdateAssetLineAsync(chip.Id, UpdateRequest(" "));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Name is required.");
        _repository.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateAssetLineAsync_WithAnUnknownId_IsRefused()
    {
        var act = async () => await _sut.UpdateAssetLineAsync(Guid.NewGuid(), UpdateRequest("Chip"));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AssetLineService.UpdateAssetLine");
    }

    [Theory]
    [InlineData("Up", new[] { "Barclays", "Chip" }, 1)]
    [InlineData("Down", new[] { "Chip", "Barclays" }, 0)]
    public async Task MoveAssetLineAsync_SavesOnlyWhenTheLineCanMove(string direction, string[] expected, int saves)
    {
        AddLine("Chip");
        var barclays = AddLine("Barclays");

        await _sut.MoveAssetLineAsync(barclays.Id, new AssetLineMoveDTO { Direction = direction });

        using (new AssertionScope())
        {
            _repository.AssetLines.Select(line => line.Name).Should().Equal(expected);
            _repository.SaveChangesCallCount.Should().Be(saves);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.MoveAssetLine");
        }
    }

    [Theory]
    [InlineData("Sideways")]
    [InlineData("0")]
    public async Task MoveAssetLineAsync_WithAnUnknownDirection_IsRefused(string direction)
    {
        var chip = AddLine("Chip");

        var act = async () => await _sut.MoveAssetLineAsync(chip.Id, new AssetLineMoveDTO { Direction = direction });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Direction '{direction}' is not recognized.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AssetLineService.MoveAssetLine");
    }

    [Fact]
    public async Task MoveAssetLineAsync_WithAnUnknownId_IsRefused()
    {
        var act = async () => await _sut.MoveAssetLineAsync(Guid.NewGuid(), new AssetLineMoveDTO { Direction = "Up" });

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task DeleteAssetLineAsync_RemovesOnlyThatLineAndSaves()
    {
        var chip = AddLine("Chip");
        AddLine("Barclays");

        await _sut.DeleteAssetLineAsync(chip.Id);

        using (new AssertionScope())
        {
            _repository.AssetLines.Should().ContainSingle().Which.Name.Should().Be("Barclays");
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.DeleteAssetLine");
        }
    }

    [Fact]
    public async Task DeleteAssetLineAsync_WithAnUnknownId_IsRefused()
    {
        var act = async () => await _sut.DeleteAssetLineAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AssetLineService.DeleteAssetLine");
    }

    [Fact]
    public async Task DeleteAssetLineAsync_WithAValueInARecord_IsRefusedUntilTheRecordIsGone()
    {
        var chip = AddLine("Chip");
        AddLine("Barclays");
        var record = AssetRecord.Create(new DateOnly(2026, 7, 1), [AssetValue.Create(chip, 0m)]);
        _repository.AddAssetRecord(record);

        var act = async () => await _sut.DeleteAssetLineAsync(chip.Id);

        await act.Should().ThrowAsync<EntityInUseException>().WithMessage("This line has values in saved records. Deactivate it instead.");
        _tracer.ShouldHaveFailedSpan<EntityInUseException>("CashFlow.AssetLineService.DeleteAssetLine");
        _sut.GetAssetLines().Select(line => line.HasValues).Should().Equal(true, false);

        _repository.DeleteAssetRecord(record.Id);
        await _sut.DeleteAssetLineAsync(chip.Id);
        _repository.AssetLines.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-01")]
    public async Task CreateAndUpdateAssetLineAsync_SetChangeAndRemoveTheSourceAccount()
    {
        var chase = TestAccounts.Bank("Chase");
        var monzo = TestAccounts.Bank("Monzo");
        _repository.Accounts.AddRange([chase, monzo]);

        var created = await _sut.CreateAssetLineAsync(
            new AssetLineCreateDTO { Name = "Chip", Section = "UnitedKingdom", Currency = "GBP", IsActive = true, SourceAccountId = chase.Id });
        var changed = await _sut.UpdateAssetLineAsync(
            created.Id, new AssetLineUpdateDTO { Name = "Chip", Section = "UnitedKingdom", Currency = "GBP", IsActive = true, SourceAccountId = monzo.Id });
        var removed = await _sut.UpdateAssetLineAsync(created.Id, UpdateRequest("Chip"));

        new[] { created.SourceAccountId, changed.SourceAccountId, removed.SourceAccountId }.Should().Equal(chase.Id, monzo.Id, null);
    }

    [Fact]
    public async Task CreateAssetLineAsync_WithAnUnknownSourceAccount_IsRefused()
    {
        var unknown = Guid.NewGuid();

        var act = () => _sut.CreateAssetLineAsync(
            new AssetLineCreateDTO { Name = "Chip", Section = "UnitedKingdom", Currency = "GBP", IsActive = true, SourceAccountId = unknown });

        (await act.Should().ThrowAsync<ArgumentException>()).WithMessage($"Source account '{unknown}' is not recognized.");
        _repository.AssetLines.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public void GetBrokers_ReturnsEachBrokerWithItsPortfolios()
    {
        _brokerHoldingsReader.Brokers.Add(new InvestmentBroker("XPI", Currency.BRL, [new("FII", IsHistoric: false), new("Fundo", IsHistoric: true)]));

        var result = _sut.GetBrokers();

        result.Should().ContainSingle().Which.Should().BeEquivalentTo(new AssetLineBrokerDTO
        {
            Name = "XPI",
            Currency = "BRL",
            Portfolios = [new() { Name = "FII", IsHistoric = false }, new() { Name = "Fundo", IsHistoric = true }]
        });
        _tracer.ShouldHaveSucceededSpan("CashFlow.AssetLineService.GetBrokers");
    }

    [Fact]
    public void GetBrokers_WhenTheReadFails_RecordsTheFailedSpan()
    {
        _brokerHoldingsReader.ThrowOnGetBrokers = new InvalidOperationException("Simulated read failure.");

        var act = () => _sut.GetBrokers();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AssetLineService.GetBrokers");
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public async Task CreateAndUpdateAssetLineAsync_SetChangeAndRemoveTheSourceBroker()
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII", "Acoes");

        var created = await _sut.CreateAssetLineAsync(new AssetLineCreateDTO
        {
            Name = "XP", Section = "Brazil", Currency = "BRL", IsActive = true, SourceBroker = SourceBroker("XPI", "FII", "Acoes")
        });
        var changed = await _sut.UpdateAssetLineAsync(created.Id, BrazilRequest(SourceBroker("XPI", "Acoes")));
        var removed = await _sut.UpdateAssetLineAsync(created.Id, BrazilRequest(null));

        using (new AssertionScope())
        {
            created.SourceBroker.Should().BeEquivalentTo(SourceBroker("XPI", "FII", "Acoes"));
            changed.SourceBroker.Should().BeEquivalentTo(SourceBroker("XPI", "Acoes"));
            removed.SourceBroker.Should().BeNull();
        }
    }

    [Theory]
    [InlineData("Nubank", "FII", "Broker 'Nubank' is not recognized.")]
    [InlineData("Trading 212", "ETF", "Trading 212 isn't in BRL.")]
    [InlineData("XPI", "Fundo", "XPI has no portfolio 'Fundo'.")]
    [InlineData("XPI", null, "Choose at least one portfolio.")]
    public async Task UpdateAssetLineAsync_WithABrokerThatCannotBeLinked_IsRefused(string broker, string? portfolio, string message)
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII");
        _brokerHoldingsReader.AddBroker("Trading 212", Currency.GBP, "ETF");
        var line = AddLine("XP", AssetSection.Brazil, Currency.BRL);

        var act = () => _sut.UpdateAssetLineAsync(line.Id, BrazilRequest(SourceBroker(broker, portfolio is null ? [] : [portfolio])));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        line.SourceBroker.Should().BeNull();
        _repository.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-06")]
    public async Task UpdateAssetLineAsync_WhoseBrokerNoLongerExists_KeepsItsLinkWhileOtherFieldsChange()
    {
        var line = AddBrokerLine("Old broker", "FII", "Acoes");

        var result = await _sut.UpdateAssetLineAsync(line.Id, BrazilRequest(SourceBroker("Old broker", "FII", "Acoes"), note: "Closed", isActive: false));

        result.Note.Should().Be("Closed");
        result.IsActive.Should().BeFalse();
        result.SourceBroker.Should().BeEquivalentTo(SourceBroker("Old broker", "FII", "Acoes"));
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-06")]
    public async Task UpdateAssetLineAsync_WithAPortfolioThatNoLongerExists_ChecksOnlyTheOnesAdded()
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "Acoes");
        var line = AddBrokerLine("XPI", "Renamed");

        var added = await _sut.UpdateAssetLineAsync(line.Id, BrazilRequest(SourceBroker("XPI", "Renamed", "Acoes")));
        var unknown = () => _sut.UpdateAssetLineAsync(line.Id, BrazilRequest(SourceBroker("XPI", "Renamed", "Fundo")));

        added.SourceBroker!.Portfolios.Should().Equal("Renamed", "Acoes");
        await unknown.Should().ThrowAsync<ArgumentException>().WithMessage("XPI has no portfolio 'Fundo'.");
    }

    [Fact]
    public async Task UpdateAssetLineAsync_ToACurrencyItsBrokerIsNotIn_IsRefused()
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII");
        var line = AssetLine.Create("Cover", AssetSection.LifeInsurance, Currency.BRL, sourceBroker: BrokerPortfolios.Create("XPI", ["FII"]));
        _repository.AddAssetLine(line);

        var act = () => _sut.UpdateAssetLineAsync(line.Id, new AssetLineUpdateDTO
        {
            Name = "Cover", Section = "LifeInsurance", Currency = "GBP", IsActive = true, SourceBroker = SourceBroker("XPI", "FII")
        });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("XPI isn't in GBP.");
        line.Currency.Should().Be(Currency.BRL);
    }

    private static AssetLineSourceBrokerDTO SourceBroker(string name, params string[] portfolios) => new() { Name = name, Portfolios = portfolios };

    private static AssetLineUpdateDTO BrazilRequest(AssetLineSourceBrokerDTO? sourceBroker, string? note = null, bool isActive = true) =>
        new() { Name = "XP", Section = "Brazil", Currency = "BRL", Note = note, IsActive = isActive, SourceBroker = sourceBroker };

    private AssetLine AddBrokerLine(string broker, params string[] portfolios)
    {
        var line = AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL, sourceBroker: BrokerPortfolios.Create(broker, portfolios));
        _repository.AddAssetLine(line);
        return line;
    }

    private AssetLine AddLine(
        string name, AssetSection section = AssetSection.UnitedKingdom, Currency currency = Currency.GBP, string? note = null, bool isActive = true)
    {
        var line = AssetLine.Create(name, section, currency, note, isActive);
        _repository.AddAssetLine(line);
        return line;
    }

    private static AssetLineCreateDTO CreateRequest(
        string name, string section = "UnitedKingdom", string currency = "GBP", string? note = null) =>
        new() { Name = name, Section = section, Currency = currency, Note = note, IsActive = true };

    private static AssetLineUpdateDTO UpdateRequest(
        string name, string section = "UnitedKingdom", string? note = null, bool isActive = true) =>
        new() { Name = name, Section = section, Currency = "GBP", Note = note, IsActive = isActive };
}
