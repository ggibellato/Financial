using System;
using System.Collections.Generic;
using System.Linq;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Domain.Entities;

public class Investments
{
    private List<Broker> _activeBrokers = new List<Broker>();
    public IReadOnlyCollection<Broker> ActiveBrokers { get => _activeBrokers.AsReadOnly(); private set => SetActiveBrokers(value); }
    private void SetActiveBrokers(IReadOnlyCollection<Broker> data) => EntityGuard.ReplaceAll(_activeBrokers, data);

    private List<Broker> _historicBrokers = new List<Broker>();
    public IReadOnlyCollection<Broker> HistoricBrokers { get => _historicBrokers.AsReadOnly(); private set => SetHistoricBrokers(value); }
    private void SetHistoricBrokers(IReadOnlyCollection<Broker> data) => EntityGuard.ReplaceAll(_historicBrokers, data);

    /// <summary>
    /// Defaults to GBP - matching three of the four existing brokers - both for a freshly created
    /// aggregate and for a pre-existing data file with no "ReportingCurrency" key, since
    /// deserialization still runs this property's initializer via the real (private) constructor.
    /// </summary>
    public Currency ReportingCurrency { get; private set; } = Currency.GBP;

    /// <summary>
    /// Defaults to true so a pre-existing data file with no "ReportingCurrencyEnabled" key (every
    /// file written before this setting existed) keeps behaving exactly as it already did.
    /// </summary>
    public bool ReportingCurrencyEnabled { get; private set; } = true;

    private Investments() { }

    public static Investments Create() => new();

    public void AddActiveBroker(Broker broker)
    {
        _activeBrokers.Add(broker);
    }

    public void AddHistoricBroker(Broker broker)
    {
        _historicBrokers.Add(broker);
    }

    public void SetReportingCurrency(Currency currency) => ReportingCurrency = currency;

    public void SetReportingCurrencyEnabled(bool enabled) => ReportingCurrencyEnabled = enabled;

    public Broker? FindActiveBroker(string name) => _activeBrokers.FirstOrDefault(broker => broker.Name == name);

    public Broker? FindHistoricBroker(string name) => _historicBrokers.FirstOrDefault(broker => broker.Name == name);

    public Broker GetBroker(string name, bool preferHistoric)
    {
        var broker = preferHistoric
            ? FindHistoricBroker(name) ?? FindActiveBroker(name)
            : FindActiveBroker(name) ?? FindHistoricBroker(name);
        return broker ?? throw new KeyNotFoundException($"Broker \"{name}\" was not found.");
    }

    public bool IsActiveBroker(Broker broker)
    {
        // Reference equality, not name: the same broker name can have both an Active and a
        // Historic record, so matching by name alone would always report "Active".
        return _activeBrokers.Any(active => ReferenceEquals(active, broker));
    }

    /// <summary>
    /// Registers a brand-new Active broker.
    /// </summary>
    /// <exception cref="InvestmentRuleViolationException">
    /// A broker by this name already exists, Active or Historic.
    /// </exception>
    public Broker CreateActiveBroker(string name, string currency, string? legalName = null, string? cnpj = null, bool includeInTithe = false)
    {
        EnsureNameIsUnique(name, excluding: null);

        var broker = Broker.Create(name, currency);
        broker.SetLegalIdentity(legalName, cnpj);
        broker.SetIncludeInTithe(includeInTithe);
        _activeBrokers.Add(broker);
        return broker;
    }

    /// <summary>
    /// Renames and/or re-currencies a broker, Active or Historic, and sets its legal name, CNPJ and tithe inclusion.
    /// </summary>
    /// <param name="preferHistoric">
    /// Resolve the Historic record first when <paramref name="currentName"/> belongs to both - a
    /// real-world broker can have both an Active and a Historic record under the same name (e.g.
    /// once one closed position has been archived while others are still trading), and the caller
    /// is the only one who knows which of the two the request actually meant.
    /// </param>
    /// <exception cref="KeyNotFoundException">No broker by <paramref name="currentName"/> exists.</exception>
    /// <exception cref="InvestmentRuleViolationException">
    /// <paramref name="newName"/> already belongs to a different broker.
    /// </exception>
    public Broker RenameBroker(
        string currentName,
        string newName,
        string newCurrency,
        string? legalName,
        string? cnpj,
        bool preferHistoric = false,
        bool includeInTithe = false)
    {
        var broker = GetBroker(currentName, preferHistoric);
        var twin = IsActiveBroker(broker) ? FindHistoricBroker(currentName) : FindActiveBroker(currentName);

        if (newName != currentName)
        {
            EnsureNameIsUnique(newName, excluding: broker);
        }

        broker.Update(newName, newCurrency, legalName, cnpj);
        broker.SetIncludeInTithe(includeInTithe);
        if (twin is not null && string.Equals(newName, currentName, StringComparison.OrdinalIgnoreCase))
        {
            var (twinLegalName, twinCnpj) = broker.AcceptsLegalIdentity ? (broker.LegalName, broker.Cnpj) : (twin.LegalName, twin.Cnpj);
            twin.Update(newName, twin.Currency, twinLegalName, twinCnpj);
            twin.SetIncludeInTithe(broker.AcceptsTithe ? broker.IncludeInTithe : twin.IncludeInTithe);
        }

        return broker;
    }

    /// <summary>
    /// Deletes an empty broker: an Active one moves to Historic (unless a Historic record of the same
    /// name already exists, in which case that existing record already is its history and nothing is
    /// duplicated); a Historic one is removed permanently.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No broker by this name exists.</exception>
    /// <exception cref="InvestmentRuleViolationException">The broker still has portfolios.</exception>
    public void DeleteBroker(string name)
    {
        var activeBroker = FindActiveBroker(name);
        if (activeBroker is not null)
        {
            EnsureEmpty(activeBroker);
            _activeBrokers.Remove(activeBroker);
            if (FindHistoricBroker(name) is null)
            {
                _historicBrokers.Add(activeBroker);
            }
            return;
        }

        var historicBroker = FindHistoricBroker(name)
            ?? throw new KeyNotFoundException($"Broker \"{name}\" was not found.");

        EnsureEmpty(historicBroker);
        _historicBrokers.Remove(historicBroker);
    }

    private void EnsureNameIsUnique(string name, Broker? excluding)
    {
        if (_activeBrokers.Concat(_historicBrokers).Any(broker => IsAnotherBrokerNamed(broker, name, excluding)))
        {
            throw new InvestmentDuplicateNameException($"A broker named \"{name}\" already exists.");
        }
    }

    private static bool IsAnotherBrokerNamed(Broker broker, string name, Broker? excluding) =>
        broker.Name != excluding?.Name && string.Equals(broker.Name, name, StringComparison.OrdinalIgnoreCase);

    private static void EnsureEmpty(Broker broker)
    {
        if (broker.Portfolios.Count != 0)
        {
            throw new InvestmentRuleViolationException("Cannot delete a broker that still has portfolios.");
        }
    }

    /// <summary>
    /// Retires a fully closed asset from Active Investments into a Historic portfolio of the same
    /// broker, creating that portfolio - and the broker's Historic record itself - when they do not
    /// exist yet.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Lives on the root rather than on <see cref="Broker"/> because it spans both broker
    /// collections: the same real-world broker is two independent records here, and the Historic one
    /// may not exist at all. It is also the only direction offered - an asset never comes back out
    /// of Historic Investments, which is an archive of closed positions.
    /// </para>
    /// <para>
    /// The asset is relocated, not rebuilt, exactly as in <see cref="Broker.MoveAsset"/>: its
    /// transactions, credits and price history are the record of a position that is now closed, and
    /// archiving must not disturb them.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The destination name is blank or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">The Active broker, portfolio, or asset does not exist.</exception>
    /// <exception cref="InvestmentRuleViolationException">
    /// The asset still holds a position, or the Historic destination already holds an asset of that
    /// name, or the new name duplicates an existing Historic portfolio.
    /// </exception>
    public void ArchiveAsset(string brokerName, string sourcePortfolioName, string assetName, string destinationPortfolioName)
    {
        var destinationName = Broker.NormalizeDestinationName(destinationPortfolioName);

        var activeBroker = FindActiveBroker(brokerName)
            ?? throw new KeyNotFoundException($"Broker \"{brokerName}\" was not found in Active Investments.");

        var source = activeBroker.GetPortfolio(sourcePortfolioName);

        var asset = source.FindAsset(assetName)
            ?? throw new KeyNotFoundException($"Asset \"{assetName}\" was not found in portfolio \"{sourcePortfolioName}\".");

        if (asset.PositionType != PositionType.Flat)
        {
            throw new InvestmentRuleViolationException(asset.IsTrackedByBalance
                ? $"\"{assetName}\" still has money invested. Only a fully closed asset can be archived into Historic Investments."
                : $"\"{assetName}\" still holds a position of {asset.Quantity}. Only a fully closed asset can be archived into Historic Investments.");
        }

        var destination = ResolveHistoricDestination(activeBroker, destinationName, assetName);

        source.RemoveAsset(assetName);
        destination.AddAsset(asset);
    }

    /// <summary>
    /// The two broker collections are not mirrors - a broker can be trading with nothing closed yet -
    /// so archiving its first closed asset is what brings its Historic record into being. That is not
    /// a new broker in the user's terms; it is the same one appearing in the historic view for the
    /// first time, so its name and currency are copied and nothing is asked.
    /// </summary>
    private Portfolio ResolveHistoricDestination(Broker activeBroker, string destinationName, string assetName)
    {
        var historicBroker = FindHistoricBroker(activeBroker.Name);
        if (historicBroker is not null)
        {
            // Resolve before anything is created: this can refuse, and a half-built Historic side
            // would survive in memory and be written by the next unrelated save.
            return historicBroker.ResolveDestination(destinationName, assetName);
        }

        historicBroker = Broker.Create(activeBroker.Name, activeBroker.Currency);
        historicBroker.SetLegalIdentity(activeBroker.LegalName, activeBroker.Cnpj);
        historicBroker.SetIncludeInTithe(activeBroker.IncludeInTithe);
        AddHistoricBroker(historicBroker);

        // A broker created this instant holds nothing, so there is no name to clash with.
        return historicBroker.AddPortfolio(destinationName);
    }
}
