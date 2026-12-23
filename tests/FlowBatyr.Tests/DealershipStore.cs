using FocusBatyr;

namespace FlowBatyr.Tests;

// The dealership keeps its ledger across service providers. Focus owns the scope and restores the inputs.
internal sealed class DealershipStore : IFactStore
{
    private readonly List<(ScopeAddress Floor, StoredFact Fact)> ledger = [];

    public Task SaveAsync(ScopeAddress floor, StoredFact fact, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ledger.Add((floor, fact));
        return AfterSave?.Invoke(fact) ?? Task.CompletedTask;
    }

    internal Func<StoredFact, Task>? AfterSave
    {
        get; init;
    }

    internal Func<StoredFact, Task>? AfterRead
    {
        get; init;
    }

    public async Task<StoredFact?> LatestAsync(ScopeAddress floor, string name, CancellationToken ct)
    {
        var current = Versions(floor, name).LastOrDefault();
        if (current is not null && AfterRead is not null)
        {
            await AfterRead(current);
        }

        return current;
    }

    public Task<IReadOnlyList<StoredFact>> AllAsync(ScopeAddress floor, string name, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StoredFact>>(Versions(floor, name).ToArray());

    public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(ledger.Select(entry => entry.Fact).SingleOrDefault(fact => fact.Id == id));

    private IEnumerable<StoredFact> Versions(ScopeAddress floor, string name) =>
        ledger.Where(entry => entry.Floor.Equals(floor) && entry.Fact.Name == name).Select(entry => entry.Fact);
}
