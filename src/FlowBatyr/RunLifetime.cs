using FocusBatyr;

namespace FlowBatyr;

/// <summary>Marks the latest run on a scope. The fact version ID identifies that run.</summary>
public sealed record FlowRun;

internal sealed class RunLifetime(Guid id, Desk observer, CancellationToken caller) : IDisposable
{
    private readonly CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(caller, observer.Token);

    internal Guid Id => id;

    internal CancellationToken Token => stop.Token;

    internal static async Task<RunLifetime> StartAsync(Scope scope, CancellationToken caller)
    {
        caller.ThrowIfCancellationRequested();
        scope.Token.ThrowIfCancellationRequested();

        var writer = scope.Desk(nameof(FlowRun), typeof(FlowRun));
        using var registration = caller.Register(writer.Cancel);
        var marker = await writer.PutAsync(new FlowRun());

        // Focus ignores a desk's own writes. Keep this dependency off every business decision.
        var observer = scope.Desk("FlowRun.Observer", typeof(FlowRun));
        var current = await observer.GetAsync<FlowRun>();
        caller.ThrowIfCancellationRequested();
        observer.Token.ThrowIfCancellationRequested();
        RequireOwner(marker.Id, current);

        return new RunLifetime(marker.Id, observer, caller);
    }

    internal void Check()
    {
        caller.ThrowIfCancellationRequested();
        Token.ThrowIfCancellationRequested();
    }

    internal async Task ConfirmAsync(Scope scope)
    {
        // A new marker can already be readable while the store is still completing its save.
        var current = await scope.GetAsync<FlowRun>();
        Check();
        RequireOwner(Id, current);
    }

    private static void RequireOwner(Guid expected, Fact<FlowRun>? current)
    {
        if (current?.Id != expected)
        {
            throw new OperationCanceledException();
        }
    }

    public void Dispose()
    {
        stop.Dispose();
        GC.KeepAlive(observer); // Focus holds only a weak reference to a desk.
    }
}
