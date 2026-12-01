using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class NavigationService : INavigationService
{
    private const string EntityType = "Navigation";

    private readonly IInvestmentRepository _repository;
    private readonly IHoldingValuationService _holdingValuationService;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<NavigationService> _logger;

    public NavigationService(
        IInvestmentRepository repository,
        IHoldingValuationService holdingValuationService,
        ITelemetryTracer tracer,
        ILogger<NavigationService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _holdingValuationService = holdingValuationService ?? throw new ArgumentNullException(nameof(holdingValuationService));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public TreeNodeDTO GetNavigationTree(InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetNavigationTree");
        try
        {
            var brokers = GetBrokers(scope);

            var rootNode = new TreeNodeDTO
            {
                NodeType = TreeNodeType.Investments,
                DisplayName = "All Investments"
            };

            foreach (var broker in brokers)
            {
                rootNode.Children.Add(NavigationMapper.BuildBrokerTreeNode(broker));
            }

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetNavigationTree");
            return rootNode;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AssetDetailsDTO? GetAssetDetails(string brokerName, string portfolioName, string assetName, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetAssetDetails");
        try
        {
            if (AssetContextValidator.IsInvalid(brokerName, portfolioName, assetName))
            {
                span.MarkSuccess();
                _logger.LogInformation("{Operation} completed", "GetAssetDetails");
                return null;
            }

            var asset = _repository.GetAsset(brokerName, portfolioName, assetName, scope);

            if (asset == null)
            {
                span.MarkSuccess();
                _logger.LogInformation("{Operation} completed", "GetAssetDetails");
                return null;
            }

            var activeGains = asset.IsTrackedByBalance
                ? asset.RealisedGains.Where(r => r.Status == RealisedGainStatus.Active).ToDictionary(r => r.TransactionId)
                : null;
            var transactions = asset.Transactions
                .Select(t => NavigationMapper.MapTransaction(t, activeGains?.GetValueOrDefault(t.Id)))
                .OrderByDescending(t => t.Date)
                .ToList();

            var credits = asset.Credits
                .Select(c => NavigationMapper.MapCredit(c, asset))
                .OrderByDescending(c => c.Date)
                .ToList();

            var netFlowsByEntry = asset.IsTrackedByBalance
                ? BalanceHistoryCalculator.NetFlowsSincePrevious(asset.PriceSnapshots, asset.BalanceFlows)
                : new Dictionary<DateOnly, decimal>();
            var priceSnapshots = asset.PriceSnapshots
                .Select(entry => NavigationMapper.MapPriceEntry(entry, netFlowsByEntry.TryGetValue(entry.Date, out var netFlows) ? netFlows : null))
                .OrderByDescending(p => p.Date)
                .ToList();

            var realisedGains = asset.RealisedGains
                .Select(NavigationMapper.MapRealisedGain)
                .ToList();

            var corporateActions = asset.CorporateActions
                .OrderBy(ca => ca.EffectiveDate)
                .Select(ca => NavigationMapper.MapCorporateAction(ca, asset))
                .ToList();

            var taxJurisdictions = asset.TaxClassifications
                .Where(c => c.Status == TaxClassificationStatus.Active)
                .Select(c => c.Jurisdiction)
                .Distinct()
                .OrderBy(j => j.ToString(), StringComparer.Ordinal)
                .Select(j => j.ToString())
                .ToList();

            var broker = _repository.GetBrokerList(InvestmentScope.Active).FirstOrDefault(b => b.Name == brokerName)
                ?? _repository.GetBrokerList(InvestmentScope.Historic).FirstOrDefault(b => b.Name == brokerName);
            var costBasisMethod = broker?.CostBasisMethod ?? CostBasisMethod.AverageCost;

            var (totalBought, totalSold, totalCredits) = AssetTotalsCalculator.CalculateTotals(asset);
            var valuation = _holdingValuationService.GetValuation(asset, scope);
            var result = PositionResultCalculator.ForOpenPosition(valuation.UnrealisedGain, valuation.CostOfUnitsHeld, totalCredits);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAssetDetails");
            return new AssetDetailsDTO
            {
                Name = asset.Name,
                BrokerName = brokerName,
                PortfolioName = portfolioName,
                Ticker = asset.Ticker,
                ISIN = asset.ISIN,
                Cnpj = asset.Cnpj,
                AdministratorCnpj = asset.AdministratorCnpj,
                Exchange = asset.Exchange,
                Currency = broker?.Currency ?? string.Empty,
                Country = asset.Country,
                LocalTypeCode = asset.LocalTypeCode,
                Class = asset.Class,
                ValuationMethod = asset.ValuationMethod,
                IncomePolicy = asset.IncomePolicy,
                IsTrackedByBalance = asset.IsTrackedByBalance,
                IsPricedFromCvm = asset.IsPricedFromCvm,
                CanRecalculateQuotas = asset.CanRecalculateQuotasFromCvm,
                Quantity = asset.IsTrackedByBalance ? null : asset.Quantity,
                AveragePrice = asset.IsTrackedByBalance ? null : asset.AveragePrice,
                AverageSellPrice = asset.AverageSellPrice,
                PositionType = NavigationMapper.PositionTypeFor(asset, scope),
                TotalBought = totalBought,
                TotalSold = totalSold,
                TotalCredits = totalCredits,
                RealisedGainLoss = asset.RealisedGainLoss,
                RealisedGainLossSharesOnly = asset.RealisedGainLossSharesOnly,
                RealisedGainGross = asset.RealisedGainGross,
                MarketValue = valuation.MarketValue,
                CostOfUnitsHeld = valuation.CostOfUnitsHeld,
                UnrealisedGain = valuation.UnrealisedGain,
                ResultPercent = result.ResultPercent,
                ResultWithCreditsPercent = result.ResultWithCreditsPercent,
                PriceAsOfDate = valuation.PriceAsOfDate,
                NetFlowsSinceBalance = valuation.NetFlowsSincePrice,
                MarketStatus = valuation.MarketStatus,
                PriceOnlyReturn = valuation.PriceOnlyReturn,
                TotalReturn = valuation.TotalReturn,
                Transactions = transactions,
                Credits = credits,
                PriceSnapshots = priceSnapshots,
                RealisedGains = realisedGains,
                CorporateActions = corporateActions,
                CostBasisMethod = costBasisMethod,
                TaxJurisdictions = taxJurisdictions
            };
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IEnumerable<BrokerNodeDTO> GetBrokers(InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetBrokers");
        try
        {
            var brokers = _repository.GetBrokerList(scope).OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase);
            var result = brokers.Select(broker => NavigationMapper.MapBroker(broker, scope)).ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetBrokers");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<OpenLotDTO>? GetOpenLots(string brokerName, string portfolioName, string assetName, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetOpenLots");
        try
        {
            var asset = _repository.GetAsset(brokerName, portfolioName, assetName, scope);
            if (asset is null)
            {
                span.MarkSuccess();
                _logger.LogInformation("{Operation} completed", "GetOpenLots");
                return null;
            }

            var result = OpenLotTracker.GetOpenLots(asset.Transactions)
                .Select(NavigationMapper.MapOpenLot)
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetOpenLots");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(NavigationService), operationName, EntityType);
    }
}
