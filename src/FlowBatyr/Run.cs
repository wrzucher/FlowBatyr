using FocusBatyr;

namespace FlowBatyr;

/// <summary>Moves every plan of one run from a single loop. Only specialists work outside it.</summary>
internal sealed class Run(Flow flow, Scope turn, CasePlan plan, CancellationToken ct)
{
    private readonly Guid id = Guid.NewGuid();
    private readonly Queue<Branch> ready = new();
    private readonly List<Task<Arrival>> working = [];

    internal async Task<FlowResult> ExecuteAsync()
    {
        var main = new Branch(plan, turn, [], null, ct);
        ready.Enqueue(main);
        while (main.Result is null)
        {
            if (ready.TryDequeue(out var branch))
            {
                Move(branch);
            }
            else
            {
                var arrival = await NextArrivalAsync();
                Deliver(arrival.Seat, Outcome.Of(arrival.Call));
            }
        }

        return new FlowResult(id, main.Result.State, main.Result.Answer, main.Result.StoppedAt);
    }

    private void Move(Branch branch)
    {
        var seats = branch.Advance();
        var parallel = seats.Count > 1 || working.Count > 0 || ready.Count > 0;
        foreach (var seat in seats)
        {
            Fill(seat, parallel);
        }

        if (branch is { Result: { } result, Parent: { } parent })
        {
            Deliver(parent, result);
        }
    }

    private void Fill(Seat seat, bool parallel)
    {
        var branch = seat.Branch;
        if (branch.Plan.FlowOf(seat.Who) is { } child)
        {
            ready.Enqueue(new Branch(child.Plan, child.Scope, branch.Path.Add(seat.Who), seat, ct));
            return;
        }

        // A synchronous specialist must not stop the loop or its peers.
        working.Add(parallel ? Task.Run(() => CallAsync(seat)) : CallAsync(seat));
    }

    private void Deliver(Seat seat, Outcome outcome)
    {
        if (seat.Branch.Accept(seat, outcome))
        {
            ready.Enqueue(seat.Branch);
        }
    }

    private async Task<Arrival> CallAsync(Seat seat)
    {
        var branch = seat.Branch;
        return new Arrival(seat, await flow.InvokeAsync(branch.Scope, branch.Plan, seat.Who, id, branch.Path, ct));
    }

    private async Task<Arrival> NextArrivalAsync()
    {
        var finished = working.Count == 1 ? working[0] : await Task.WhenAny(working);
        if (working.Count > 1 && finished.IsFaulted)
        {
            // Let the other desks close before the error leaves the run.
            await Task.WhenAll(working);
        }

        working.Remove(finished);
        return await finished;
    }

    private sealed record Arrival(Seat Seat, Call Call);
}
