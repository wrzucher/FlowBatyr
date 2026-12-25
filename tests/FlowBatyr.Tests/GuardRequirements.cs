using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class GuardRequirements
{
    /// <summary>P6. The runner checks every role, including the reviewer, before starting any paid work and without creating specialists.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_missing_reviewer_is_detected_before_resolving_the_author()
    {
        // Arrange
        var created = 0;
        using var services = Services().AddKeyedTransient<ISpecialist>(Writer, (_, _) =>
        {
            created++;
            return new Specialist(_ => Task.CompletedTask);
        }).BuildServiceProvider();
        var plan = new CasePlan().Call(Writer).Lead(Writer, Reply, Reviewer, 1);

        // Act
        var error = await Record.ExceptionAsync(() => services.Runner().RunAsync(services.Open(), plan, TestToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains(Reviewer, error.Message);
        Assert.Equal(0, created);
    }

    /// <summary>P7. A reviewed answer cannot accumulate. Invalid plans fail before calling the author.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_reviewed_answer_must_be_a_single_slot()
    {
        // Arrange
        using var services = Services()
            .With(Writer, desk => desk.PutAsync(new Answer("Draft")))
            .With(Reviewer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var turn = services.Open();
        turn.Declare(Reply.Name, many: true);
        var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 1);

        // Act
        var error = await Record.ExceptionAsync(() => services.Runner().RunAsync(turn, plan, TestToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains(Reply.Name, error.Message);
        Assert.Null(await turn.GetAsync(Reply));
    }

    /// <summary>P8. Editing the plan during a call cannot change the running sequence.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Editing_a_plan_affects_only_later_runs()
    {
        // Arrange
        var plan = new CasePlan().Call(Writer);
        using var services = Services().With(Writer, _ =>
        {
            plan.Call(Reviewer);
            return Task.CompletedTask;
        }).BuildServiceProvider();

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(Writer, Assert.Single(result.Calls).Who);
    }

    /// <summary>C10. After a call finishes, a retained desk cannot write more facts.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_specialist_cannot_keep_writing_after_its_call()
    {
        // Arrange
        Desk? retained = null;
        using var services = Services().With(Writer, desk =>
        {
            retained = desk;
            return Task.CompletedTask;
        }).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        Assert.NotNull(retained);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => retained.PutAsync(new Answer("Late")));
        Assert.Null(await turn.GetAsync(Reply));
    }

    /// <summary>L8. Cancellation between drafting and review prevents review and release.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_caller_can_stop_between_drafting_and_review()
    {
        // Arrange
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        using var services = Services()
            .AddSingleton<IProgress<Call>>(new StopAfterDraft(stop))
            .With(Writer, desk => desk.PutAsync(new Answer("Draft")))
            .With(Reviewer, _ => Task.CompletedTask)
            .BuildServiceProvider();
        var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 2);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, stop.Token);

        // Assert
        Assert.Equal(FlowState.Canceled, result.State);
        Assert.Equal(Writer, Assert.Single(result.Calls).Who);
        Assert.Null(result.Answer);
    }

    /// <summary>L9. `Call.ReviewOf` returns the verdict for a manual draft only when its exact version was reviewed successfully.</summary>
    [FactAttribute]
    [Requirement<Call>(nameof(Call.ReviewOf))]
    public async Task A_manual_draft_matches_only_its_own_review()
    {
        // Arrange
        using var services = Services().With(Reviewer, async desk =>
        {
            await desk.GetAsync(Reply);
            await desk.PutAsync(new Review(true));
        }).BuildServiceProvider();
        var turn = services.Open();
        var earlier = await turn.Desk(Writer).PutAsync(new Answer("Hatchback"));
        var edited = await turn.Desk(Writer).PutAsync(new Answer("Van"));

        // Act
        var call = await services.Runner().CallAsync(turn, Reviewer, TestToken);

        // Assert
        Assert.Null(call.ReviewOf(earlier));
        Assert.True(call.ReviewOf(edited)?.Approved);
    }

    private sealed class StopAfterDraft(CancellationTokenSource stop) : IProgress<Call>
    {
        public void Report(Call value) => stop.Cancel();
    }
}
