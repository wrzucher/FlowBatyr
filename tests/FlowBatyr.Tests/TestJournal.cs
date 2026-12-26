using System.Collections.Concurrent;

namespace FlowBatyr.Tests;

internal sealed class TestJournal(Action<Call>? recorded = null) : IFlowJournal
{
    internal ConcurrentQueue<CallStart> Starts { get; } = new();

    internal ConcurrentQueue<Call> Calls { get; } = new();

    internal IReadOnlyList<Call> For(FlowResult result) =>
        Calls.Where(call => call.RunId == result.RunId).ToArray();

    public Task StartedAsync(CallStart start)
    {
        Starts.Enqueue(start);
        return Task.CompletedTask;
    }

    public Task RecordAsync(Call call)
    {
        Calls.Enqueue(call);
        recorded?.Invoke(call);
        return Task.CompletedTask;
    }
}
