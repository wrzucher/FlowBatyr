using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class LeadRequirements
{
    /// <summary>L1. A lead supplies the one non-null version written under its typed answer key, alongside any unrelated outputs.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_lead_may_write_unrelated_decisions()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal).With(Writer, async desk =>
        {
            await desk.PutAsync(new Remark("Stock confirmed"));
            await desk.PutAsync(Reply, new Answer("Available"));
        }).BuildServiceProvider();

        // Act
        var result = await services.Runner().RunAsync(services.Open(), new CasePlan().Lead(Writer, Reply), TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Same(journal.For(result)[0].Written[1], result.Answer);
    }

    /// <summary>L2. A missing, withdrawn, repeated or incorrectly typed answer is rejected even when an earlier answer exists.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Invalid_answers_never_release_a_previous_draft()
    {
        // Arrange
        Func<Desk, Task>[] attempts =
        [
            _ => Task.CompletedTask,
            desk => desk.PutAsync(Reply, null),
            WriteTwiceAsync,
            desk => desk.PutAsync(new FactKey<string>(Reply.Name), "Wrong type")
        ];
        foreach (var attempt in attempts)
        {
            using var services = new ServiceCollection().AddFocusBatyr().AddFlowBatyr()
                .With(Writer, attempt).BuildServiceProvider();
            var turn = services.Open();
            if (attempt != attempts[^1])
            {
                await turn.Desk(Writer).PutAsync(Reply, new Answer("Previous"));
            }

            // Act
            var result = await services.Runner().RunAsync(turn, new CasePlan().Lead(Writer, Reply), TestToken);

            // Assert
            Assert.Equal(FlowState.NoAnswer, result.State);
            Assert.Equal(Writer, result.StoppedAt?.Who);
            Assert.Null(result.Answer);
        }
    }

    /// <summary>L3. Approval must cite exactly the current draft. A rejection may request a new draft within the attempt limit.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_corrected_draft_needs_its_own_approval()
    {
        // Arrange
        var drafts = 0;
        using var services = Services().WithJournal(out var journal)
            .With(Writer, desk => desk.PutAsync(new Answer($"Draft {++drafts}")))
            .With(Reviewer, async desk =>
            {
                var draft = await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(draft?.Value?.Text == "Draft 2"));
            }).BuildServiceProvider();
        var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 2);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.True(result.Settled);
        Assert.Equal(4, calls.Count);
        var corrected = Assert.Single(calls[2].Written);
        Assert.Same(corrected, result.Answer);
        Assert.Equal(corrected.Ref, Assert.Single(Assert.Single(calls[3].Written).BasedOn));
    }

    /// <summary>L4. Exhausted attempts keep every draft and review in the journal and release no answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task The_last_rejection_exhausts_the_limit()
    {
        // Arrange
        using var services = WithReviewer(out var journal, async desk =>
        {
            await desk.GetAsync(Reply);
            await desk.PutAsync(new Review(false, "Check stock"));
        });
        var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 3);

        // Act
        var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.Equal(FlowState.Rejected, result.State);
        Assert.Same(calls[^1], result.StoppedAt);
        Assert.Null(result.Answer);
        Assert.Equal(6, calls.Count);
        Assert.All(calls, call => Assert.Single(call.Written));
    }

    /// <summary>L5. Missing, null, repeated or unlinked reviews stop the plan without a retry.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_invalid_review_cannot_release_or_retry()
    {
        // Arrange
        Func<Desk, Task>[] reviews =
        [
            _ => Task.CompletedTask,
            desk => desk.PutAsync(new Review(true)),
            async desk =>
            {
                await desk.GetAsync(Reply);
                await desk.PutAsync<Review>(null);
            },
            async desk =>
            {
                await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(false));
                await desk.PutAsync(new Review(true));
            }
        ];
        foreach (var review in reviews)
        {
            using var services = WithReviewer(out var journal, review);
            var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 2);

            // Act
            var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

            // Assert
            Assert.Equal(FlowState.Unverified, result.State);
            Assert.Equal(Reviewer, result.StoppedAt?.Who);
            Assert.Null(result.Answer);
            Assert.Equal(2, journal.For(result).Count);
        }
    }

    /// <summary>L6. A review of a replacement or of two different drafts cannot approve the original answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Only_an_unambiguous_reference_can_approve_a_draft()
    {
        // Arrange
        foreach (var readOriginal in new[] { false, true })
        {
            using var services = WithReviewer(out var journal, async desk =>
            {
                if (readOriginal)
                {
                    await desk.GetAsync(Reply);
                }

                await desk.PutAsync(new Answer("Replacement"));
                await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(true));
            });
            var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 2);

            // Act
            var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

            // Assert
            Assert.Equal(FlowState.Unverified, result.State);
            Assert.Equal(Reviewer, result.StoppedAt?.Who);
            Assert.Null(result.Answer);
            Assert.Equal(2, journal.For(result).Count);
        }
    }

    /// <summary>L7. A failed or canceled reviewer cannot release an answer even after writing approval.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task Approval_before_failure_or_cancellation_never_releases_a_draft()
    {
        // Arrange
        foreach (var cancel in new[] { false, true })
        {
            using var services = WithReviewer(out var journal, async desk =>
            {
                await desk.GetAsync(Reply);
                await desk.PutAsync(new Review(true));
                if (cancel)
                {
                    desk.Cancel();
                    return;
                }

                throw new InvalidOperationException("Interrupted");
            });
            var plan = new CasePlan().Lead(Writer, Reply, Reviewer, 2);

            // Act
            var result = await services.Runner().RunAsync(services.Open(), plan, TestToken);

            // Assert
            Assert.Equal(cancel ? FlowState.Canceled : FlowState.Failed, result.State);
            Assert.Null(result.Answer);
            Assert.Single(journal.For(result)[1].Written);
        }
    }

    private static async Task WriteTwiceAsync(Desk desk)
    {
        await desk.PutAsync(new Answer("First"));
        await desk.PutAsync(new Answer("Second"));
    }

    private static ServiceProvider WithReviewer(out TestJournal journal, Func<Desk, Task> review) => Services()
        .WithJournal(out journal)
        .With(Writer, desk => desk.PutAsync(new Answer("Draft")))
        .With(Reviewer, review)
        .BuildServiceProvider();
}
