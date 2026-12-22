using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class RowRequirements
{
    /// <summary>P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task Row_conditions_and_return_limits_apply_to_each_employee_independently()
    {
        // Sales and service share a gate. The manager also checks the topic before review.
        var ct = TestContext.Current.CancellationToken;
        var checks = 0;
        var drafts = 0;
        var inspections = 0;
        using var services = Services().With(Writer, async desk =>
        {
            drafts++;
            await DraftAsync(desk);
        }).With("mechanic", async desk =>
        {
            await desk.GetAsync(WarrantyNote);
            await desk.PutAsync(new Inspection(++inspections));
        }).With(Reviewer, async desk =>
        {
            await desk.GetAsync<Answer>();
            Assert.True(++checks <= 2);
            await desk.PutAsync(new Remark($"Offer {checks}"));
            if (checks == 2) await desk.PutAsync(WarrantyNote, "Check brakes");
            await desk.PutAsync(new Verdict(false));
        }).BuildServiceProvider();
        var turn = services.Open();
        var manager = turn.Desk(Reviewer);
        var plan = new CasePlan()
            .Decide(Topic, Reviewer, _ => new Specialist(d => d.PutAsync(Topic, "sale")))
            .AtOnce(row => row.Decide<Answer>(Writer).Decide<Inspection>("mechanic"))
            .When(Topic, t => t == "sale").When<Escalation>(e => !e.Needed).Returns(1)
            .Decide<Verdict>(Reviewer).When(Topic, t => t == "sale").When<Escalation>(e => !e.Needed);

        // Neither a missing clearance nor a different topic opens the row.
        var flow = services.Runner();
        await flow.RunAsync(plan, turn, ct: ct);
        await manager.PutAsync(Topic, "repair");
        await manager.PutAsync(new Escalation(false));
        await flow.RunAsync(plan, turn, ct: ct);
        Assert.Equal((0, 0), (drafts, inspections));
        await manager.PutAsync(Topic, "sale");
        var result = await flow.RunAsync(plan, turn, ct: ct);

        // Sales has spent its return. Service still gets its first correction.
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(Writer, Assert.Single(result.StoppedAt).Who);
        Assert.Equal((2, 2), (drafts, inspections));
    }

    /// <summary>A1. `CasePlan.AtOnce` seats the unsettled steps of its row together, and the next row starts after all of them have finished.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.AtOnce))]
    public async Task Both_desks_start_together_and_review_waits_for_the_last_one()
    {
        // Keep sales busy while the mechanic finishes.
        var sales = Signal();
        var release = Signal();
        var inspected = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            sales.SetResult();
            await release.Task;
            await DraftAsync(desk);
        }).With("mechanic", async desk =>
        {
            await sales.Task;
            await desk.PutAsync(new Inspection(1));
            inspected.SetResult();
        }).With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().AtOnce(row => row.Decide<Answer>(Writer).Decide<Inspection>("mechanic"))
            .Decide<Verdict>(Reviewer);

        // Inspection alone cannot release the next row.
        var run = services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);
        await Reached(inspected.Task);
        Assert.Null(await turn.GetAsync<Verdict>());
        release.SetResult();

        // The supervisor now has both decisions.
        Assert.True((await run).Settled);
        Assert.NotNull(await turn.GetAsync<Inspection>());
        Assert.NotNull(await turn.GetAsync<Verdict>());
    }

    /// <summary>A2. After one specialist of an `AtOnce` row fails, `Flow.RunAsync` lets the others finish, keeps their decisions, and throws the failure.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_failed_quote_reaches_the_caller_only_after_the_inspection_is_saved()
    {
        // The warehouse fails while the mechanic is still working.
        var started = Signal();
        var release = Signal();
        var failure = new InvalidOperationException("No quote");
        using var services = Services().With(Writer, _ => throw failure)
            .With("mechanic", async desk =>
            {
                started.SetResult();
                await release.Task;
                await desk.PutAsync(new Inspection(1));
            }).AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().AtOnce(row => row.Decide<Answer>(Writer).Decide<Inspection>("mechanic"))
            .Decide<Verdict>(Reviewer);

        // Let the mechanic finish after the failure.
        var run = services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);
        await Reached(started.Task);
        Assert.False(run.IsCompleted);
        release.SetResult();

        // The original problem and the successful inspection both survive.
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => run));
        Assert.Equal(1, (await turn.GetAsync<Inspection>())!.Value!.Number);
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    private sealed record Inspection(int Number);
}
