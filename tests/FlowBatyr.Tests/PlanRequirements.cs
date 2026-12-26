using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class PlanRequirements
{
    /// <summary>P1. A plan calls each listed specialist in order, including repeats, without inferring extra calls from changed inputs.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Only_the_explicit_calls_run()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, async desk =>
            {
                var request = await desk.GetAsync<Request>();
                await desk.PutAsync(new Answer(request?.Value?.Text ?? "Waiting"));
            })
            .With(Customer, desk => desk.PutAsync(new Request("Van")))
            .BuildServiceProvider();
        var plan = new CasePlan().Call(Writer).Call(Customer).Call(Writer);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        var calls = journal.For(result);
        Assert.Equal([Writer, Customer, Writer], calls.Select(call => call.Who));
        var request = Assert.Single(calls[1].Written);
        Assert.Equal(request.Ref, Assert.Single(calls[2].Taken));
    }

    /// <summary>P2. `CasePlan.Together` runs specialists concurrently and waits for every result. Each call is journaled when it finishes, without waiting for its peers.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Together))]
    public async Task The_lead_waits_for_both_desks()
    {
        // Arrange
        var started = Signal();
        var done = Signal();
        using var services = Services().WithJournal(out var journal, call =>
        {
            if (call.Who == "finance")
            {
                done.SetResult();
            }
        })
            .With("stock", async desk =>
            {
                started.SetResult();
                await Reached(done.Task);
                await desk.PutAsync(new Request("Van"));
            })
            .With("finance", async desk =>
            {
                await Reached(started.Task);
                await desk.PutAsync(new Remark("Lease"));
            })
            .With(Writer, async desk =>
            {
                await desk.GetAsync<Request>();
                await desk.GetAsync<Remark>();
                await desk.PutAsync(new Answer("Lease a van"));
            }).BuildServiceProvider();
        var plan = new CasePlan().Together("stock", "finance").Lead(Writer, Reply);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(["finance", "stock", Writer], journal.For(result).Select(call => call.Who));
        Assert.Equal(2, result.Answer!.BasedOn.Count);
    }

    /// <summary>P3. Failure in a group retains completed peers and prevents the next group from starting.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_failed_group_keeps_peer_outputs_and_stops()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With("stock", desk => desk.PutAsync(new Request("Van")))
            .With("finance", _ => throw new InvalidOperationException())
            .With(Writer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var plan = new CasePlan().Together("stock", "finance").Call(Writer);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.Equal(FlowState.Failed, result.State);
        var calls = journal.For(result);
        Assert.Equal(2, calls.Count);
        Assert.Single(calls.Single(c => c.Who == "stock").Written);
        var failed = calls.Single(c => c.Who == "finance");
        Assert.Equal(CallState.Failed, failed.State);
        Assert.Same(failed, result.StoppedAt);
    }

    /// <summary>P4. Plans reject empty groups, blank roles, nonpositive attempt limits and work after a lead.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Lead))]
    public void A_lead_is_final_and_requires_a_positive_limit()
    {
        // Arrange
        var plan = new CasePlan();

        // Act
        var empty = Record.Exception(() => plan.Together());
        var blank = Record.Exception(() => plan.Call(" "));
        var limit = Record.Exception(() => plan.Lead(Writer, Reply, Reviewer, 0));
        plan.Lead(Writer, Reply);

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(empty);
        Assert.IsType<ArgumentException>(blank);
        Assert.IsType<ArgumentOutOfRangeException>(limit);
        Assert.Throws<InvalidOperationException>(() => plan.Call(Writer));
        Assert.Throws<InvalidOperationException>(() => plan.Lead(Writer, Reply));
    }

    /// <summary>P5. Calling a named specialist with a plan invokes only that role, without executing the plan.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_manual_revision_can_go_directly_to_the_reviewer()
    {
        // Arrange
        using var services = Services().With(Reviewer, async desk =>
        {
            await desk.GetAsync(Reply);
            await desk.PutAsync(new Review(true));
        }).BuildServiceProvider();
        var plan = new CasePlan().Call("stock").Lead(Writer, Reply, Reviewer, 2);
        var turn = services.Open();
        var edit = await turn.Desk(Writer).PutAsync(Reply, new Answer("Edited"));

        // Act
        var call = await services.Runner().CallAsync(turn, plan, Reviewer, TestToken);

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        Assert.Equal(Reviewer, call.Who);
        Assert.Equal(edit.Ref, Assert.Single(Assert.Single(call.Written).BasedOn));
    }

    /// <summary>P9. A parallel group cannot include the same role twice and a lead cannot review its own draft. Sequential calls may repeat a role.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Together))]
    public void A_role_cannot_fill_two_seats_at_once_or_approve_itself()
    {
        // Arrange
        var plan = new CasePlan().Call(Writer).Call(Writer);

        // Act
        var duplicate = Record.Exception(() => plan.Together(Writer, Writer));
        var selfReview = Record.Exception(() => plan.Lead(Writer, Reply, Writer, 2));

        // Assert
        Assert.IsType<ArgumentException>(duplicate);
        Assert.IsType<ArgumentException>(selfReview);
    }
}
