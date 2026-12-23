using FocusBatyr;

namespace FlowBatyr;

/// <summary>Seats specialists for missing or outdated decisions.</summary>
public sealed class Flow(IServiceProvider services)
{
    /// <summary>Runs until no more work can proceed. Checks required values before settlement.</summary>
    /// <remarks>The caller must run only one plan at a time on a scope.</remarks>
    public async Task<FlowResult> RunAsync(
        CasePlan plan,
        Scope scope,
        IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        scope.Token.ThrowIfCancellationRequested();
        return await new Run(plan, scope, progress, ct, services).ExecuteAsync();
    }

    /// <summary>Keeps decisions current until the caller or the scope cancels.</summary>
    /// <remarks>Use one runner per scope. Scope cancellation ends the watch normally.</remarks>
    public async Task KeepAsync(
        CasePlan plan,
        Scope scope,
        IProgress<FlowStep>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (scope.Token.IsCancellationRequested)
        {
            return;
        }

        var run = new Run(plan, scope, progress, ct, services);
        var observer = Guid.NewGuid().ToString(); // Focus ignores writes from a desk's own author.
        var names = plan.Steps.Select(s => s.Who).Distinct().ToArray();
        FactKey[] keys = [.. plan.ConditionKeys, .. plan.Steps.Select(s => s.Key)];
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                scope.Token.ThrowIfCancellationRequested();
                var desks = await ObserveAsync(scope, names, observer, keys);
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
