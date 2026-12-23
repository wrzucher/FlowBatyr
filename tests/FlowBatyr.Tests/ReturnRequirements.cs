using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class ReturnRequirements
{
    /// <summary>R1. When a later step records a fact that an earlier decision has not seen, `Flow.RunAsync` seats the earlier author again. The new decision is based on that fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_reviewers_remark_becomes_an_input_of_the_revised_answer()
    {
        // Arrange
        var checks = 0;
        using var services = Services().With(Reviewer, desk =>
            ReviewAsync(desk, ++checks == 1 ? "Include warranty" : null)).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(2, checks);
        var answer = await turn.GetAsync<Answer>();
        Assert.Contains(answer!.BasedOn, f => f.Value is Remark("Include warranty"));
        var remark = await turn.GetAsync<Remark>();
        var cited = answer.BasedOn.Single(input => input.Name == nameof(Remark));
        Assert.Equal(remark!.Id, cited.Id);
    }

    /// <summary>R2. After the number of returns allowed by `CasePlan.Returns`, `Flow.RunAsync` stops with `ReturnsSpent` and names the step in `FlowResult.StoppedAt`. The last decision and the last remark stay recorded.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_last_rejected_draft_and_remark_survive_exhaustion()
    {
        // Arrange
        var checks = 0;
        using var services = Services().With(Reviewer, async desk =>
        {
            Assert.True(++checks <= 3);
            await desk.PutAsync(new Remark($"Discount {checks}"));
            await desk.GetAsync<Answer>();
            await desk.PutAsync(new Verdict(false));
        }).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var result = await services.Runner().RunAsync(Review(2), turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        var stopped = Assert.Single(result.StoppedAt);
        Assert.Equal(Writer, stopped.Who);
        Assert.Equal(nameof(Answer), stopped.Fact);
        Assert.Equal(2, stopped.Returns);
        Assert.Equal("Discount 2", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.Equal("Discount 3", (await turn.GetAsync<Remark>())!.Value!.Text);
    }

    /// <summary>R3. A step without `CasePlan.Returns` allows no return, so a plan that never agrees always ends.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task No_revision_is_allowed_by_default()
    {
        // Arrange
        var checks = 0;
        using var services = Services().With(Reviewer, desk =>
        {
            Assert.Equal(1, ++checks);
            return ReviewAsync(desk, "No discount");
        }).BuildServiceProvider();

        // Act
        var plan = new CasePlan().Decide<Answer>(Writer).Decide<Verdict>(Reviewer);
        var result = await services.Runner().RunAsync(plan, services.Open(), ct: TestToken);

        // Assert
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(0, Assert.Single(result.StoppedAt).Returns);
    }

    /// <summary>R4. A change made outside the plan or in an earlier row refreshes a decision without spending a return, and starts the count of that step again, even when a remark arrives together with it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_new_customer_request_resets_the_allowance_even_with_a_remark()
    {
        // Arrange
        var pause = new SecondReview();
        using var services = Services().With(Reviewer, pause.DecideAsync).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("Coupe"));
        var reports = new Reports();

        // Act
        var run = services.Runner().RunAsync(Review(), turn, reports, ct: TestToken);
        await Reached(pause.Started.Task);
        await buyer.PutAsync(new Request("Sedan"));
        pause.Resume.SetResult();

        // Assert
        Assert.True((await run).Settled);
        var drafts = reports.Where(s => s.Who == Writer && s.State == FlowStepState.Decided).ToArray();
        Assert.Equal([0, 1, 0, 1], drafts.Select(s => s.Returns));
        Assert.Contains(nameof(Request), drafts[2].Because);
        Assert.Contains(nameof(Remark), drafts[2].Because);
        Assert.Equal("Sedan Price 3", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    private sealed class SecondReview
    {
        internal readonly TaskCompletionSource Started = Signal();
        internal readonly TaskCompletionSource Resume = Signal();
        internal int Attempts;

        internal async Task DecideAsync(FocusBatyr.Desk desk)
        {
            if (++Attempts == 2)
            {
                Started.SetResult();
                await Resume.Task;
            }

            await ReviewAsync(desk, Attempts < 4 ? $"Price {Attempts}" : null);
        }
    }

    /// <summary>R5. When an input changes while a specialist works, `Flow.RunAsync` seats the specialist again with the new input. The interrupted seat records nothing and spends no return.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_input_change_interrupts_the_draft_without_spending_a_return()
    {
        // Arrange
        var pause = new FirstDraft();
        using var services = Services().With(Writer, pause.DecideAsync).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Blue"));
        var reports = new Reports();

        // Act
        var run = services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), turn, reports, ct: TestToken);
        await Reached(pause.Started.Task);
        await turn.Desk(Customer).PutAsync(new Request("Red"));
        Assert.Null(await turn.GetAsync<Answer>());
        pause.Resume.SetResult();

        // Assert
        Assert.True((await run).Settled);
        Assert.Equal(2, pause.Attempts);
        Assert.Equal("Red", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.Single(reports, s => s.State == FlowStepState.Interrupted);
        Assert.All(reports, s => Assert.Equal(0, s.Returns));
    }

    private sealed class FirstDraft
    {
        internal readonly TaskCompletionSource Started = Signal();
        internal readonly TaskCompletionSource Resume = Signal();
        internal int Attempts;

        internal async Task DecideAsync(FocusBatyr.Desk desk)
        {
            var request = await desk.GetAsync<Request>();
            if (++Attempts == 1)
            {
                Started.SetResult();
                await Resume.Task;
            }

            await desk.PutAsync(new Answer(request!.Value!.Text));
        }
    }

    /// <summary>R6. A verdict recorded for an earlier version of an answer does not settle the plan: `Flow.RunAsync` has the current version checked before it returns `Settled`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_edit_with_identical_text_still_needs_a_new_verdict()
    {
        // Arrange
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        var answer = new Answer("Warranty included");
        await turn.Desk(Writer).PutAsync(answer);
        await ReviewAsync(turn.Desk(Reviewer));
        var edit = await turn.Desk(Writer).PutAsync(answer);

        // Act
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(edit.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>R7. An old remark that the current answer has already seen causes no further return.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_remark_already_read_by_the_consultant_does_not_return_the_offer()
    {
        // Arrange
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Reviewer).PutAsync(new Remark("Warranty"));
        await DraftAsync(turn.Desk(Writer));
        var draft = await turn.GetAsync<Answer>();

        // Act
        var result = await services.Runner().RunAsync(Review(0), turn, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(draft!.Id, (await turn.GetAsync<Answer>())!.Id);
    }

    /// <summary>R8. Returns spent before the scope was reopened still count. `Flow.RunAsync` finds them in the recorded history when the remark was based on the decision it returned.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_late_rejection_after_reopening_cannot_grant_another_revision()
    {
        // Arrange
        var store = new DealershipStore();
        var revised = await ReviseVanOfferAsync(store);

        // Act
        using var evening = Office(store).BuildServiceProvider();
        var reopened = evening.Open();
        await ReviewAsync(reopened.Desk(Reviewer), "Include delivery");
        var result = await evening.Runner().RunAsync(Review(), reopened, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(1, Assert.Single(result.StoppedAt).Returns);
        Assert.Equal(revised, (await reopened.GetAsync<Answer>())!.Id);
    }

    private static IServiceCollection Office(DealershipStore store) =>
        Services(store).With(Writer, async desk =>
        {
            await desk.GetAsync(WarrantyNote);
            await DraftAsync(desk);
        }).AddPerson(Reviewer);

    private static async Task<Guid> ReviseVanOfferAsync(DealershipStore store)
    {
        using var morning = Office(store).BuildServiceProvider();
        var turn = morning.Open();
        var buyer = turn.Desk(Customer);
        var runner = morning.Runner();
        var plan = Review();
        await buyer.PutAsync(new Request("Coupe quote"));
        Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: TestToken)).State);
        await ReviewAsync(turn.Desk(Reviewer), "Include tax");
        Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: TestToken)).State);

        // A different car gets a fresh allowance despite the old correction on the desk.
        await buyer.PutAsync(new Request("Van quote"));
        Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: TestToken)).State);
        var supervisor = turn.Desk(Reviewer);
        await supervisor.GetAsync<Answer>();
        await supervisor.PutAsync(WarrantyNote, "Include warranty");
        await supervisor.PutAsync(new Verdict(false));
        Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: TestToken)).State);
        return (await turn.GetAsync<Answer>())!.Id;
    }

    /// <summary>R9. An `OperationCanceledException` thrown by a specialist whose desk was not canceled is a failure of that specialist, and nobody is seated again because of it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_unrelated_cancellation_fails_the_seat_without_retry()
    {
        // Arrange
        var calls = 0;
        var failure = new OperationCanceledException("Quote unavailable");
        using var services = Services().With(Writer, desk =>
        {
            Assert.False(desk.Token.IsCancellationRequested);
            Assert.Equal(1, ++calls);
            throw failure;
        }).BuildServiceProvider();
        var reports = new Reports();

        // Act
        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), services.Open(), reports, ct: TestToken));

        // Assert
        Assert.Same(failure, error);
        Assert.Equal(FlowStepState.Failed, reports.Last().State);
    }
}
