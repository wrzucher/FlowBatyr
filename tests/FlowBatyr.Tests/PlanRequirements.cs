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
        // Arrange
        var desks = new List<Desk>();
        using var services = Services().With(Writer, async desk =>
        {
            desks.Add(desk);
            if (desks.Count == 1)
            {
                await desk.PutAsync(new Escalation(false));
            }
            else
            {
                await DraftAsync(desk);
            }
        }).With(Reviewer, desk =>
        {
            desks.Add(desk);
            return ReviewAsync(desk);
        }).BuildServiceProvider();

        // Act
        var plan = new CasePlan().Decide<Escalation>(Writer).Decide<Answer>(Writer)
            .Decide<Verdict>(Reviewer).Require<Verdict>(v => v.Approved);
        var result = await services.Runner().RunAsync(plan, services.Open(), ct: TestToken);

        // Assert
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
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer);
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Act
        var reports = new Reports();
        var result = await services.Runner().RunAsync(plan, turn, reports, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Empty(reports);
    }

    /// <summary>P2. `Flow.RunAsync` skips a step whose decision is recorded and not outdated, so a second run over a settled plan seats nobody.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_new_request_leaves_the_independent_clearance_alone()
    {
        // Arrange
        using var services = Services().With("manager", desk => desk.PutAsync(new Escalation(false)))
            .BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Escalation>("manager").Decide<Answer>(Writer);
        var flow = services.Runner();
        await flow.RunAsync(plan, turn, ct: TestToken);
        var reports = new Reports();

        // Act
        await turn.Desk(Customer).PutAsync(new Request("Delivery"));
        await flow.RunAsync(plan, turn, reports, TestToken);

        // Assert
        var seated = Assert.Single(reports, step => step.State == FlowStepState.Seated);
        Assert.Equal(Writer, seated.Who);
        Assert.Equal("Delivery", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>P3. `Flow.RunAsync` treats a recorded `null` as a decision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_explicitly_empty_answer_is_a_decision()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var silence = await turn.Desk(Writer).PutAsync<Answer>(null);

        // Act
        var result = await services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), turn, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(silence.Id, (await turn.GetAsync<Answer>())!.Id);
    }

    /// <summary>P3. `Flow.RunAsync` treats a recorded `null` as a decision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_empty_verdict_releases_dispatch_even_without_a_reader()
    {
        // Arrange
        using var services = Services().AddPerson("manager").AddPerson(Reviewer)
            .With("dispatch", desk => desk.PutAsync(Topic, "ready")).BuildServiceProvider();
        var plan = new CasePlan()
            .AtOnce(row => row.Decide<Escalation>("manager").Decide<Answer>(Writer).Decide<Verdict>(Reviewer))
            .Decide(Topic, "dispatch");
        var turn = services.Open();
        var flow = services.Runner();
        var waiting = await flow.RunAsync(plan, turn, ct: TestToken);

        // Act
        await turn.Desk("manager").PutAsync(new Escalation(false));
        var pending = await flow.RunAsync(plan, turn, ct: TestToken);
        await turn.Desk(Reviewer).PutAsync<Verdict>(null);
        var result = await flow.RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Equal(["manager", Reviewer], waiting.StoppedAt.Select(step => step.Who));
        Assert.Equal(Reviewer, Assert.Single(pending.StoppedAt).Who);
        Assert.True(result.Settled);
        Assert.Equal("ready", (await turn.GetAsync(Topic))!.Value);
    }

    /// <summary>P4. `CasePlan.When` skips a step while its condition does not hold. An absent fact and a `null` value do not satisfy a condition.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task Absent_empty_and_nonmatching_conditions_skip_the_consultant()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer).When<Escalation>(e => !e.Needed);
        var gate = turn.Desk("reception");

        // Act
        var reports = new Reports();
        await services.Runner().RunAsync(plan, turn, reports, ct: TestToken);
        await gate.PutAsync<Escalation>(null);
        await services.Runner().RunAsync(plan, turn, reports, ct: TestToken);
        await gate.PutAsync(new Escalation(true));
        await services.Runner().RunAsync(plan, turn, reports, ct: TestToken);

        await gate.PutAsync(new Escalation(false));
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Empty(reports);
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    /// <summary>P6. `CasePlan.When` with a `FactKey&lt;T&gt;` reads the named fact.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.When))]
    public async Task The_named_topic_selects_the_consultant()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(Topic, "delivery");

        // Act
        var plan = new CasePlan().Decide<Answer>(Writer).When(Topic, value => value == "delivery");
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    /// <summary>P7. `Flow.RunAsync` settles a plan whose remaining steps are switched off by `CasePlan.When`, leaving their facts absent.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Escalation_settles_the_plan_without_a_draft_or_verdict()
    {
        // Arrange
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk("reception").PutAsync(new Escalation(true));

        // Act
        var plan = new CasePlan().Decide<Answer>(Writer).When<Escalation>(e => !e.Needed)
            .Decide<Verdict>(Reviewer).When<Escalation>(e => !e.Needed);
        var result = await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Null(await turn.GetAsync<Answer>());
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    /// <summary>P8. `Flow.RunAsync` seats the specialist supplied to `CasePlan.Decide` with the plan, and otherwise the keyed `ISpecialist` registered under the step's name.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_plan_supplied_writer_takes_precedence_and_the_registered_reviewer_follows()
    {
        // Arrange
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan()
            .Decide(typeof(Answer), Writer, _ => new Specialist(desk => desk.PutAsync(new Answer("Sale"))))
            .Decide<Verdict>(Reviewer);

        // Act
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Equal("Sale", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.True((await turn.GetAsync<Verdict>())!.Value!.Approved);
    }

    /// <summary>P9. `Flow.RunAsync` throws before seating anybody when a specialist of the plan is not registered. The message names the specialist and the fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_missing_reviewer_is_named_before_the_first_offer_is_written()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();

        // Act
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            services.Runner().RunAsync(Review(), turn, ct: TestToken));

        // Assert
        Assert.Contains(Reviewer, error.Message);
        Assert.Contains(nameof(Verdict), error.Message);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>P10. One `CasePlan` can run on many scopes at the same time.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task One_plan_serves_two_buyers_at_the_same_time()
    {
        // Arrange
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

        // Act
        var plan = new CasePlan().Decide<Answer>(Writer);
        var flow = services.Runner();
        var pending = flow.RunAsync(plan, first, ct: TestToken);
        await firstReady.Task.WaitAsync(TimeSpan.FromSeconds(10), TestToken);
        await flow.RunAsync(plan, second, ct: TestToken);
        resume.SetResult();
        await pending;

        // Assert
        Assert.Equal("Coupe", (await first.GetAsync<Answer>())!.Value!.Text);
        Assert.Equal("Van", (await second.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>P11. `Flow.RunAsync` on a reopened scope continues from the recorded decisions, so a run interrupted by a failure or a restart does not repeat finished steps.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_reopened_review_resumes_after_the_last_finished_decision()
    {
        // Arrange
        var store = new DealershipStore();
        Guid draft;
        using (var morning = Services(store).With(Reviewer, _ => throw new InvalidOperationException()).BuildServiceProvider())
        {
            var turn = morning.Open();
            await Assert.ThrowsAsync<InvalidOperationException>(() => morning.Runner().RunAsync(Review(), turn, ct: TestToken));
            draft = (await turn.GetAsync<Answer>())!.Id;
        }

        // Act
        using var evening = Services(store).With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var reopened = evening.Open();
        var result = await evening.Runner().RunAsync(Review(), reopened, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(draft, Assert.Single((await reopened.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>P12. `CasePlan.Decide` rejects a second step for the same fact, so every fact has one place in the plan.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Decide))]
    public void Two_specialists_cannot_own_the_same_fact()
    {
        // Arrange
        var plan = new CasePlan().Decide<Answer>(Writer);

        var duplicate = new FactKey<string>(nameof(Answer));

        // Act
        var error = Assert.Throws<InvalidOperationException>(() => plan.Decide(duplicate, Reviewer));

        // Assert
        Assert.Contains(nameof(Answer), error.Message);
    }
}
