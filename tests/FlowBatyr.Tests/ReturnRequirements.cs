using ControlBatyr.Requirements;
using FocusBatyr;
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
        // The supervisor requests one correction.
        var checks = 0;
        using var services = Services().With(Reviewer, desk =>
            ReviewAsync(desk, ++checks == 1 ? "Include warranty" : null)).BuildServiceProvider();
        var turn = services.Open();

        // The consultant revises the offer.
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken);

        // The new offer cites the exact remark.
        Assert.True(result.Settled);
        Assert.Equal(2, checks);
        var answer = await turn.GetAsync<Answer>();
        Assert.Contains(answer!.BasedOn, f => f.Value is Remark("Include warranty"));
        Assert.Equal((await turn.GetAsync<Remark>())!.Id, answer.BasedOn.Single(f => f.Name == nameof(Remark)).Id);
    }

    /// <summary>R2. After the number of returns allowed by `CasePlan.Returns`, `Flow.RunAsync` stops with `ReturnsSpent` and names the step in `FlowResult.StoppedAt`. The last decision and the last remark stay recorded.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_last_rejected_draft_and_remark_survive_exhaustion()
    {
        // Each review asks for another discount, without citing the draft.
        var checks = 0;
        using var services = Services().With(Reviewer, async desk =>
        {
            Assert.True(++checks <= 3);
            await desk.PutAsync(new Remark($"Discount {checks}"));
            await desk.GetAsync<Answer>();
            await desk.PutAsync(new Verdict(false));
        }).BuildServiceProvider();
        var turn = services.Open();

        // Only two revisions are allowed.
        var result = await services.Runner().RunAsync(Review(2), turn, ct: TestContext.Current.CancellationToken);

        // The third request remains unanswered.
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        var stopped = Assert.Single(result.StoppedAt);
        Assert.Equal((Writer, nameof(Answer), 2), (stopped.Who, stopped.Fact, stopped.Returns));
        Assert.Equal("Discount 2", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.Equal("Discount 3", (await turn.GetAsync<Remark>())!.Value!.Text);
    }

    /// <summary>R3. A step without `CasePlan.Returns` allows no return, so a plan that never agrees always ends.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task No_revision_is_allowed_by_default()
    {
        // The supervisor rejects even the first offer.
        var checks = 0;
        using var services = Services().With(Reviewer, desk =>
        {
            Assert.Equal(1, ++checks);
            return ReviewAsync(desk, "No discount");
        }).BuildServiceProvider();

        // The dealer granted no returns.
        var plan = new CasePlan().Decide<Answer>(Writer).Decide<Verdict>(Reviewer);
        var result = await services.Runner().RunAsync(plan, services.Open(), ct: TestContext.Current.CancellationToken);

        // No second offer was requested.
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(0, Assert.Single(result.StoppedAt).Returns);
    }

    /// <summary>R4. A change made outside the plan or in an earlier row refreshes a decision without spending a return, and starts the count of that step again, even when a remark arrives together with it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_new_customer_request_resets_the_allowance_even_with_a_remark()
    {
        // After the first revision the buyer changes the model during review.
        var checks = 0;
        var reviewing = Signal();
        var resume = Signal();
        using var services = Services().With(Reviewer, async desk =>
        {
            if (++checks == 2)
            {
                reviewing.SetResult();
                await resume.Task;
            }
            await ReviewAsync(desk, checks < 4 ? $"Price {checks}" : null);
        }).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("Coupe"));
        var reports = new Reports();

        // Both changes are visible before the next draft.
        var run = services.Runner().RunAsync(Review(), turn, reports, ct: TestContext.Current.CancellationToken);
        await reviewing.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await buyer.PutAsync(new Request("Sedan"));
        resume.SetResult();

        // The sedan gets its own revision.
        Assert.True((await run).Settled);
        var drafts = reports.Where(s => s.Who == Writer && s.State == FlowStepState.Decided).ToArray();
        Assert.Equal([0, 1, 0, 1], drafts.Select(s => s.Returns));
        Assert.Contains(nameof(Request), drafts[2].Because);
        Assert.Contains(nameof(Remark), drafts[2].Because);
        Assert.Equal("Sedan Price 3", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>R5. When an input changes while a specialist works, `Flow.RunAsync` seats the specialist again with the new input. The interrupted seat records nothing and spends no return.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_input_change_interrupts_the_draft_without_spending_a_return()
    {
        // Hold the first draft after the consultant has read the request.
        var reading = Signal();
        var resume = Signal();
        var attempts = 0;
        using var services = Services().With(Writer, async desk =>
        {
            var request = await desk.GetAsync<Request>();
            if (++attempts == 1)
            {
                reading.SetResult();
                await resume.Task;
            }
            await desk.PutAsync(new Answer(request!.Value!.Text));
        }).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Blue"));
        var reports = new Reports();

        // The buyer changes colour before the consultant saves.
        var run = services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), turn, reports, ct: TestContext.Current.CancellationToken);
        await reading.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await turn.Desk(Customer).PutAsync(new Request("Red"));
        Assert.Null(await turn.GetAsync<Answer>());
        resume.SetResult();

        // Only the fresh offer was accepted.
        Assert.True((await run).Settled);
        Assert.Equal(2, attempts);
        Assert.Equal("Red", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.Single(reports, s => s.State == FlowStepState.Interrupted);
        Assert.All(reports, s => Assert.Equal(0, s.Returns));
    }

    /// <summary>R6. A verdict recorded for an earlier version of an answer does not settle the plan: `Flow.RunAsync` has the current version checked before it returns `Settled`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_edit_with_identical_text_still_needs_a_new_verdict()
    {
        // An approved offer is saved again as a new version.
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        var answer = new Answer("Warranty included");
        await turn.Desk(Writer).PutAsync(answer);
        await ReviewAsync(turn.Desk(Reviewer));
        var edit = await turn.Desk(Writer).PutAsync(answer);

        // Ask the supervisor to check the current version.
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken);

        // The approved ID must be the edited ID.
        Assert.True(result.Settled);
        Assert.Equal(edit.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>R7. An old remark that the current answer has already seen causes no further return.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_remark_already_read_by_the_consultant_does_not_return_the_offer()
    {
        // The consultant already addressed the warranty remark.
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Reviewer).PutAsync(new Remark("Warranty"));
        await DraftAsync(turn.Desk(Writer));
        var draft = await turn.GetAsync<Answer>();

        // Approval leaves the old remark on the desk.
        var result = await services.Runner().RunAsync(Review(0), turn, ct: TestContext.Current.CancellationToken);

        // The offer stays unchanged.
        Assert.True(result.Settled);
        Assert.Equal(draft!.Id, (await turn.GetAsync<Answer>())!.Id);
    }

    /// <summary>R8. Returns spent before the scope was reopened still count. `Flow.RunAsync` finds them in the recorded history when the remark was based on the decision it returned.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_late_rejection_after_reopening_cannot_grant_another_revision()
    {
        // The buyer asks for a quote and the consultant spends the only return.
        var store = new DealershipStore();
        Guid revised;
        IServiceCollection Office() => Services(store).With(Writer, async desk =>
        {
            await desk.GetAsync(WarrantyNote);
            await DraftAsync(desk);
        }).AddPerson(Reviewer);
        using (var morning = Office().BuildServiceProvider())
        {
            var turn = morning.Open();
            var buyer = turn.Desk(Customer);
            var runner = morning.Runner();
            var plan = Review();
            var ct = TestContext.Current.CancellationToken;
            await buyer.PutAsync(new Request("Coupe quote"));
            Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: ct)).State);
            await ReviewAsync(turn.Desk(Reviewer), "Include tax");
            Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: ct)).State);

            // A different car gets a fresh allowance despite the old correction on the desk.
            await buyer.PutAsync(new Request("Van quote"));
            Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: ct)).State);
            var supervisor = turn.Desk(Reviewer);
            await supervisor.GetAsync<Answer>();
            await supervisor.PutAsync(WarrantyNote, "Include warranty");
            await supervisor.PutAsync(new Verdict(false));
            Assert.Equal(FlowState.Waiting, (await runner.RunAsync(plan, turn, ct: ct)).State);
            revised = (await turn.GetAsync<Answer>())!.Id;
        }

        // A human rejects the revised offer the next day.
        using var evening = Office().BuildServiceProvider();
        var reopened = evening.Open();
        await ReviewAsync(reopened.Desk(Reviewer), "Include delivery");
        var result = await evening.Runner().RunAsync(Review(), reopened, ct: TestContext.Current.CancellationToken);

        // A new runner recovers the spent return from the two linked drafts.
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal(1, Assert.Single(result.StoppedAt).Returns);
        Assert.Equal(revised, (await reopened.GetAsync<Answer>())!.Id);
    }

    /// <summary>R9. An `OperationCanceledException` thrown by a specialist whose desk was not canceled is a failure of that specialist, and nobody is seated again because of it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_unrelated_cancellation_fails_the_seat_without_retry()
    {
        // The warehouse cancels its own quote.
        var calls = 0;
        var failure = new OperationCanceledException("Quote unavailable");
        using var services = Services().With(Writer, desk =>
        {
            Assert.False(desk.Token.IsCancellationRequested);
            Assert.Equal(1, ++calls);
            throw failure;
        }).BuildServiceProvider();
        var reports = new Reports();

        // The consultant cannot finish.
        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), services.Open(), reports, ct: TestContext.Current.CancellationToken));

        // The failure is visible to the dealer.
        Assert.Same(failure, error);
        Assert.Equal(FlowStepState.Failed, reports.Last().State);
    }
}
