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
}
