using ControlBatyr.Requirements;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class LifetimeRequirements
{
    /// <summary>L1. `Flow.RunAsync` records a new `FlowRun` on the scope it starts on. A run on another floor does not replace it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_sale_and_its_showroom_have_separate_run_markers()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var showroom = services.GetRequiredService<Scope>().Open(new Showroom("dealer"));
        var sale = showroom.Open(new Turn("sale"));
        var flow = services.Runner();
        var plan = new CasePlan();
        var live = flow.KeepAsync(plan, sale, ct: TestToken);
        var original = await sale.GetAsync<FlowRun>();

        // Act
        await flow.RunAsync(plan, showroom, ct: TestToken);
        var first = await showroom.GetAsync<FlowRun>();
        await flow.RunAsync(plan, showroom, ct: TestToken);
        var second = await showroom.GetAsync<FlowRun>();

        // Assert
        Assert.NotEqual(first!.Id, second!.Id);
        Assert.NotEqual(original!.Id, second.Id);
        Assert.Equal(original.Id, (await sale.GetAsync<FlowRun>())!.Id);
        Assert.False(live.IsCompleted);
        sale.Cancel();
        await Reached(live);
    }

    /// <summary>L2. `FlowStep.Run` is the version ID of `FlowRun` for every progress report and every step in `FlowResult.StoppedAt`.</summary>
    [FactAttribute]
    [Requirement<FlowStep>(nameof(FlowStep.Run))]
    public async Task The_progress_and_stop_on_a_refusal_identify_the_same_run()
    {
        // Arrange
        using var services = Services().With(Reviewer, desk => desk.PutAsync(new Verdict(false)))
            .BuildServiceProvider();
        var turn = services.Open();
        var reports = new Reports();
        var plan = Review().Require<Verdict>(verdict => verdict.Approved);

        // Act
        var result = await services.Runner().RunAsync(plan, turn, reports, TestToken);
        var marker = await turn.GetAsync<FlowRun>();

        // Assert
        Assert.Equal(FlowState.Rejected, result.State);
        Assert.Equal(4, reports.Count);
        Assert.All(reports, step => Assert.Equal(marker!.Id, step.Run));
        Assert.Equal(marker!.Id, Assert.Single(result.StoppedAt).Run);
    }

    /// <summary>L3. A newer `FlowRun` on the same scope cancels the desks of the previous run. The previous call throws `OperationCanceledException`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_replacement_cancels_the_previous_desk_before_it_can_write()
    {
        // Arrange
        var pause = new PausedQuote();
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));
        var first = services.Runner().RunAsync(pause.Plan(), turn, ct: TestToken);
        await Reached(pause.Started.Task);
        var next = new CasePlan().Decide<Answer>(Writer);

        // Act
        var result = await services.Runner().RunAsync(next, turn, ct: TestToken);
        pause.Release.SetResult();

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        Assert.True(pause.Desk.Token.IsCancellationRequested);
        Assert.True(result.Settled);
        Assert.Equal("Van", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>L4. A run that finds a different `FlowRun` when it starts watching the scope gives up before seating anyone.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_replacement_between_save_and_watch_prevents_the_first_seat()
    {
        // Arrange
        var saved = Signal();
        var release = Signal();
        var store = new DealershipStore
        {
            AfterSave = fact => fact.Name == nameof(FlowRun) && saved.TrySetResult()
                ? release.Task : Task.CompletedTask
        };
        using var services = Services(store).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer);
        var reports = new Reports();
        var first = services.Runner().RunAsync(plan, turn, reports, TestToken);
        await Reached(saved.Task);

        // Act
        await services.Runner().RunAsync(new CasePlan(), turn, ct: TestToken);
        release.SetResult();

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        Assert.Empty(reports);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>L5. Replacing a run does not hide a failure thrown by a specialist.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_warehouse_failure_still_reaches_the_replaced_caller()
    {
        // Arrange
        var failure = new InvalidOperationException("Warehouse unavailable");
        var pause = new PausedQuote(failure);
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var first = services.Runner().RunAsync(pause.Plan(), turn, ct: TestToken);
        await Reached(pause.Started.Task);

        // Act
        await services.Runner().RunAsync(new CasePlan(), turn, ct: TestToken);
        pause.Release.SetResult();

        // Assert
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => first);
        Assert.Same(failure, error);
    }

    /// <summary>L6. `FlowRun` stays off specialist desks. Starting again keeps current decisions and their spent returns.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_new_marker_neither_changes_the_desk_nor_grants_another_revision()
    {
        // Arrange
        using var services = Services().With(Reviewer, desk => ReviewAsync(desk, "Review price"))
            .BuildServiceProvider();
        var turn = services.Open();
        var plan = Review();
        await services.Runner().RunAsync(plan, turn, ct: TestToken);
        var revised = await turn.GetAsync<Answer>();
        var reports = new Reports();

        // Act
        var result = await services.Runner().RunAsync(plan, turn, reports, TestToken);
        var cards = await turn.Desk(Writer).GetAllAsync();

        // Assert
        Assert.DoesNotContain(cards, card => card.Name == nameof(FlowRun));
        Assert.Empty(reports);
        Assert.Equal(revised!.Id, (await turn.GetAsync<Answer>())!.Id);
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        var stop = Assert.Single(result.StoppedAt);
        Assert.Equal(1, stop.Returns);
        var current = await turn.GetAsync<FlowRun>();
        Assert.Equal(current!.Id, stop.Run);
    }

    /// <summary>L7. `Flow.KeepAsync` keeps the same `FlowRun` through every refresh.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task Both_live_quotes_belong_to_the_same_run()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var screen = new QuoteScreen();
        var plan = new CasePlan().Decide<Answer>(Writer);
        var live = services.Runner().KeepAsync(plan, turn, screen, TestToken);
        await Reached(screen.First.Task);
        var first = await turn.GetAsync<FlowRun>();

        // Act
        await turn.Desk(Customer).PutAsync(new Request("Wagon"));
        await Reached(screen.Second.Task);
        var current = await turn.GetAsync<FlowRun>();
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal(first!.Id, current!.Id);
        Assert.Equal(first.Id, (await screen.First.Task).Run);
        Assert.Equal(first.Id, (await screen.Second.Task).Run);
    }

    /// <summary>L8. An idle `Flow.KeepAsync` throws `OperationCanceledException` when another run replaces it and does not start again.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task A_replaced_idle_watch_cannot_reclaim_the_turn()
    {
        // Arrange
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var flow = services.Runner();
        var plan = new CasePlan().Decide<Verdict>(Reviewer);
        var live = flow.KeepAsync(plan, turn, ct: TestToken);
        var before = await turn.GetAsync<FlowRun>();

        // Act
        GC.Collect();
        var replacement = await flow.RunAsync(plan, turn, ct: TestToken);
        var owner = Assert.Single(replacement.StoppedAt).Run;

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => Reached(live));
        Assert.NotEqual(before!.Id, owner);
        var current = await turn.GetAsync<FlowRun>();
        Assert.Equal(owner, current!.Id);
    }

    /// <summary>L9. A new `Flow.RunAsync` retires a busy `Flow.KeepAsync` and takes over the remaining work.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task An_immediate_quote_replaces_a_live_draft_in_progress()
    {
        // Arrange
        var pause = new PausedQuote();
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Coupe"));
        var flow = services.Runner();
        var live = flow.KeepAsync(pause.Plan(), turn, ct: TestToken);
        await Reached(pause.Started.Task);

        // Act
        var plan = new CasePlan().Decide<Answer>(Writer);
        var result = await flow.RunAsync(plan, turn, ct: TestToken);
        pause.Release.SetResult();

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => Reached(live));
        Assert.True(result.Settled);
        Assert.Equal("Coupe", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>L10. `FlowRun` is reserved. A plan cannot decide it or use it as a condition.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Decide))]
    public void The_marker_cannot_be_a_decision_or_a_condition()
    {
        // Arrange
        var plan = new CasePlan().Decide<Answer>(Writer);
        var key = new FactKey<string>(nameof(FlowRun));

        // Act
        var output = Assert.Throws<InvalidOperationException>(() => plan.Decide<FlowRun>(Reviewer));
        var input = Assert.Throws<InvalidOperationException>(() => plan.When(key, _ => true));

        // Assert
        Assert.Contains(nameof(FlowRun), output.Message);
        Assert.Contains(nameof(FlowRun), input.Message);
    }

    /// <summary>L11. A `FlowFile` cannot declare a fact named `FlowRun`.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void A_plan_file_cannot_open_the_run_marker_to_sales()
    {
        // Arrange
        const string text = """
            Plan: [{ Decide: Reply }]
            Specialists: { sales: {} }
            Facts:
              FlowRun: { From: buyer, Seen: { sales: "{value}" } }
              Reply: { By: sales }
            """;

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(text));

        // Assert
        var problem = Assert.Single(error.Errors);
        Assert.Equal(4, problem.Line);
        Assert.Contains(nameof(FlowRun), problem.Message);
    }

    /// <summary>L12. `Flow.RunAsync` checks its marker before returning a result, even if Focus has not yet notified the previous run of its replacement.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_visible_replacement_prevents_success_before_its_notification()
    {
        // Arrange
        var saved = Signal();
        var notify = Signal();
        var markers = 0;
        var store = new DealershipStore
        {
            AfterSave = fact => fact.Name == nameof(FlowRun) && ++markers == 2 && saved.TrySetResult()
                ? notify.Task : Task.CompletedTask
        };
        var pause = new PausedQuote();
        using var services = Services(store).BuildServiceProvider();
        var turn = services.Open();
        var flow = services.Runner();
        var first = flow.RunAsync(pause.Plan(), turn, ct: TestToken);
        await Reached(pause.Started.Task);

        // Act
        var next = flow.RunAsync(new CasePlan(), turn, ct: TestToken);
        await Reached(saved.Task);
        pause.Release.SetResult();
        var error = await Record.ExceptionAsync(() => Reached(first));
        notify.SetResult();
        await Reached(next);

        // Assert
        Assert.IsType<OperationCanceledException>(error);
    }

    private sealed class PausedQuote(Exception? failure = null)
    {
        internal readonly TaskCompletionSource Started = Signal();
        internal readonly TaskCompletionSource Release = Signal();
        internal Desk Desk = null!;

        internal CasePlan Plan() => new CasePlan().Decide(typeof(Answer), Writer, _ => new Specialist(Draft));

        private async Task Draft(Desk desk)
        {
            Desk = desk;
            Started.SetResult();
            await Release.Task;
            if (failure is not null)
            {
                throw failure;
            }

            await desk.PutAsync(new Answer("Old offer"));
        }
    }

    private sealed class QuoteScreen : IProgress<FlowStep>
    {
        internal readonly TaskCompletionSource<FlowStep> First = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<FlowStep> Second = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Report(FlowStep step)
        {
            if (step.State == FlowStepState.Decided && !First.TrySetResult(step))
            {
                Second.TrySetResult(step);
            }
        }
    }
}
