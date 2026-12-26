using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class FlowJournalRequirements
{
    /// <summary>C12. Journal records of a plan carry the run ID of its `FlowResult`. A direct call has no run ID.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Repeated_runs_and_a_direct_call_have_distinguishable_journal_entries()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, _ => Task.CompletedTask).BuildServiceProvider();
        var plan = new CasePlan().Call(Writer).Call(Writer);
        var turn = services.Open();
        var flow = services.Runner();

        // Act
        var first = await flow.RunAsync(turn, plan, TestToken);
        var direct = await flow.CallAsync(turn, Writer, TestToken);
        var last = await flow.RunAsync(turn, plan, TestToken);

        // Assert
        Assert.Null(first.StoppedAt);
        Assert.NotEqual(Guid.Empty, first.RunId);
        Assert.NotEqual(first.RunId, last.RunId);
        Assert.Null(direct.RunId);
        Guid?[] expected = [first.RunId, first.RunId, null, last.RunId, last.RunId];
        Assert.Equal(expected, journal.Starts.Select(start => start.RunId));
        Assert.Equal(expected, journal.Calls.Select(call => call.RunId));
        Assert.Equal(journal.Starts.Select(s => s.Desk), journal.Calls.Select(c => c.Desk));
    }

    /// <summary>C13. If `IFlowJournal.StartedAsync` fails, the specialist is not invoked. The call reports the error and stays canceled if the desk was canceled.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Requirement<IFlowJournal>(nameof(IFlowJournal.StartedAsync))]
    public async Task A_start_failure_prevents_work(bool cancel)
    {
        // Arrange
        var error = new InvalidOperationException("Cannot record the start");
        var called = false;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var journal = new RefuseStart(error, cancel ? stop : null);
        using var services = Services().AddSingleton<IFlowJournal>(journal)
            .With(Writer, _ =>
            {
                called = true;
                return Task.CompletedTask;
            }).BuildServiceProvider();

        // Act
        var call = await services.Runner().CallAsync(services.Open(), Writer, stop.Token);

        // Assert
        Assert.False(called);
        Assert.False(journal.Recorded);
        Assert.Equal(cancel ? CallState.Canceled : CallState.Failed, call.State);
        Assert.Same(error, call.Error);
        Assert.Empty(call.Written);
    }

    /// <summary>C14. If `IFlowJournal.RecordAsync` fails, the call keeps its written versions and both errors, and its plan releases no answer. A canceled call stays canceled.</summary>
    [Theory]
    [InlineData(CallState.Completed)]
    [InlineData(CallState.Failed)]
    [InlineData(CallState.Canceled)]
    [Requirement<IFlowJournal>(nameof(IFlowJournal.RecordAsync))]
    public async Task An_unrecorded_draft_is_preserved_but_never_released(CallState outcome)
    {
        // Arrange
        var failure = new InvalidOperationException("Cannot record the outcome");
        var original = new InvalidOperationException("Draft is incomplete");
        using var services = Services().WithJournal(out _, _ => throw failure)
            .With(Writer, async desk =>
            {
                await desk.PutAsync(new Answer("Draft"));
                if (outcome == CallState.Canceled)
                {
                    desk.Cancel();
                }
                else if (outcome == CallState.Failed)
                {
                    throw original;
                }
            }).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var result = await services.Runner().RunAsync(turn, new CasePlan().Lead(Writer, Reply), TestToken);

        // Assert
        Assert.Null(result.Answer);
        Assert.Equal(outcome == CallState.Canceled ? FlowState.Canceled : FlowState.Failed, result.State);
        var call = Assert.IsType<Call>(result.StoppedAt);
        Assert.Same(await turn.GetAsync(Reply), Assert.Single(call.Written));
        AssertErrors(outcome, call, failure, original);
    }

    /// <summary>P10. `FlowResult.StoppedAt` is the failed or canceled call, the lead without a usable answer or the reviewer without an approval. In a group it is the first call in plan order that matches the final state. It is null for a settled run and for cancellation between calls.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_first_failed_role_in_plan_order_is_available_without_a_journal()
    {
        // Arrange
        var error = new InvalidOperationException("Missing stock");
        using var services = Services().With(Writer, _ => throw error)
            .With(Reviewer, _ => throw new InvalidOperationException()).BuildServiceProvider();
        var plan = new CasePlan().Together(Writer, Reviewer);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        var failed = Assert.IsType<Call>(result.StoppedAt);
        Assert.Equal(Writer, failed.Who);
        Assert.Same(error, failed.Error);
        Assert.Equal(result.RunId, failed.RunId);
        Assert.Null(result.Answer);
    }

    /// <summary>P10. `FlowResult.StoppedAt` is the failed or canceled call, the lead without a usable answer or the reviewer without an approval. In a group it is the first call in plan order that matches the final state. It is null for a settled run and for cancellation between calls.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_canceled_group_identifies_the_canceled_desk_even_when_a_peer_failed()
    {
        // Arrange
        using var services = Services().With(Writer, _ => throw new InvalidOperationException())
            .With(Reviewer, desk =>
            {
                desk.Cancel();
                return Task.CompletedTask;
            }).BuildServiceProvider();
        var plan = new CasePlan().Together(Writer, Reviewer);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.Equal(FlowState.Canceled, result.State);
        var stopped = Assert.IsType<Call>(result.StoppedAt);
        Assert.Equal(Reviewer, stopped.Who);
        Assert.Equal(CallState.Canceled, stopped.State);
    }

    private static void AssertErrors(CallState outcome, Call call, Exception failure, Exception original)
    {
        if (outcome == CallState.Completed)
        {
            Assert.Same(failure, call.Error);
            return;
        }

        var errors = Assert.IsType<AggregateException>(call.Error).InnerExceptions;
        Assert.Equal(2, errors.Count);
        Assert.Same(failure, errors[1]);
        if (outcome == CallState.Failed)
        {
            Assert.Same(original, errors[0]);
        }
        else
        {
            Assert.IsAssignableFrom<OperationCanceledException>(errors[0]);
        }
    }

    private sealed class RefuseStart(Exception error, CancellationTokenSource? stop) : IFlowJournal
    {
        internal bool Recorded
        {
            get; private set;
        }

        public Task StartedAsync(CallStart start)
        {
            stop?.Cancel();
            return Task.FromException(error);
        }

        public Task RecordAsync(Call call)
        {
            Recorded = true;
            return Task.CompletedTask;
        }
    }
}
