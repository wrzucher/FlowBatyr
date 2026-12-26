using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class NestedPlanRequirements
{
    /// <summary>P11. `CasePlan.WithFlow` returns a copy in which a named role runs a child plan at its own scope. The original plan stays unchanged, and later edits of either plan do not reach the copy. A role already bound to a model or a flow is rejected.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.WithFlow))]
    public async Task Binding_a_child_takes_a_snapshot_of_both_plans_and_keeps_its_writes_local()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With("sales", _ => Task.CompletedTask)
            .With(Writer, desk => desk.PutAsync(new Answer("Van")))
            .With(Customer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var parent = new CasePlan().Call("sales");
        var child = new CasePlan().Call(Writer);

        // Act
        var bound = parent.WithFlow("sales", turn, child);
        parent.Call(Customer);
        child.Call(Customer);
        var first = await services.Runner().RunAsync(showroom, bound, TestToken);
        var second = await services.Runner().RunAsync(showroom, parent, TestToken);

        // Assert
        Assert.True(first.Settled);
        Assert.True(second.Settled);
        var call = Assert.Single(journal.For(first));
        Assert.Equal(Writer, call.Who);
        Assert.Same(Assert.Single(call.Written), await turn.GetAsync(Reply));
        Assert.Null(await showroom.GetAsync(Reply));
        Assert.Equal(["sales", Customer], journal.For(second).Select(item => item.Who));
    }

    /// <summary>P11. `CasePlan.WithFlow` returns a copy in which a named role runs a child plan at its own scope. The original plan stays unchanged, and later edits of either plan do not reach the copy. A role already bound to a model or a flow is rejected.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.WithFlow))]
    public void A_flow_cannot_replace_an_existing_binding()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var child = new CasePlan().Call(Writer);
        var bound = new CasePlan().Call("sales").WithFlow("sales", turn, child);
        var model = Flow.Build(new FlowDefinition
        {
            Specialists = [new SpecialistDefinition("sales", "Write an offer.")],
            Facts = [new FactDefinition("Offer") { By = "sales" }],
            Plan = [new PlanCommand { Call = "sales" }]
        }).Plan;

        // Act
        var duplicate = Record.Exception(() => bound.WithFlow("sales", turn, child));
        var conflict = Record.Exception(() => model.WithFlow("sales", turn, child));

        // Assert
        Assert.IsType<InvalidOperationException>(duplicate);
        Assert.IsType<InvalidOperationException>(conflict);
    }

    /// <summary>P12. One `Flow.RunAsync` runs child plans called alone, in a group or as a lead, at any depth. The parent continues after the child plan is settled.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Each_parent_resumes_after_its_child_has_settled()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Customer, _ => Task.CompletedTask)
            .With("stock", _ => Task.CompletedTask)
            .With(Writer, desk => desk.PutAsync(new Answer("Offer")))
            .With(Reviewer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();
        var showroom = root.Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var offer = new CasePlan().Call("stock").Lead(Writer, Reply);
        var dealer = new CasePlan().Call("sales").Call(Reviewer).WithFlow("sales", turn, offer);
        var plan = new CasePlan().Call(Customer).Call("dealer").Call(Customer).WithFlow("dealer", showroom, dealer);

        // Act
        var result = await services.Runner().RunAsync(root, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Null(result.Answer);
        Assert.Equal([Customer, "stock", Writer, Reviewer, Customer], journal.For(result).Select(call => call.Who));
    }

    /// <summary>P13. Branches of a group advance independently. A blocked specialist in one branch does not hold back the next call of another branch.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Together))]
    public async Task A_second_step_can_release_a_blocked_sibling()
    {
        // Arrange
        var blocked = Signal();
        var released = Signal();
        using var services = Services().WithJournal(out var journal, call =>
        {
            if (call.Who == "quote")
            {
                released.SetResult();
            }
        })
            .With("stock", _ =>
            {
                blocked.SetResult();
                return Reached(released.Task);
            })
            .With("rates", _ => Reached(blocked.Task))
            .With("quote", _ => Task.CompletedTask)
            .With(Writer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var plan = new CasePlan().Together("inventory", "finance").Call(Writer)
            .WithFlow("inventory", showroom.Open(new Turn("stock")), new CasePlan().Call("stock"))
            .WithFlow("finance", showroom.Open(new Turn("credit")), new CasePlan().Call("rates").Call("quote"));

        // Act
        var result = await services.Runner().RunAsync(showroom, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(["rates", "quote", "stock", Writer], journal.For(result).Select(call => call.Who));
    }

    /// <summary>P14. A child plan that does not settle stops its parent with the same state and the same `StoppedAt`. Its peers in a group finish first.</summary>
    [Theory]
    [InlineData(FlowState.Failed, Writer)]
    [InlineData(FlowState.NoAnswer, Writer)]
    [InlineData(FlowState.Unverified, Reviewer)]
    [InlineData(FlowState.Rejected, Reviewer)]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_child_stop_preserves_the_exact_call_and_waits_for_its_peer(FlowState state, string last)
    {
        // Arrange
        var stopped = Signal();
        using var services = Services().WithJournal(out var journal, call =>
        {
            if (call.Who == last)
            {
                stopped.SetResult();
            }
        })
            .With(Writer, desk => DraftAsync(desk, state))
            .With(Reviewer, desk => RejectAsync(desk, state))
            .With("stock", _ => Reached(stopped.Task))
            .With(Customer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var offer = new CasePlan().Lead(Writer, Reply, Reviewer, 1);
        var plan = new CasePlan().Together("sales", "stock").Call(Customer)
            .WithFlow("sales", showroom.Open(new Turn("sales")), offer);

        // Act
        var result = await services.Runner().RunAsync(showroom, plan, TestToken);

        // Assert
        Assert.Equal(state, result.State);
        Assert.Null(result.Answer);
        var calls = journal.For(result);
        string[] expected = last == Writer ? [Writer, "stock"] : [Writer, Reviewer, "stock"];
        Assert.Equal(expected, calls.Select(call => call.Who));
        Assert.Same(calls[^2], result.StoppedAt);
        Assert.Equal(CallState.Completed, calls[^1].State);
    }

    /// <summary>P15. Canceling a child scope cancels its plan and stops the parent as canceled.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Canceling_the_active_child_stops_both_sequences()
    {
        // Arrange
        var started = Signal();
        var resume = Signal();
        using var services = Services().WithJournal(out var journal)
            .With(Writer, _ =>
            {
                started.SetResult();
                return Reached(resume.Task);
            })
            .With(Customer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var child = new CasePlan().Call(Writer).Call(Customer);
        var plan = new CasePlan().Call("sales").Call(Customer).WithFlow("sales", turn, child);

        // Act
        var running = services.Runner().RunAsync(showroom, plan, TestToken);
        await Reached(started.Task);
        turn.Cancel();
        resume.SetResult();
        var result = await running;

        // Assert
        Assert.False(showroom.Token.IsCancellationRequested);
        Assert.Equal(FlowState.Canceled, result.State);
        var call = Assert.Single(journal.For(result));
        Assert.Equal(Writer, call.Who);
        Assert.Equal(CallState.Canceled, call.State);
        Assert.Same(call, result.StoppedAt);
    }

    /// <summary>P16. A lead that is a child plan supplies the exact version its plan admitted, even if a newer version exists. A parent reviewer checks that version and needs to see it on the parent scope.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Lead))]
    public async Task A_child_lead_returns_the_admitted_draft_after_the_slot_changes()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, desk => desk.PutAsync(new Answer("Original")))
            .With(Reviewer, async desk =>
            {
                await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(true));
                await desk.PutAsync(new Answer("Replacement"));
            })
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var child = new CasePlan().Lead(Writer, Reply, Reviewer, 1);
        var plan = new CasePlan().Lead("sales", Reply).WithFlow("sales", turn, child);

        // Act
        var result = await services.Runner().RunAsync(showroom, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Same(Assert.Single(journal.For(result)[0].Written), result.Answer);
        Assert.Equal("Replacement", (await turn.GetAsync(Reply))?.Value?.Text);
    }

    /// <summary>P16. A lead that is a child plan supplies the exact version its plan admitted, even if a newer version exists. A parent reviewer checks that version and needs to see it on the parent scope.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Lead))]
    public async Task The_parent_can_request_a_fresh_child_plan_and_approve_its_shared_answer()
    {
        // Arrange
        var drafts = 0;
        using var services = Services().WithJournal(out var journal)
            .With("stock", _ => Task.CompletedTask)
            .With(Writer, desk => desk.PutAsync(new Answer($"Offer {++drafts}")))
            .With(Reviewer, async desk =>
            {
                var draft = await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(draft?.Value?.Text == "Offer 2"));
            })
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        showroom.Declare(Reply.Name, livesOn: typeof(Showroom), seenBy: [Reviewer]);
        var child = new CasePlan().Call("stock").Lead(Writer, Reply);
        var plan = new CasePlan().Lead("sales", Reply, Reviewer, 2)
            .WithFlow("sales", showroom.Open(new Turn("sales")), child);

        // Act
        var result = await services.Runner().RunAsync(showroom, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        var calls = journal.For(result);
        Assert.Equal(["stock", Writer, Reviewer, "stock", Writer, Reviewer], calls.Select(call => call.Who));
        Assert.Same(Assert.Single(calls[4].Written), result.Answer);
        Assert.Equal(result.Answer!.Ref, Assert.Single(calls[5].Taken));
    }

    /// <summary>P16. A lead that is a child plan supplies the exact version its plan admitted, even if a newer version exists. A parent reviewer checks that version and needs to see it on the parent scope.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Lead))]
    public async Task A_parent_reviewer_cannot_approve_a_child_only_answer()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, desk => desk.PutAsync(new Answer("Offer")))
            .With(Reviewer, async desk =>
            {
                await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(true));
            })
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var child = new CasePlan().Lead(Writer, Reply);
        var plan = new CasePlan().Lead("sales", Reply, Reviewer, 2)
            .WithFlow("sales", showroom.Open(new Turn("sales")), child);

        // Act
        var result = await services.Runner().RunAsync(showroom, plan, TestToken);

        // Assert
        Assert.Equal(FlowState.Unverified, result.State);
        Assert.Null(result.Answer);
        var calls = journal.For(result);
        Assert.Equal([Writer, Reviewer], calls.Select(call => call.Who));
        Assert.Same(calls[1], result.StoppedAt);
    }

    /// <summary>P17. Before any desk opens, `Flow.RunAsync` checks the roles of the whole tree. It rejects reused child scopes, unused bindings, flows used as reviewers and child leads with a different answer key or type.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_unregistered_reviewer_two_levels_down_prevents_the_first_call()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Customer, _ => Task.CompletedTask)
            .With(Writer, desk => desk.PutAsync(new Answer("Offer")))
            .BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();
        var showroom = root.Open(new Showroom("dealer"));
        var child = new CasePlan().Lead(Writer, Reply, Reviewer, 1);
        var dealer = new CasePlan().Call("sales").WithFlow("sales", showroom.Open(new Turn("sales")), child);
        var plan = new CasePlan().Call(Customer).Call("dealer").WithFlow("dealer", showroom, dealer);

        // Act
        var error = await Record.ExceptionAsync(() => services.Runner().RunAsync(root, plan, TestToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains(Reviewer, error.Message);
        Assert.Empty(journal.Starts);
    }

    /// <summary>P17. Before any desk opens, `Flow.RunAsync` checks the roles of the whole tree. It rejects reused child scopes, unused bindings, flows used as reviewers and child leads with a different answer key or type.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Unused_flows_reviewers_and_incompatible_leads_fail_before_the_first_desk()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Customer, _ => Task.CompletedTask)
            .With(Writer, desk => desk.PutAsync(new Answer("Offer")))
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var child = new CasePlan().Call(Writer);
        var lead = new CasePlan().Call(Customer).Lead("sales", Reply);
        CasePlan[] invalid =
        [
            new CasePlan().Call("sales").WithFlow("sales", showroom, child),
            new CasePlan().Together("left", "right").WithFlow("left", turn, child).WithFlow("right", turn, child),
            new CasePlan().Call(Customer).WithFlow("sales", turn, child),
            new CasePlan().Call(Customer).Lead(Writer, Reply, Reviewer, 1).WithFlow(Reviewer, turn, child),
            lead.WithFlow("sales", turn, child),
            lead.WithFlow("sales", turn, new CasePlan().Lead(Writer, new FactKey<Answer>("Offer"))),
            lead.WithFlow("sales", turn, new CasePlan().Lead(Writer, new FactKey<string>(Reply.Name)))
        ];
        foreach (var plan in invalid)
        {
            // Act
            var error = await Record.ExceptionAsync(() => services.Runner().RunAsync(showroom, plan, TestToken));

            // Assert
            Assert.IsType<InvalidOperationException>(error);
            Assert.Empty(journal.Starts);
        }
    }

    /// <summary>P18. Journal records of child calls share the run ID and list the enclosing flow names in `FlowPath`, outermost first. A child plan opens no desk and has no record of its own.</summary>
    [FactAttribute]
    [Requirement<Call>(nameof(Call.FlowPath))]
    public async Task Only_real_desks_appear_in_the_journal_with_their_full_path_and_root_run_id()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With(Writer, _ => Task.CompletedTask).BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();
        var showroom = root.Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var dealer = new CasePlan().Call(Writer).Call("sales").WithFlow("sales", turn, new CasePlan().Call(Writer));
        var plan = new CasePlan().Call("dealer").Call(Writer).WithFlow("dealer", showroom, dealer);

        // Act
        var result = await services.Runner().RunAsync(root, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        var calls = journal.Calls.ToArray();
        Assert.Equal([Writer, Writer, Writer], calls.Select(call => call.Who));
        Assert.Equal(["dealer"], calls[0].FlowPath);
        Assert.Equal(["dealer", "sales"], calls[1].FlowPath);
        Assert.Empty(calls[2].FlowPath);
        Assert.Equal(calls.Select(call => call.Desk), journal.Starts.Select(start => start.Desk));
        Assert.All(calls, call => Assert.Equal(result.RunId, call.RunId));
        Assert.All(journal.Starts, (start, index) =>
        {
            Assert.Equal(result.RunId, start.RunId);
            Assert.Equal(calls[index].FlowPath, start.FlowPath);
        });
    }

    /// <summary>P19. `Flow.CallAsync` rejects a role bound to a child plan before opening a desk.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_direct_call_cannot_dispatch_a_flow_even_if_a_specialist_shares_its_name()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With("sales", _ => Task.CompletedTask)
            .With(Writer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var turn = showroom.Open(new Turn("sales"));
        var plan = new CasePlan().Call("sales").WithFlow("sales", turn, new CasePlan().Call(Writer));

        // Act
        var error = await Record.ExceptionAsync(() => services.Runner().CallAsync(showroom, plan, "sales", TestToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Empty(journal.Starts);
    }

    private static Task DraftAsync(Desk desk, FlowState state) => state switch
    {
        FlowState.Failed => throw new InvalidOperationException("Offer unavailable"),
        FlowState.NoAnswer => Task.CompletedTask,
        _ => desk.PutAsync(new Answer("Offer"))
    };

    private static async Task RejectAsync(Desk desk, FlowState state)
    {
        if (state == FlowState.Rejected)
        {
            await desk.GetAsync(Reply);
        }

        await desk.PutAsync(new Review(false));
    }
}
