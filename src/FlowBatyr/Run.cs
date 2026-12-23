using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

internal sealed class Run(
    CasePlan plan,
    Scope scope,
    IProgress<FlowStep>? progress,
    RunLifetime lifetime,
    IServiceProvider services)
{
    private readonly ReturnHistory history = new(plan, scope);
    private readonly Dictionary<CasePlan.Step, ISpecialist> specialists =
        plan.Steps.ToDictionary(step => step, step => Resolve(step, services));

    private readonly Dictionary<CasePlan.Step, Revision> spent = [];
    private readonly Dictionary<CasePlan.Step, Pending> waiting = [];

    internal async Task<FlowResult> ExecuteAsync()
    {
        while (true)
        {
            var row = await NextAsync();
            if (row.Seats.Count == 0)
            {
                return await FinishAsync(row.Checks);
            }

            var ready = row.Seats.Where(CanStart).ToArray();
            if (ready.Length == 0)
            {
                return row.Stop();
            }

            var outcomes = await Task.WhenAll(ready.Select(SeatAsync));
            foreach (var outcome in outcomes)
            {
                Remember(outcome);
            }
        }
    }

    internal IEnumerable<CancellationToken> WaitingTokens(FlowResult result) =>
        waiting.Where(pair => result.StoppedAt.Any(stop => stop.Fact == pair.Key.Key.Name))
            .Select(pair => pair.Value.Desk.Token);

    private bool CanStart(Seat seat) => !seat.Exhausted && !waiting.ContainsKey(seat.Step);

    private async Task<NextRow> NextAsync()
    {
        var row = new NextRow();
        foreach (var step in plan.Steps)
        {
            CheckCancellation();
            if (row.IsBefore(step))
            {
                break;
            }

            if (!await step.AppliesAsync(scope))
            {
                waiting.Remove(step);
                continue;
            }

            await InspectAsync(step, row);
        }

        CheckCancellation();
        return row;
    }

    private async Task InspectAsync(CasePlan.Step step, NextRow row)
    {
        var decision = await scope.GetAsync(step.Key);
        if (waiting.TryGetValue(step, out var prior) && prior.Changed(decision))
        {
            waiting.Remove(step);
        }

        if (decision is null)
        {
            row.Seats.Add(new Seat(lifetime.Id, step, null, 0, false, []));
            return;
        }

        var unseen = await scope.UnseenAsync(decision);
        if (unseen.Count == 0)
        {
            if (step.HasRequirements)
            {
                row.Checks.Add(new Check(step, decision));
            }

            return;
        }

        var isReturn = !unseen.Any(input => history.Refreshes(step, input));
        var count = isReturn ? await SpentAsync(step, decision) : 0;
        var changes = unseen.Select(fact => fact.Name).Distinct().ToArray();
        row.Seats.Add(new Seat(lifetime.Id, step, decision.Id, count, isReturn, changes));
    }

    private async Task<SeatOutcome> SeatAsync(Seat seat)
    {
        var desk = scope.Desk(seat.Step.Who);
        using var registration = lifetime.Token.Register(desk.Cancel);
        progress?.Report(seat.Report(FlowStepState.Seated));

        SeatOutcome outcome;
        try
        {
            outcome = await DecideAsync(seat, desk);
        }
        catch (OperationCanceledException) when (desk.Token.IsCancellationRequested)
        {
            outcome = new SeatOutcome(seat, seat.Report(FlowStepState.Interrupted));
        }
        catch
        {
            progress?.Report(seat.Report(FlowStepState.Failed));
            throw;
        }

        progress?.Report(outcome.Report);
        CheckCancellation();
        return outcome;
    }

    private async Task<SeatOutcome> DecideAsync(Seat seat, Desk desk)
    {
        CheckCancellation();
        await specialists[seat.Step].DecideAsync(desk);
        desk.Token.ThrowIfCancellationRequested();

        var current = await scope.GetAsync(seat.Step.Key);
        CheckCancellation();
        if (current?.Id == seat.Previous)
        {
            return new SeatOutcome(seat, seat.Report(FlowStepState.Waiting), WaitingDesk: desk);
        }

        var count = seat.Spent + (seat.IsReturn ? 1 : 0);
        var report = seat.Report(FlowStepState.Decided) with
        {
            Returns = count
        };
        return new SeatOutcome(seat, report, current?.Id);
    }

    private void Remember(SeatOutcome outcome)
    {
        var seat = outcome.Seat;
        if (outcome.WaitingDesk is { } desk)
        {
            waiting[seat.Step] = new Pending(seat.Previous, desk);
        }

        if (outcome.Decision is { } id)
        {
            spent[seat.Step] = new Revision(id, outcome.Report.Returns);
        }
    }

    private async Task<FlowResult> FinishAsync(List<Check> checks)
    {
        var rejected = new List<FlowStep>();
        foreach (var (step, decision) in checks)
        {
            if (step.Accepts(decision.Value))
            {
                continue;
            }

            var count = await SpentAsync(step, decision);
            rejected.Add(new FlowStep(step.Key.Name, step.Who, FlowStepState.Decided, count, []) { Run = lifetime.Id });
        }

        CheckCancellation();
        return rejected.Count == 0 ? new(FlowState.Settled, []) : new(FlowState.Rejected, rejected);
    }

    private Task<int> SpentAsync(CasePlan.Step step, Fact decision) =>
        spent.TryGetValue(step, out var last) && last.Id == decision.Id
            ? Task.FromResult(last.Count) : history.SpentAsync(step, decision);

    private static ISpecialist Resolve(CasePlan.Step step, IServiceProvider services) =>
        step.CreateSpecialist(services) ?? services.GetKeyedService<ISpecialist>(step.Who)
        ?? throw new InvalidOperationException($"No specialist '{step.Who}' for '{step.Key.Name}'.");

    private void CheckCancellation()
    {
        lifetime.Check();
        scope.Token.ThrowIfCancellationRequested();
    }

    private sealed class NextRow
    {
        internal List<Seat> Seats { get; } = [];

        internal List<Check> Checks { get; } = [];

        internal bool IsBefore(CasePlan.Step step) => Seats.Count > 0 && Seats[0].Step.Row != step.Row;

        internal FlowResult Stop()
        {
            var state = Seats.Any(seat => seat.Exhausted) ? FlowState.ReturnsSpent : FlowState.Waiting;
            return new FlowResult(state, Seats.Select(seat => seat.Stopped).ToArray());
        }
    }

    private sealed record Revision(Guid Id, int Count);

    private sealed record Pending(Guid? Id, Desk Desk)
    {
        internal bool Changed(Fact? decision) => Id != decision?.Id || Desk.Token.IsCancellationRequested;
    }

    private sealed record Check(CasePlan.Step Step, Fact Decision);

    private sealed record SeatOutcome(Seat Seat, FlowStep Report, Guid? Decision = null, Desk? WaitingDesk = null);

    private sealed record Seat(Guid RunId, CasePlan.Step Step, Guid? Previous, int Spent, bool IsReturn, string[] Because)
    {
        internal bool Exhausted => IsReturn && Spent >= Step.Limit;

        internal FlowStep Stopped => Report(Exhausted ? FlowStepState.Decided : FlowStepState.Waiting);

        internal FlowStep Report(FlowStepState state) =>
            new(Step.Key.Name, Step.Who, state, Spent, Because)
            {
                Run = RunId
            };
    }
}
