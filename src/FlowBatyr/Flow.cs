using FocusBatyr;

namespace FlowBatyr;

/// <summary>Calls specialists at individual desks and executes explicit plans.</summary>
public sealed class Flow(IServiceProvider services, IProgress<Call>? progress = null)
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
    public async Task<Call> CallAsync(Scope turn, CasePlan plan, string who, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(who);
        if (ct.IsCancellationRequested || turn.Token.IsCancellationRequested)
        {
            var error = new OperationCanceledException(ct.IsCancellationRequested ? ct : turn.Token);
            return Report(new Call(Guid.Empty, who, CallState.Canceled, [], [], error));
        }

        var desk = turn.Desk(who);
        Call call;
        try
        {
            using var registration = ct.Register(desk.Cancel);
            call = await InvokeAsync(desk, plan);
        }
        finally
        {
            desk.Cancel();
        }

        return Report(call);
    }

    private Call Report(Call call)
    {
        progress?.Report(call);
        return call;
    }

    /// <summary>Runs the groups in order and evaluates the final answer, if requested.</summary>
    public Task<FlowResult> RunAsync(Scope turn, CasePlan plan, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested || turn.Token.IsCancellationRequested)
        {
            return Task.FromResult(new FlowResult(FlowState.Canceled, [], null));
        }

        return new Run(this, turn, plan.Prepare(turn, services), ct).ExecuteAsync();
    }

    private async Task<Call> InvokeAsync(Desk desk, CasePlan plan)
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
}
