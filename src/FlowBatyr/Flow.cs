using FocusBatyr;

namespace FlowBatyr;

/// <summary>Calls specialists at individual desks and executes explicit plans.</summary>
public sealed class Flow(IServiceProvider services, IFlowJournal? journal = null)
{
    /// <summary>Builds a plan from a definition with text or option facts.</summary>
    public static PreparedFlow Build(FlowDefinition definition, params Type[] floors) =>
        Build(definition, [], floors);

    /// <summary>Builds a plan with typed keys for facts that declare fields.</summary>
    public static PreparedFlow Build(FlowDefinition definition, IReadOnlyList<FactKey> bindings, params Type[] floors)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new Compiler(floors, bindings).Build(definition);
    }

    /// <summary>Calls a keyed specialist once without running a plan.</summary>
    public Task<Call> CallAsync(Scope turn, string who, CancellationToken ct = default) =>
        CallAsync(turn, new CasePlan(), who, ct);

    /// <summary>Calls just one specialist using the given plan's bindings.</summary>
    public Task<Call> CallAsync(Scope turn, CasePlan plan, string who, CancellationToken ct = default) =>
        InvokeAsync(turn, plan, who, null, [], ct);

    /// <summary>Runs the groups in order, including child flows, and evaluates the final answer, if requested.</summary>
    public Task<FlowResult> RunAsync(Scope turn, CasePlan plan, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested || turn.Token.IsCancellationRequested)
        {
            return Task.FromResult(new FlowResult(Guid.NewGuid(), FlowState.Canceled, null, null));
        }

        return new Run(this, turn, plan.Prepare(turn, services), ct).ExecuteAsync();
    }

    internal async Task<Call> InvokeAsync(
        Scope turn,
        CasePlan plan,
        string who,
        Guid? runId,
        IReadOnlyList<string> path,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(who);
        plan.RequireSpecialist(who);
        if (ct.IsCancellationRequested || turn.Token.IsCancellationRequested)
        {
            var error = new OperationCanceledException(ct.IsCancellationRequested ? ct : turn.Token);
            return new Call(Guid.Empty, who, CallState.Canceled, [], [], error, runId) { FlowPath = path };
        }

        var desk = turn.Desk(who);
        Call call;
        try
        {
            using var registration = ct.Register(desk.Cancel);
            if (journal is not null)
            {
                try
                {
                    await journal.StartedAsync(new CallStart(runId, desk.Id, desk.Who) { FlowPath = path });
                }
                catch (Exception error)
                {
                    var state = desk.Token.IsCancellationRequested ? CallState.Canceled : CallState.Failed;
                    return new Call(desk.Id, desk.Who, state, [], [], error, runId) { FlowPath = path };
                }
            }

            var decided = await DecideAsync(desk, plan);
            call = decided with
            {
                RunId = runId,
                FlowPath = path
            };
        }
        finally
        {
            desk.Cancel();
        }

        return journal is null ? call : await RecordAsync(journal, call);
    }

    private async Task<Call> DecideAsync(Desk desk, CasePlan plan)
    {
        try
        {
            desk.Token.ThrowIfCancellationRequested();
            var specialist = plan.Resolve(services, desk.Who);
            await specialist.DecideAsync(desk);
            desk.Token.ThrowIfCancellationRequested();
            return new Call(desk.Id, desk.Who, CallState.Completed, desk.Taken, desk.Written);
        }
        catch (Exception error)
        {
            var state = desk.Token.IsCancellationRequested ? CallState.Canceled : CallState.Failed;
            return new Call(desk.Id, desk.Who, state, desk.Taken, desk.Written, error);
        }
    }

    private static async Task<Call> RecordAsync(IFlowJournal journal, Call call)
    {
        try
        {
            await journal.RecordAsync(call);
            return call;
        }
        catch (Exception failure)
        {
            // The facts are already written. Throwing here would hide them from the caller.
            return call with
            {
                State = call.State == CallState.Canceled ? CallState.Canceled : CallState.Failed,
                Error = call.Error is { } error ? new AggregateException(error, failure) : failure
            };
        }
    }
}
