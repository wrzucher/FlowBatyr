using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class ProgressRequirements
{
    /// <summary>C1. Canceling the caller's token cancels the desks of everyone seated by `Flow.RunAsync`, and the call throws `OperationCanceledException`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Caller_cancellation_reaches_the_active_desk()
    {
        // Pause the consultant just before saving.
        var seated = new TaskCompletionSource<Desk>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            seated.SetResult(desk);
            await resume.Task;
            await desk.PutAsync(new Answer("Ready"));
        }).BuildServiceProvider();
        var turn = services.Open();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var plan = new CasePlan().Decide<Answer>(Writer);

        // Reception withdraws the request.
        var run = services.Runner().RunAsync(plan, turn, ct: caller.Token);
        var desk = await seated.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        caller.Cancel();
        resume.SetResult();

        // No late quote reaches the buyer.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.True(desk.Token.IsCancellationRequested);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>C2. Canceling the scope ends `Flow.RunAsync` with `OperationCanceledException`, and nothing is recorded after it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Closing_the_turn_prevents_a_late_offer()
    {
        // Pause the consultant just before saving.
        var seated = new TaskCompletionSource<Desk>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            seated.SetResult(desk);
            await resume.Task;
            await desk.PutAsync(new Answer("Ready"));
        }).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Answer>(Writer);

        // The dealership closes the conversation.
        var run = services.Runner().RunAsync(plan, turn, ct: TestContext.Current.CancellationToken);
        var desk = await seated.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        turn.Cancel();
        resume.SetResult();

        // No late quote reaches the buyer.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.True(desk.Token.IsCancellationRequested);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>C3. `Flow.RunAsync` reports each seat to `IProgress&lt;FlowStep&gt;` before the specialist starts and after the specialist finishes, with the fact, the name, and the outcome.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_screen_receives_the_assignment_before_work_and_the_outcome_afterwards()
    {
        // The screen is visible to the consultant.
        var screen = new Reports();
        using var services = Services().With(Writer, desk =>
        {
            Assert.Equal(FlowStepState.Seated, Assert.Single(screen).State);
            return DraftAsync(desk);
        }).BuildServiceProvider();

        // Prepare an offer.
        await services.Runner().RunAsync(new CasePlan().Decide<Answer>(Writer), services.Open(), screen, ct: TestContext.Current.CancellationToken);

        // Both updates identify the same desk.
        Assert.Equal([FlowStepState.Seated, FlowStepState.Decided], screen.Select(s => s.State));
        Assert.All(screen, step => Assert.Equal((Writer, nameof(Answer)), (step.Who, step.Fact)));
    }

    /// <summary>C4. `FlowStep.Because` names the unseen facts that caused a repeated seat, and `FlowStep.Returns` counts the returns spent by the step.</summary>
    [FactAttribute]
    [Requirement<FlowStep>(nameof(FlowStep.Because))]
    public async Task Each_revision_reports_the_new_remark_and_the_spent_allowance()
    {
        // The supervisor requests two corrections.
        var checks = 0;
        using var services = Services().With(Reviewer, desk =>
            ReviewAsync(desk, ++checks <= 2 ? $"Correction {checks}" : null)).BuildServiceProvider();
        var screen = new Reports();

        // Watch the consultant revise the quote.
        await services.Runner().RunAsync(Review(2), services.Open(), screen, ct: TestContext.Current.CancellationToken);

        // Each completed revision spends exactly one return.
        var drafts = screen.Where(s => s.Who == Writer && s.State == FlowStepState.Decided).ToArray();
        Assert.Equal([0, 1, 2], drafts.Select(s => s.Returns));
        Assert.Empty(drafts[0].Because);
        Assert.All(drafts.Skip(1), step => Assert.Equal(nameof(Remark), Assert.Single(step.Because)));
    }
}
