using FocusBatyr;

namespace FlowBatyr;

/// <summary>Seats specialists for missing or outdated decisions.</summary>
public sealed class Flow(IServiceProvider services)
{
    /// <summary>Runs until no more work can proceed. Checks required values before settlement.</summary>
    /// <remarks>A newer run on this scope cancels this call. A save already in progress may still finish.</remarks>
    public async Task<FlowResult> RunAsync(
        CasePlan plan,
        Scope scope,
        IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        using var lifetime = await RunLifetime.StartAsync(scope, ct);
        var run = new Run(plan, scope, progress, lifetime, services);
        var result = await run.ExecuteAsync();
        await lifetime.ConfirmAsync(scope);
        return result;
    }

    /// <summary>Keeps decisions current until the caller or the scope cancels.</summary>
    /// <remarks>A newer run cancels the watch. Scope cancellation ends it normally.</remarks>
    public async Task KeepAsync(
        CasePlan plan,
        Scope scope,
        IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        try
        {
            using var lifetime = await RunLifetime.StartAsync(scope, ct);
            var run = new Run(plan, scope, progress, lifetime, services);
            var observer = Guid.NewGuid().ToString();
            var names = plan.Steps.Select(step => step.Who).Distinct().ToArray();
            FactKey[] keys = [.. plan.ConditionKeys, .. plan.Steps.Select(step => step.Key)];

            while (true)
            {
                lifetime.Check();
                var desks = await ObserveAsync(scope, names, observer, keys);
                var result = await run.ExecuteAsync();
                using var wake = CancellationTokenSource.CreateLinkedTokenSource(
                    [lifetime.Token, scope.Token, .. desks.Select(d => d.Token), .. run.WaitingTokens(result)]);
                await Task.Delay(Timeout.Infinite, wake.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                GC.KeepAlive(desks); // Focus holds weak references to desks.
            }
        }
        catch (OperationCanceledException) when (scope.Token.IsCancellationRequested && !ct.IsCancellationRequested)
        {
        }
    }

    private static async Task<Desk[]> ObserveAsync(Scope scope, string[] names, string observer, FactKey[] keys)
    {
        var desks = names.Select(who => scope.Desk(who)).Append(scope.Desk(observer, keys)).ToArray();

        // Take empty slots too. A first null decision must wake the plan.
        foreach (var desk in desks)
        {
            await desk.GetAllAsync();
        }

        return desks;
    }
}
