using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>Seats specialists for missing or outdated decisions.</summary>
public sealed class Flow(IServiceProvider services)
{
    /// <summary>Runs until no more work can proceed. Checks required values before settlement.</summary>
    /// <remarks>The caller must run only one plan at a time on a scope.</remarks>
    public async Task<FlowResult> RunAsync(CasePlan plan, Scope scope, IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        scope.Token.ThrowIfCancellationRequested();
        return await new Run(plan, scope, progress, ct, Resolve).ExecuteAsync();
    }

    /// <summary>Keeps decisions current until the caller or the scope cancels.</summary>
    /// <remarks>Use one runner per scope. Scope cancellation ends the watch normally.</remarks>
    public async Task KeepAsync(CasePlan plan, Scope scope, IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (scope.Token.IsCancellationRequested) return;
        var run = new Run(plan, scope, progress, ct, Resolve);
        var observer = Guid.NewGuid().ToString(); // Focus ignores writes from a desk's own author.
        var names = plan.Steps.Select(s => s.Who).Distinct().ToArray();
        FactKey[] keys = [.. plan.ConditionKeys, .. plan.Steps.Select(s => s.Key)];
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                scope.Token.ThrowIfCancellationRequested();
                var desks = names.Select(who => scope.Desk(who)).Append(scope.Desk(observer, keys)).ToArray();
                // Take empty slots too. A first null decision must wake the plan.
                foreach (var desk in desks) await desk.GetAllAsync();
                var result = await run.ExecuteAsync();
                using var wake = CancellationTokenSource.CreateLinkedTokenSource(
                    [ct, scope.Token, .. desks.Select(d => d.Token), .. run.WaitingTokens(result)]);
                await Task.Delay(Timeout.Infinite, wake.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                GC.KeepAlive(desks); // Focus holds weak references to desks.
            }
        }
        catch (OperationCanceledException) when (scope.Token.IsCancellationRequested && !ct.IsCancellationRequested)
        {
        }
    }

    private ISpecialist Resolve(CasePlan.Step step) =>
        step.Specialist?.Invoke(services) ?? services.GetKeyedService<ISpecialist>(step.Who)
        ?? throw new InvalidOperationException($"No specialist '{step.Who}' for '{step.Key.Name}'.");

    private sealed record Seat(CasePlan.Step Step, Guid? Previous, int Spent, bool IsReturn, string[] Because)
    {
        internal bool Exhausted => IsReturn && Spent >= Step.Limit;

        internal FlowStep Stopped => Report(Exhausted ? FlowStepState.Decided : FlowStepState.Waiting);

        internal FlowStep Report(FlowStepState state) =>
            new(Step.Key.Name, Step.Who, state, Spent, Because);
    }

    private sealed class Run(CasePlan plan, Scope scope, IProgress<FlowStep>? progress, CancellationToken ct,
        Func<CasePlan.Step, ISpecialist> resolve)
    {
        private readonly ReturnHistory history = new(plan, scope);
        private readonly Dictionary<CasePlan.Step, ISpecialist> specialists = plan.Steps.ToDictionary(s => s, resolve);
        private readonly Dictionary<CasePlan.Step, (Guid Id, int Count)> spent = [];
        private readonly Dictionary<CasePlan.Step, (Guid? Id, Desk Desk)> waiting = [];
        internal IEnumerable<CancellationToken> WaitingTokens(FlowResult result) =>
            waiting.Where(pair => result.StoppedAt.Any(stop => stop.Fact == pair.Key.Key.Name))
                .Select(pair => pair.Value.Desk.Token);

        internal async Task<FlowResult> ExecuteAsync()
        {
            while (true)
            {
                var (row, checks) = await NextAsync();
                if (row.Count == 0) return await FinishAsync(checks);

                var ready = row.Where(s => !s.Exhausted && !waiting.ContainsKey(s.Step)).ToArray();
                if (ready.Length == 0)
                {
                    var state = row.Any(s => s.Exhausted) ? FlowState.ReturnsSpent : FlowState.Waiting;
                    return new(state, row.Select(s => s.Stopped).ToArray());
                }

                var outcomes = await Task.WhenAll(ready.Select(SeatAsync));
                foreach (var (seat, outcome) in ready.Zip(outcomes))
                {
                    if (outcome.Waiting is { } desk) waiting[seat.Step] = (seat.Previous, desk);
                    if (outcome.Id is { } id) spent[seat.Step] = (id, outcome.Returns);
                }
            }
        }

        private async Task<FlowResult> FinishAsync(List<(CasePlan.Step Step, Fact Decision)> checks)
        {
            var rejected = new List<FlowStep>();
            foreach (var (step, decision) in checks)
            {
                if (step.Requirements.All(accept => accept(decision.Value))) continue;
                var count = await SpentAsync(step, decision);
                rejected.Add(new FlowStep(step.Key.Name, step.Who, FlowStepState.Decided, count, []));
            }

            CheckCancellation();
            return rejected.Count == 0 ? new(FlowState.Settled, []) : new(FlowState.Rejected, rejected);
        }

        private Task<int> SpentAsync(CasePlan.Step step, Fact decision) =>
            spent.TryGetValue(step, out var last) && last.Id == decision.Id
                ? Task.FromResult(last.Count) : history.SpentAsync(step, decision);

        private async Task<(List<Seat> Row, List<(CasePlan.Step, Fact)> Checks)> NextAsync()
        {
            var row = new List<Seat>();
            var checks = new List<(CasePlan.Step, Fact)>();
            foreach (var step in plan.Steps)
            {
                CheckCancellation();
                if (row.Count > 0 && row[0].Step.Row != step.Row) break;
                if (!await step.AppliesAsync(scope))
                {
                    waiting.Remove(step);
                    continue;
                }

                var decision = await scope.GetAsync(step.Key);
                if (waiting.TryGetValue(step, out var prior) &&
                    (prior.Id != decision?.Id || prior.Desk.Token.IsCancellationRequested)) waiting.Remove(step);
                if (decision is null)
                {
                    row.Add(new(step, null, 0, false, []));
                    continue;
                }

                var unseen = await scope.UnseenAsync(decision);
                if (unseen.Count == 0)
                {
                    if (step.Requirements.Count > 0) checks.Add((step, decision));
                    continue;
                }
                var isReturn = !unseen.Any(input => history.Refreshes(step, input));
                var count = isReturn ? await SpentAsync(step, decision) : 0;

                row.Add(new(step, decision.Id, count, isReturn, unseen.Select(f => f.Name).Distinct().ToArray()));
            }

            CheckCancellation();
            return (row, checks);
        }

        private async Task<(Desk? Waiting, Guid? Id, int Returns)> SeatAsync(Seat seat)
        {
            Guid? id = null;
            var desk = scope.Desk(seat.Step.Who);
            using var registration = ct.Register(desk.Cancel);
            progress?.Report(seat.Report(FlowStepState.Seated));
            FlowStep outcome;
            try
            {
                CheckCancellation();
                await specialists[seat.Step].DecideAsync(desk);
                desk.Token.ThrowIfCancellationRequested();
                var current = await scope.GetAsync(seat.Step.Key);
                CheckCancellation();
                if (current?.Id == seat.Previous)
                {
                    outcome = seat.Report(FlowStepState.Waiting);
                }
                else
                {
                    var count = seat.Spent + (seat.IsReturn ? 1 : 0);
                    id = current?.Id;
                    outcome = seat.Report(FlowStepState.Decided) with { Returns = count };
                }
            }
            catch (OperationCanceledException) when (desk.Token.IsCancellationRequested)
            {
                outcome = seat.Report(FlowStepState.Interrupted);
            }
            catch
            {
                progress?.Report(seat.Report(FlowStepState.Failed));
                throw;
            }

            progress?.Report(outcome);
            CheckCancellation();
            return (outcome.State == FlowStepState.Waiting ? desk : null, id, outcome.Returns);
        }

        private void CheckCancellation()
        {
            ct.ThrowIfCancellationRequested();
            scope.Token.ThrowIfCancellationRequested();
        }
    }
}
