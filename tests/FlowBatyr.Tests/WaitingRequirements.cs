using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class WaitingRequirements
{
    /// <summary>W1. When a specialist finishes without recording the step's fact, `Flow.RunAsync` returns `Waiting` with the fact and the specialist in `FlowResult.StoppedAt`. Later rows are not seated.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_unfinished_quote_names_its_writer_and_blocks_review()
    {
        // The consultant requests a warehouse quote.
        using var services = Services().With(Writer, _ => Task.CompletedTask)
            .With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();

        // No quote has arrived.
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken);

        // Review must wait.
        Assert.Equal(FlowState.Waiting, result.State);
        var step = Assert.Single(result.StoppedAt);
        Assert.Equal((nameof(Answer), Writer, FlowStepState.Waiting), (step.Fact, step.Who, step.State));
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    /// <summary>W2. `AddPerson` registers a specialist who decides later at their own desk. After the decision is recorded, `Flow.RunAsync` continues with the next row.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_person_can_approve_the_displayed_version_after_reopening_and_release_the_next_step()
    {
        // The supervisor takes the draft home.
        var plan = Review().Decide<Escalation>("manager");
        var store = new DealershipStore();
        IServiceCollection Office() => Services(store).AddPerson(Reviewer)
            .With("manager", desk => desk.PutAsync(new Escalation(false)));
        Guid displayed;
        using (var day = Office().BuildServiceProvider())
        {
            var turn = day.Open();
            var pending = await day.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);
            Assert.Equal(Reviewer, Assert.Single(pending.StoppedAt).Who);
            displayed = (await turn.GetAsync<Answer>())!.Id;
        }

        // The approval screen checks the displayed version at a fresh desk.
        using var nextDay = Office().BuildServiceProvider();
        var reopened = nextDay.Open();
        var desk = reopened.Desk(Reviewer);
        Assert.Equal(displayed, (await desk.GetAsync<Answer>())!.Id);
        await desk.PutAsync(new Verdict(true));
        var result = await nextDay.Runner().RunAsync(plan, reopened, ct: TestContext.Current.CancellationToken);

        // The manager can now finish.
        Assert.True(result.Settled);
        Assert.Equal(displayed, Assert.Single((await reopened.GetAsync<Verdict>())!.BasedOn).Id);
        Assert.NotNull(await reopened.GetAsync<Escalation>());
    }

    /// <summary>W3. Replacing a model with a person under the same name changes neither the plan nor the other specialists.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_human_replaces_the_model_at_the_same_review_desk()
    {
        // Two shifts use the same review plan and consultant.
        var plan = Review();
        using var automated = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        using var manual = Services().AddPerson(Reviewer).BuildServiceProvider();

        // Change only the review assignment.
        var approved = await automated.Runner().RunAsync(plan, automated.Open(), ct: TestContext.Current.CancellationToken);
        var waiting = await manual.Runner().RunAsync(plan, manual.Open(), ct: TestContext.Current.CancellationToken);

        // The same draft now awaits a human.
        Assert.True(approved.Settled);
        Assert.Equal(FlowState.Waiting, waiting.State);
        Assert.Equal(Reviewer, Assert.Single(waiting.StoppedAt).Who);
        Assert.Equal((await automated.Open().GetAsync<Answer>())!.Value, (await manual.Open().GetAsync<Answer>())!.Value);
    }

    /// <summary>W4. When the inputs of a person's decision change, `Flow.RunAsync` returns `Waiting` for a new decision and keeps the old one recorded.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_changed_offer_waits_for_the_person_and_preserves_the_old_verdict()
    {
        // A person approved the first offer.
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Writer).PutAsync(new Answer("Morning"));
        await ReviewAsync(turn.Desk(Reviewer));
        var approval = await turn.GetAsync<Verdict>();

        // The consultant edits the delivery time.
        await turn.Desk(Writer).PutAsync(new Answer("Afternoon"));
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestContext.Current.CancellationToken);

        // The old approval is still available for audit only.
        Assert.Equal(FlowState.Waiting, result.State);
        Assert.Equal(Reviewer, Assert.Single(result.StoppedAt).Who);
        var old = await turn.GetAsync<Verdict>();
        Assert.Equal(approval!.Id, old!.Id);
        Assert.True(await turn.IsOutdatedAsync(old));
    }
}
