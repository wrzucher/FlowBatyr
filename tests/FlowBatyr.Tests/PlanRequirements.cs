using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class PlanRequirements
{
    /// <summary>P1. `Flow.RunAsync` seats the specialists of a `CasePlan` in plan order, each at a new desk opened under the specialist's name, and returns `Settled` when every step is settled and every `CasePlan.Require` holds.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_dealer_seats_each_specialist_at_a_fresh_desk_in_plan_order()
    {
        // One employee handles two independent decisions before review.
        var desks = new List<Desk>();
        using var services = Services().With(Writer, async desk =>
        {
            desks.Add(desk);
            if (desks.Count == 1) await desk.PutAsync(new Escalation(false));
            else await DraftAsync(desk);
        }).With(Reviewer, desk =>
        {
            desks.Add(desk);
            return ReviewAsync(desk);
        }).BuildServiceProvider();

        // Complete the sale in order.
        var plan = new CasePlan().Decide<Escalation>(Writer).Decide<Answer>(Writer)
            .Decide<Verdict>(Reviewer).Require<Verdict>(v => v.Approved);
        var result = await services.Runner().RunAsync(plan, services.Open(), ct: TestContext.Current.CancellationToken);

        // Even the same employee gets a fresh desk.
        Assert.Equal(FlowState.Settled, result.State);
        Assert.Empty(result.StoppedAt);
        Assert.Equal([Writer, Writer, Reviewer], desks.Select(d => d.Who));
        Assert.NotSame(desks[0], desks[1]);
    }

    /// <summary>P2. `Flow.RunAsync` skips a step whose decision is recorded and not outdated, so a second run over a settled plan seats nobody.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_second_run_seats_nobody_for_a_current_offer()
    {
        // Prepare a quote.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer);
        await services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);

        // Reopen the quotation screen.
        var reports = new Reports();
        var result = await services.Runner().RunAsync(plan, turn, reports, ct: TestContext.Current.CancellationToken);

        // No new work was needed.
        Assert.True(result.Settled);
        Assert.Empty(reports);
    }

    /// <summary>P3. `Flow.RunAsync` treats a recorded `null` as a decision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_explicitly_empty_answer_is_a_decision()
    {
        // The consultant chooses silence.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var silence = await turn.Desk(Writer).PutAsync<Answer>(null);

        // Ask for the reply again.
        var result = await services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), turn, ct: TestContext.Current.CancellationToken);

        // The empty decision stands.
        Assert.True(result.Settled);
        Assert.Equal(silence.Id, (await turn.GetAsync<Answer>())!.Id);
    }

    /// <summary>P4. `CasePlan.When` skips a step while its condition does not hold. An absent fact and a `null` value do not satisfy a condition.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task Absent_empty_and_nonmatching_conditions_skip_the_consultant()
    {
        // Only routine enquiries go to the consultant.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer).When<Escalation>(e => !e.Needed);
        var gate = turn.Desk("reception");

        // Try an unknown, empty and escalated enquiry.
        var reports = new Reports();
        await services.Runner().RunAsync(plan, turn, reports, ct: TestContext.Current.CancellationToken);
        await gate.PutAsync<Escalation>(null);
        await services.Runner().RunAsync(plan, turn, reports, ct: TestContext.Current.CancellationToken);
        await gate.PutAsync(new Escalation(true));
        await services.Runner().RunAsync(plan, turn, reports, ct: TestContext.Current.CancellationToken);

        // Only a definite routine enquiry opens the desk.
        Assert.Empty(reports);
        await gate.PutAsync(new Escalation(false));
        await services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    /// <summary>P6. `CasePlan.When` with a `FactKey&lt;T&gt;` reads the named fact.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task The_named_topic_selects_the_consultant()
    {
        // The buyer asks about delivery.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(Topic, "delivery");

        // Match the named topic.
        var plan = new CasePlan().Decide<Answer>(Writer).When(Topic, value => value == "delivery");
        await services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);

        // A consultant replied.
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    /// <summary>P7. `Flow.RunAsync` settles a plan whose remaining steps are switched off by `CasePlan.When`, leaving their facts absent.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Escalation_settles_the_plan_without_a_draft_or_verdict()
    {
        // The enquiry needs a manager.
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk("reception").PutAsync(new Escalation(true));

        // Both automated decisions are switched off.
        var plan = new CasePlan().Decide<Answer>(Writer).When<Escalation>(e => !e.Needed)
            .Decide<Verdict>(Reviewer).When<Escalation>(e => !e.Needed);
        var result = await services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);

        // Hand over without inventing decisions.
        Assert.True(result.Settled);
        Assert.Null(await turn.GetAsync<Answer>());
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    /// <summary>P8. `Flow.RunAsync` seats the specialist supplied to `CasePlan.Decide` with the plan, and otherwise the keyed `ISpecialist` registered under the step's name.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_plan_supplied_writer_takes_precedence_and_the_registered_reviewer_follows()
    {
        // A promotion brings its own consultant.
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide(typeof(Answer), Writer,
            _ => new Specialist(desk => desk.PutAsync(new Answer("Sale")))).Decide<Verdict>(Reviewer);

        // The usual supervisor reviews the promotion.
        await services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);

        // Both assignments were honored.
        Assert.Equal("Sale", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.True((await turn.GetAsync<Verdict>())!.Value!.Approved);
    }

    /// <summary>P9. `Flow.RunAsync` throws before seating anybody when a specialist of the plan is not registered. The message names the specialist and the fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_missing_reviewer_is_named_before_the_first_offer_is_written()
    {
        // Nobody covers the review desk.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();

        // Try to open the review.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            services.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken));

        // Reception spots the vacancy before drafting.
        Assert.Contains(Reviewer, error.Message);
        Assert.Contains(nameof(Verdict), error.Message);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>P10. One `CasePlan` can run on many scopes at the same time.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task One_plan_serves_two_buyers_at_the_same_time()
    {
        // Hold the first buyer's quote until the second one is ready.
        var firstReady = Signal();
        var resume = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            if ((await desk.GetAsync<Request>())!.Value!.Text == "Coupe")
            {
                firstReady.SetResult();
                await resume.Task;
            }
            await DraftAsync(desk);
        }).BuildServiceProvider();
        var first = services.Open();
        var second = services.Open("second");
        await first.Desk(Customer).PutAsync(new Request("Coupe"));
        await second.Desk(Customer).PutAsync(new Request("Van"));

        // Share the same plan and runner.
        var plan = new CasePlan().Decide<Answer>(Writer);
        var flow = services.Runner();
        var pending = flow.RunAsync(plan, first, ct: TestContext.Current.CancellationToken);
        await firstReady.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await flow.RunAsync(plan, second, ct: TestContext.Current.CancellationToken);
        resume.SetResult();
        await pending;

        // Each buyer receives the right offer.
        Assert.Equal("Coupe", (await first.GetAsync<Answer>())!.Value!.Text);
        Assert.Equal("Van", (await second.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>P11. `Flow.RunAsync` on a reopened scope continues from the recorded decisions, so a run interrupted by a failure or a restart does not repeat finished steps.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_reopened_review_resumes_after_the_last_finished_decision()
    {
        // A supervisor leaves before reviewing the offer.
        var store = new DealershipStore();
        Guid draft;
        using (var morning = Services(store).With(Reviewer, _ => throw new InvalidOperationException()).BuildServiceProvider())
        {
            var turn = morning.Open();
            await Assert.ThrowsAsync<InvalidOperationException>(() => morning.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken));
            draft = (await turn.GetAsync<Answer>())!.Id;
        }

        // A new shift opens the same ledger.
        using var evening = Services(store).With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var reopened = evening.Open();
        var result = await evening.Runner().RunAsync(Review(), reopened, ct: TestContext.Current.CancellationToken);

        // The supervisor reviewed the original draft.
        Assert.True(result.Settled);
        Assert.Equal(draft, Assert.Single((await reopened.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>P12. `CasePlan.Decide` rejects a second step for the same fact, so every fact has one place in the plan.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Decide))]
    public void Two_specialists_cannot_own_the_same_fact()
    {
        // The consultant owns the answer.
        var plan = new CasePlan().Decide<Answer>(Writer);

        // A named key targets the same slot.
        var duplicate = new FactKey<string>(nameof(Answer));

        // The conflicting assignment is rejected.
        Assert.Throws<InvalidOperationException>(() => plan.Decide(duplicate, Reviewer));
    }
}
