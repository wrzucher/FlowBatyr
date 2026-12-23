using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class RowRequirements
{
    /// <summary>P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task Both_conditions_must_hold_before_sales_and_service_start()
    {
        // Arrange
        using var services = Services().AddPerson("mechanic").AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var manager = turn.Desk(Reviewer);
        var plan = SalesAndService();

        // Act
        var missingClearance = await services.Runner().RunAsync(plan, turn, ct: TestToken);
        await manager.PutAsync(Topic, "repair");
        await manager.PutAsync(new Escalation(false));
        var differentTopic = await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.True(missingClearance.Settled);
        Assert.True(differentTopic.Settled);
        Assert.Null(await turn.GetAsync<Answer>());
        Assert.Null(await turn.GetAsync<Inspection>());
    }

    /// <summary>P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task Service_can_revise_its_inspection_after_sales_spends_its_return()
    {
        // Arrange
        var team = new ReviewTeam();
        using var services = team.Staff().BuildServiceProvider();
        var turn = services.Open();
        var manager = turn.Desk(Reviewer);
        await manager.PutAsync(new Escalation(false));
        await manager.PutAsync(Topic, "sale");

        // Act
        var result = await services.Runner().RunAsync(SalesAndService(), turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(Writer, Assert.Single(result.StoppedAt).Who);
        Assert.Equal(2, team.Drafts);
        Assert.Equal(2, team.Inspections);
    }

    private sealed class ReviewTeam
    {
        internal int Drafts;
        internal int Inspections;

        internal IServiceCollection Staff()
        {
            var checks = 0;
            return Services().With(Writer, async desk =>
            {
                Drafts++;
                await DraftAsync(desk);
            }).With("mechanic", async desk =>
            {
                await desk.GetAsync(WarrantyNote);
                await desk.PutAsync(new Inspection(++Inspections));
            }).With(Reviewer, async desk =>
            {
                await desk.GetAsync<Answer>();
                Assert.True(++checks <= 2);
                await desk.PutAsync(new Remark($"Offer {checks}"));
                if (checks == 2)
                {
                    await desk.PutAsync(WarrantyNote, "Check brakes");
                }

                await desk.PutAsync(new Verdict(false));
            });
        }
    }

    private static CasePlan SalesAndService()
    {
        return new CasePlan()
            .Decide(Topic, Reviewer, _ => new Specialist(d => d.PutAsync(Topic, "sale")))
            .AtOnce(row => row.Decide<Answer>(Writer).Decide<Inspection>("mechanic"))
            .When(Topic, t => t == "sale").When<Escalation>(e => !e.Needed).Returns(1)
            .Decide<Verdict>(Reviewer).When(Topic, t => t == "sale").When<Escalation>(e => !e.Needed);
    }

    /// <summary>A1. `CasePlan.AtOnce` seats the unsettled steps of its row together, and the next row starts after all of them have finished.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.AtOnce))]
    public async Task Both_desks_start_together_and_review_waits_for_the_last_one()
    {
        // Arrange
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

        // Act
        var run = services.Runner().RunAsync(plan, turn, ct: TestToken);
        await Reached(inspected.Task);
        var verdictBeforeSalesFinished = await turn.GetAsync<Verdict>();
        release.SetResult();

        // Assert
        Assert.Null(verdictBeforeSalesFinished);
        Assert.True((await run).Settled);
        Assert.NotNull(await turn.GetAsync<Inspection>());
        Assert.NotNull(await turn.GetAsync<Verdict>());
    }

    /// <summary>A2. After one specialist of an `AtOnce` row fails, `Flow.RunAsync` lets the others finish, keeps their decisions, and throws the failure.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_failed_quote_reaches_the_caller_only_after_the_inspection_is_saved()
    {
        // Arrange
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

        // Act
        var run = services.Runner().RunAsync(plan, turn, ct: TestToken);
        await Reached(started.Task);
        Assert.False(run.IsCompleted);
        release.SetResult();

        // Assert
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => run));
        Assert.Equal(1, (await turn.GetAsync<Inspection>())!.Value!.Number);
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    private sealed record Inspection(int Number);
}
