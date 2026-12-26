namespace FlowBatyr;

/// <summary>Receives every specialist call that opens a desk, both direct and planned.</summary>
/// <remarks>Calls of a parallel group arrive concurrently.</remarks>
public interface IFlowJournal
{
    /// <summary>Records the call before the specialist is invoked. A failure prevents the invocation and skips RecordAsync.</summary>
    Task StartedAsync(CallStart start) => Task.CompletedTask;

    /// <summary>Records the outcome when the call ends, including failure and cancellation.</summary>
    Task RecordAsync(Call call);
}

/// <summary>An opened desk. The desk ID links it to the finished call. The run ID is null for a direct call.</summary>
public sealed record CallStart(Guid? RunId, Guid Desk, string Who)
{
    /// <summary>Names of the enclosing child flows, outermost first. Empty for the main plan and direct calls.</summary>
    public IReadOnlyList<string> FlowPath { get; init; } = [];
}
