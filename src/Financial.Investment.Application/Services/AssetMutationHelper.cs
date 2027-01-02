using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Application.Services;

internal static class AssetMutationHelper
{
    public delegate bool TryParseDelegate<TEnum>(string? value, out TEnum parsed);

    public static CostBasisMethod ResolveCostBasisMethod(IInvestmentRepository repository, InvestmentScope scope, string brokerName) =>
        FindBroker(repository, scope, brokerName)?.CostBasisMethod ?? CostBasisMethod.AverageCost;

    public static Broker? FindBroker(IInvestmentRepository repository, InvestmentScope scope, string brokerName) =>
        repository.GetBrokerList(scope).FirstOrDefault(b => string.Equals(b.Name, brokerName, StringComparison.Ordinal));

    public static Broker ResolveActiveBroker(IInvestmentRepository repository, string brokerName) =>
        FindBroker(repository, InvestmentScope.Active, brokerName)
            ?? throw new KeyNotFoundException($"Active broker \"{brokerName}\" was not found.");

    public static string BrokerStatus(Investments investments, Broker broker) =>
        investments.IsActiveBroker(broker) ? "Active" : "Historic";

    public static async Task<AssetDetailsDTO?> ExecuteParsedMutationAsync<TEnum>(
        IInvestmentRepository repository,
        INavigationService navigationService,
        InvestmentScope scope,
        string? brokerName,
        string? portfolioName,
        string? assetName,
        string? typeValue,
        TryParseDelegate<TEnum> parser,
        Func<Asset, TEnum, bool> mutation)
    {
        if (!parser(typeValue, out var parsed))
        {
            return null;
        }

        return await ExecuteAssetMutationAsync(
            repository,
            navigationService,
            scope,
            brokerName,
            portfolioName,
            assetName,
            asset => mutation(asset, parsed)).ConfigureAwait(false);
    }

    public static async Task<AssetDetailsDTO?> ExecuteAssetMutationAsync(
        IInvestmentRepository repository,
        INavigationService navigationService,
        InvestmentScope scope,
        string? brokerName,
        string? portfolioName,
        string? assetName,
        Func<Asset, bool> mutation)
    {
        if (AssetContextValidator.IsInvalid(brokerName, portfolioName, assetName))
        {
            return null;
        }

        // The asset is found inside the save, not before it: a save that is refused while this one
        // waits replaces every entity, and a change to the old asset would be lost without an error.
        var saved = await repository.ApplyAndSaveAsync(() =>
            repository.GetAsset(brokerName!, portfolioName!, assetName!, scope) is { } asset && mutation(asset)).ConfigureAwait(false);
        if (!saved)
        {
            return null;
        }

        return navigationService.GetAssetDetails(brokerName!, portfolioName!, assetName!, scope);
    }
}
