using ControlBatyr.Requirements;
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
        // Arrange
        using var services = Services().With(Writer, _ => Task.CompletedTask)
            .With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.Waiting, result.State);
        var step = Assert.Single(result.StoppedAt);
        Assert.Equal(nameof(Answer), step.Fact);
        Assert.Equal(Writer, step.Who);
        Assert.Equal(FlowStepState.Waiting, step.State);
        Assert.Null(await turn.GetAsync<Verdict>());
    }

    /// <summary>W2. `AddPerson` registers a specialist who decides later at their own desk. After the decision is recorded, `Flow.RunAsync` continues with the next row.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_person_can_approve_the_displayed_version_after_reopening_and_release_the_next_step()
    {
        // Arrange
        var plan = Review().Decide<Escalation>("manager");
        var store = new DealershipStore();
        IServiceCollection Office() => Services(store).AddPerson(Reviewer)
            .With("manager", desk => desk.PutAsync(new Escalation(false)));
        Guid displayed;
        using (var day = Office().BuildServiceProvider())
        {
            var turn = day.Open();
            var pending = await day.Runner().RunAsync(plan, turn, ct: TestToken);
            Assert.Equal(Reviewer, Assert.Single(pending.StoppedAt).Who);
            displayed = (await turn.GetAsync<Answer>())!.Id;
        }

        // Act
        using var nextDay = Office().BuildServiceProvider();
        var reopened = nextDay.Open();
        var desk = reopened.Desk(Reviewer);
        Assert.Equal(displayed, (await desk.GetAsync<Answer>())!.Id);
        await desk.PutAsync(new Verdict(true));
        var result = await nextDay.Runner().RunAsync(plan, reopened, ct: TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(displayed, Assert.Single((await reopened.GetAsync<Verdict>())!.BasedOn).Id);
        Assert.NotNull(await reopened.GetAsync<Escalation>());
    }

    /// <summary>W3. Replacing a model with a person under the same name changes neither the plan nor the other specialists.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_human_replaces_the_model_at_the_same_review_desk()
    {
        // Arrange
        var plan = Review();
        using var automated = Services().With(Reviewer, desk => ReviewAsync(desk)).BuildServiceProvider();
        using var manual = Services().AddPerson(Reviewer).BuildServiceProvider();

        // Act
        var approved = await automated.Runner().RunAsync(plan, automated.Open(), ct: TestToken);
        var waiting = await manual.Runner().RunAsync(plan, manual.Open(), ct: TestToken);

        // Assert
        Assert.True(approved.Settled);
        Assert.Equal(FlowState.Waiting, waiting.State);
        Assert.Equal(Reviewer, Assert.Single(waiting.StoppedAt).Who);
        var original = await automated.Open().GetAsync<Answer>();
        var awaitingReview = await manual.Open().GetAsync<Answer>();
        Assert.Equal(original!.Value, awaitingReview!.Value);
    }

    /// <summary>W4. When the inputs of a person's decision change, `Flow.RunAsync` returns `Waiting` for a new decision and keeps the old one recorded.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_changed_offer_waits_for_the_person_and_preserves_the_old_verdict()
    {
        // Arrange
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Writer).PutAsync(new Answer("Morning"));
        await ReviewAsync(turn.Desk(Reviewer));
        var approval = await turn.GetAsync<Verdict>();

        // Act
        await turn.Desk(Writer).PutAsync(new Answer("Afternoon"));
        var result = await services.Runner().RunAsync(Review(), turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.Waiting, result.State);
        Assert.Equal(Reviewer, Assert.Single(result.StoppedAt).Who);
        var old = await turn.GetAsync<Verdict>();
        Assert.Equal(approval!.Id, old!.Id);
        Assert.True(await turn.IsOutdatedAsync(old));
    }

    /// <summary>W5. When a waiting specialist took an input that changes before the row finishes, `Flow.RunAsync` seats that specialist again, even if the input was absent.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_clerk_retries_when_stock_arrives_during_the_same_row()
    {
        // Arrange
        var screen = new WaitingScreen();
        var release = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            if (await desk.GetAsync<Stock>() is { Value: { } stock })
            {
                await desk.PutAsync(new Answer(stock.Model));
            }
        }).With(Reviewer, _ => release.Task).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().AtOnce(row => row.Decide<Answer>(Writer).Decide<Verdict>(Reviewer));

        // Act
        var run = services.Runner().RunAsync(plan, turn, screen, TestToken);
        await Reached(screen.ClerkWaiting.Task);
        await turn.Desk("warehouse").PutAsync(new Stock("Coupe"));
        release.SetResult();
        var result = await run;

        // Assert
        Assert.Equal("Coupe", (await turn.GetAsync<Answer>())!.Value!.Text);
        Assert.Equal(Reviewer, Assert.Single(result.StoppedAt).Who);
        Assert.Equal(1, screen.ReviewerSeats);
    }

    [FocusBatyr.SeenBy(Writer)]
    private sealed record Stock(string Model);

    private sealed class WaitingScreen : IProgress<FlowStep>
    {
        internal readonly TaskCompletionSource ClerkWaiting = Signal();
        internal int ReviewerSeats;

        public void Report(FlowStep step)
        {
            if (step.Who == Writer && step.State == FlowStepState.Waiting)
            {
                ClerkWaiting.TrySetResult();
            }

            if (step.Who == Reviewer && step.State == FlowStepState.Seated)
            {
                ReviewerSeats++;
            }
        }
    }
}
