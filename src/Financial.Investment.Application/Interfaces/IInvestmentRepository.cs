using Financial.Investment.Application.Enums;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Sync;

namespace Financial.Investment.Application.Interfaces;

public interface IInvestmentRepository : ISyncStatusProvider
{
    IEnumerable<Asset> GetAssetsByBroker(string name, InvestmentScope scope = InvestmentScope.Active);
    IEnumerable<Asset> GetAssetsByBrokerPortfolio(string broker, string portfolio, InvestmentScope scope = InvestmentScope.Active);
    IEnumerable<Broker> GetBrokerList(InvestmentScope scope = InvestmentScope.Active);
    Asset? GetAsset(string brokerName, string portfolioName, string assetName, InvestmentScope scope = InvestmentScope.Active);

    /// <summary>
    /// The aggregate root, for operations that span both investment scopes.
    /// </summary>
    /// <remarks>
    /// Archiving is the one such operation: the same real-world broker is two independent records,
    /// and the Historic one may not exist yet, so it has to be added to a collection no scoped query
    /// exposes for writing. Prefer the scoped queries above for everything else - they say what they
    /// reach, and this does not.
    /// </remarks>
    Investments GetInvestments();

    /// <summary>
    /// Runs <paramref name="applyChanges"/> with exclusive access to the in-memory graph, then
    /// persists the whole document when it reports a change.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Saving re-serializes the entire object graph, so a mutation running on another thread part
    /// way through that walk breaks it. Handing the mutation in is what puts both under the same
    /// exclusion; mutating an entity first and saving afterwards does not, which is why there is
    /// no plain save method to call instead.
    /// </para>
    /// <para>
    /// The delegate must be synchronous, and must not call back into this method: the exclusion
    /// is not reentrant, so a nested call deadlocks the process rather than throwing.
    /// </para>
    /// <para>
    /// If the delegate or the write throws, the in-memory document is replaced by a fresh copy of
    /// the last one persisted before the exception propagates, so no half-applied or unsaved change
    /// survives to be written by a later save. Entities read before the failure belong to the
    /// discarded copy: read them again through this repository.
    /// </para>
    /// </remarks>
    /// <param name="applyChanges">
    /// Applies the change and returns true when something changed and must be persisted. Returning
    /// false means nothing changed: nothing is written.
    /// </param>
    /// <returns>What <paramref name="applyChanges"/> reported: true when the document was written.</returns>
    Task<bool> ApplyAndSaveAsync(Func<bool> applyChanges);
}
