using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>Seats specialists for missing or outdated decisions.</summary>
public sealed class Flow(IServiceProvider services)
{
    /// <summary>Runs until the plan settles, waits for a decision or spends its returns.</summary>
    public async Task<FlowResult> RunAsync(CasePlan plan, Scope scope, IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        scope.Token.ThrowIfCancellationRequested();
        var specialists = plan.Steps.ToDictionary(step => step, Resolve);
        var run = new Run(plan, scope, progress, ct);

        while (await run.NextAsync() is { } next)
        {
            if (next.IsReturn && next.Spent >= next.Step.Limit)
                return new(FlowState.ReturnsSpent, [next.Report(FlowStepState.Decided)]);

            var outcome = await run.SeatAsync(next, specialists[next.Step]);
            if (outcome.State == FlowStepState.Waiting)
                return new(FlowState.Waiting, [outcome]);
        }

        return new(FlowState.Settled, []);
    }

    private ISpecialist Resolve(CasePlan.Step step) =>
        step.Specialist?.Invoke(services) ?? services.GetKeyedService<ISpecialist>(step.Who)
        ?? throw new InvalidOperationException($"No specialist '{step.Who}' for '{step.Key.Name}'.");

    private sealed record Seat(CasePlan.Step Step, Guid? Previous, int Spent, bool IsReturn, string[] Because)
    {
        internal FlowStep Report(FlowStepState state) =>
            new(Step.Key.Name, Step.Who, state, Spent, Because);
    }

    private sealed class Run(CasePlan plan, Scope scope, IProgress<FlowStep>? progress, CancellationToken ct)
    {
        private readonly ReturnHistory history = new(plan, scope);
        private readonly Dictionary<CasePlan.Step, int> spent = [];

        internal async Task<Seat?> NextAsync()
        {
            foreach (var step in plan.Steps)
            {
                CheckCancellation();
                if (!await step.AppliesAsync(scope)) continue;
                var decision = await scope.GetAsync(step.Key);
                if (decision is null) return new(step, null, 0, false, []);

                var unseen = await scope.UnseenAsync(decision);
                if (unseen.Count == 0) continue;
                var isReturn = !unseen.Any(input => history.Refreshes(step, input));
                var count = 0;
                if (isReturn && !spent.TryGetValue(step, out count))
                    count = await history.SpentAsync(step, decision);

                return new(step, decision.Id, count, isReturn, unseen.Select(f => f.Name).Distinct().ToArray());
            }

            CheckCancellation();
            return null;
        }

        internal async Task<FlowStep> SeatAsync(Seat seat, ISpecialist specialist)
        {
            var desk = scope.Desk(seat.Step.Who);
            using var registration = ct.Register(desk.Cancel);
            progress?.Report(seat.Report(FlowStepState.Seated));
            FlowStep outcome;
            try
            {
                CheckCancellation();
                await specialist.DecideAsync(desk);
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
                    spent[seat.Step] = count;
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
            return outcome;
        }

        private void CheckCancellation()
        {
            ct.ThrowIfCancellationRequested();
            scope.Token.ThrowIfCancellationRequested();
        }
    }
}
