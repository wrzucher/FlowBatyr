using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class CallRequirements
{
    /// <summary>C1. Each `Flow.CallAsync` opens a new desk and records its distinct inputs and all successful writes, including withdrawals.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_consultant_can_take_a_request_and_write_several_decisions()
    {
        // Arrange
        using var services = Services().With(Writer, async desk =>
        {
            await desk.GetAsync<Request>();
            await desk.GetAsync<Request>();
            await desk.PutAsync(new Answer("Available"));
            await desk.PutAsync<Answer>(null);
        }).BuildServiceProvider();
        var turn = services.Open();
        var request = await turn.Desk(Customer).PutAsync(new Request("In stock?"));

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        Assert.Equal(request.Ref, Assert.Single(call.Taken));
        Assert.Equal(2, call.Written.Count);
        Assert.Equal(request.Ref, Assert.Single(call.Written[0].BasedOn));
        Assert.Null(Assert.IsType<Fact<Answer>>(call.Written[1]).Value);
    }

    /// <summary>C2. A specialist may write nothing. A completed `Call` still has its own identity and appears in the journal.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Repeated_consultations_without_writes_are_distinct_calls()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal).With(Writer, _ => Task.CompletedTask).BuildServiceProvider();
        var plan = new CasePlan().Call(Writer).Call(Writer);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Null(result.Answer);
        var calls = journal.For(result);
        Assert.Equal(2, calls.Count);
        Assert.NotEqual(calls[0].Desk, calls[1].Desk);
        Assert.Empty(calls[0].Written);
        Assert.Empty(calls[1].Written);
    }

    /// <summary>C3. Failure after a write preserves its version and original exception in the call and stops later groups.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_failure_after_writing_keeps_the_draft_and_stops_the_plan()
    {
        // Arrange
        var error = new InvalidOperationException("Stockroom closed");
        using var services = Services().With(Writer, async desk =>
        {
            await desk.PutAsync(new Answer("Pending"));
            throw error;
        }).With(Reviewer, _ => Task.CompletedTask).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var result = await services.Runner().RunAsync(turn, new CasePlan().Call(Writer).Call(Reviewer), TestToken);

        // Assert
        Assert.Equal(FlowState.Failed, result.State);
        var call = Assert.IsType<Call>(result.StoppedAt);
        Assert.Same(error, call.Error);
        Assert.Same(await turn.GetAsync(Reply), Assert.Single(call.Written));
        Assert.Null(result.Answer);
    }

    /// <summary>C4. A missing specialist produces a failed direct call with the resolution error.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_missing_reviewer_is_a_failed_call()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();

        // Act
        var call = await services.Runner().CallAsync(services.Open(), Reviewer, TestToken);

        // Assert
        Assert.Equal(CallState.Failed, call.State);
        Assert.IsType<InvalidOperationException>(call.Error);
    }

    /// <summary>C5. Explicit cancellation reaches the desk and preserves earlier writes without admitting an answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_explicit_stop_blocks_release_of_an_already_saved_draft()
    {
        // Arrange
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        using var services = Services().With(Writer, async desk =>
        {
            await desk.PutAsync(new Answer("Draft"));
            stop.Cancel();
            await desk.PutAsync(new Answer("Late"));
        }).BuildServiceProvider();

        // Act
        var result = await services.Runner().RunAsync(services.Open(), new CasePlan().Lead(Writer, Reply), stop.Token);

        // Assert
        Assert.Equal(FlowState.Canceled, result.State);
        var call = Assert.IsType<Call>(result.StoppedAt);
        Assert.Equal(CallState.Canceled, call.State);
        Assert.Single(call.Written);
        Assert.Null(result.Answer);
    }

    /// <summary>C6. Canceling a desk or its scope stops its plan even if the specialist returns normally.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Stopping_the_desk_or_turn_ends_the_run()
    {
        // Arrange
        foreach (var stopTurn in new[] { false, true })
        {
            Scope? turn = null;
            using var services = Services().With(Writer, desk =>
            {
                if (stopTurn)
                {
                    turn!.Cancel();
                }
                else
                {
                    desk.Cancel();
                }

                return Task.CompletedTask;
            }).With(Reviewer, _ => Task.CompletedTask).BuildServiceProvider();
            turn = services.Open();

            // Act
            var result = await services.Runner().RunAsync(turn, new CasePlan().Call(Writer).Call(Reviewer), TestToken);

            // Assert
            Assert.Equal(FlowState.Canceled, result.State);
            Assert.Equal(CallState.Canceled, Assert.IsType<Call>(result.StoppedAt).State);
        }
    }

    /// <summary>C7. An unrelated cancellation exception is a failed call when the desk is still active.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_stockroom_timeout_is_a_failure()
    {
        // Arrange
        var error = new OperationCanceledException("Stockroom timeout");
        using var services = Services().With(Writer, _ => throw error).BuildServiceProvider();

        // Act
        var call = await services.Runner().CallAsync(services.Open(), Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Failed, call.State);
        Assert.Same(error, call.Error);
    }

    /// <summary>C8. A run canceled before it begins opens no desks and returns no answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_stopped_plan_opens_no_desks()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal).BuildServiceProvider();
        var turn = services.Open();
        turn.Cancel();

        // Act
        var result = await services.Runner().RunAsync(turn, new CasePlan().Lead(Writer, Reply), TestToken);

        // Assert
        Assert.Equal(FlowState.Canceled, result.State);
        Assert.Empty(journal.Starts);
        Assert.Empty(journal.Calls);
        Assert.Null(result.StoppedAt);
        Assert.Null(result.Answer);
    }

    /// <summary>C9. An optional `IFlowJournal` receives the start of each opened desk and its successful, failed or canceled call with the same desk ID as the caller. A call that opened no desk is not journaled.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_optional_journal_receives_every_outcome()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, _ => Task.CompletedTask)
            .With(Reviewer, desk =>
            {
                desk.Cancel();
                return Task.CompletedTask;
            }).BuildServiceProvider();
        var turn = services.Open();
        var flow = services.Runner();

        // Act
        var success = await flow.CallAsync(turn, Writer, TestToken);
        var failure = await flow.CallAsync(turn, "unknown", TestToken);
        var stopped = await flow.CallAsync(turn, Reviewer, TestToken);

        // Assert
        Assert.Equal([success, failure, stopped], journal.Calls);
        Assert.Equal(journal.Starts.Select(s => s.Desk), journal.Calls.Select(c => c.Desk));
        Assert.All(journal.Starts, start => Assert.Null(start.RunId));
        Assert.All(journal.Calls, call => Assert.Null(call.RunId));
        Assert.Equal(CallState.Completed, success.State);
        Assert.Equal(CallState.Failed, failure.State);
        Assert.Equal(CallState.Canceled, stopped.State);
    }

    /// <summary>C11. A direct call canceled before starting returns a canceled result with an empty desk ID and leaves imports open.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_preempted_consultation_leaves_the_turn_open_for_imports()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal).BuildServiceProvider();
        var turn = services.Open();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        stop.Cancel();
        var input = Fact<Request>.Restore(
            new FactRef(Guid.NewGuid(), nameof(Request)),
            new Request("Van"),
            Customer,
            DateTimeOffset.UtcNow,
            []);

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, stop.Token);
        turn.Import(input);

        // Assert
        Assert.Equal(CallState.Canceled, call.State);
        Assert.Equal(Guid.Empty, call.Desk);
        Assert.Empty(journal.Starts);
        Assert.Empty(journal.Calls);
        Assert.Empty(call.Taken);
        Assert.Empty(call.Written);
        Assert.Same(input, await turn.GetAsync<Request>());
    }
}
