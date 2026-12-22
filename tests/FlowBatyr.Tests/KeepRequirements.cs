using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class KeepRequirements
{
    /// <summary>K1. `Flow.KeepAsync` settles the plan and refreshes it after each change made outside the plan, until its token or its scope is canceled.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task Live_quotes_follow_the_buyer_and_release_old_desks()
    {
        // Hold one draft while the buyer changes the request again.
        var thinking = Signal();
        var release = Signal();
        var desks = new List<WeakReference<Desk>>();
        var updates = Enumerable.Range(0, 102).Select(_ => Signal()).ToArray();
        using var services = Services().With(Writer, async desk =>
        {
            // Let the previous model call unwind even when another request is already queued.
            await Task.Yield();
            desks.Add(new(desk));
            var text = (await desk.GetAsync<Request>())!.Value!.Text;
            if (text == "pending")
            {
                thinking.SetResult();
                await release.Task;
            }
            await desk.PutAsync(new Answer(text));
        }).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("0"));
        var index = 0;
        var screen = new Screen(step =>
        {
            if (step.State == FlowStepState.Decided) updates[index++].SetResult();
        });
        var live = services.Runner().KeepAsync(new CasePlan().Decide<Answer>(Writer), turn, screen,
            TestContext.Current.CancellationToken);

        // The canceled draft must never reach the screen.
        await Reached(updates[0].Task);
        await buyer.PutAsync(new Request("pending"));
        await Reached(thinking.Task);
        await buyer.PutAsync(new Request("1"));
        release.SetResult();
        await Reached(updates[1].Task);
        for (var i = 2; i <= 100; i++)
        {
            await buyer.PutAsync(new Request(i.ToString()));
            await Reached(updates[i].Task);
        }

        // Old desks can die while the conversation and its current watch remain live.
        GC.Collect();
        Assert.DoesNotContain(desks.Take(90), reference => reference.TryGetTarget(out _));
        await buyer.PutAsync(new Request("101"));
        await Reached(updates[101].Task);
        Assert.Equal(103, desks.Count);
        Assert.Equal("101", (await turn.GetAsync<Answer>())!.Value!.Text);
        turn.Cancel();
        await Reached(live);
    }

    /// <summary>K2. `Flow.KeepAsync` seats only the specialists affected by a change. A write that is on nobody's desk seats nobody.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task Only_the_consultant_reacts_to_a_changed_request()
    {
        // The manager's decision is independent of the buyer's words.
        var quotes = 0;
        var checks = 0;
        var changed = Signal();
        using var services = Services().With("manager", async desk =>
        {
            checks++;
            await desk.PutAsync(new Escalation(false));
        }).With(Writer, async desk =>
        {
            quotes++;
            await DraftAsync(desk);
            if (quotes == 2) changed.TrySetResult();
        }).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Escalation>("manager").Decide<Answer>(Writer);
        var buyer = turn.Desk(Customer);
        var live = services.Runner().KeepAsync(plan, turn, ct: TestContext.Current.CancellationToken);

        // A private topic is followed by a request the consultant sees.
        await buyer.PutAsync(Topic, "internal");
        await buyer.PutAsync(new Request("Delivery"));
        await Reached(changed.Task);
        turn.Cancel();
        await Reached(live);

        // The manager was left alone and only one new quote was needed.
        Assert.Equal((1, 2), (checks, quotes));
        Assert.Equal("Delivery", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    /// <summary>K3. `Flow.KeepAsync` whose plan spent its returns seats nobody until a change arrives from outside the plan.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task An_exhausted_quote_stays_stopped_until_the_buyer_changes_it()
    {
        // The supervisor leaves unlinked remarks. Only the live run knows the spent count.
        var reviews = 0;
        var refreshed = Signal();
        using var services = Services().With(Reviewer, async desk =>
        {
            Assert.True(++reviews <= 3);
            if (reviews < 3) await desk.PutAsync(new Remark($"Correction {reviews}"));
            var draft = await desk.GetAsync<Answer>();
            if (reviews == 3) Assert.Contains("Van", draft!.Value!.Text);
            await desk.PutAsync(new Verdict(reviews == 3));
            if (reviews == 3) refreshed.SetResult();
        }).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("Coupe"));

        // A second rejection spends the allowance. Only the next buyer request releases it.
        var live = services.Runner().KeepAsync(Review(), turn, ct: TestContext.Current.CancellationToken);
        Assert.Equal(2, reviews);
        Assert.False(live.IsCompleted);
        await buyer.PutAsync(new Request("Van"));
        await Reached(refreshed.Task);
        turn.Cancel();
        await Reached(live);

        // No extra review was triggered by the supervisor's own writes.
        Assert.Equal(3, reviews);
    }

    /// <summary>K4. `Flow.KeepAsync` continues when the decision it waits for is recorded, even if no other specialist sees that fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task A_persons_first_null_decision_releases_the_row_even_without_readers()
    {
        // Two people and a consultant share a row. Nobody reads the people's decisions.
        var finished = Signal();
        using var services = Services().AddPerson("manager").AddPerson(Reviewer)
            .With("dispatch", async desk =>
            {
                await desk.PutAsync(Topic, "ready");
                finished.SetResult();
            }).BuildServiceProvider();
        var plan = new CasePlan().AtOnce(row => row.Decide<Escalation>("manager")
            .Decide<Answer>(Writer).Decide<Verdict>(Reviewer)).Decide(Topic, "dispatch");
        var turn = services.Open();
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;
        var waiting = await flow.RunAsync(plan, turn, ct: ct);
        Assert.Equal(["manager", Reviewer], waiting.StoppedAt.Select(s => s.Who));

        // The last person deliberately records an empty verdict.
        await turn.Desk("manager").PutAsync(new Escalation(false));
        var live = flow.KeepAsync(plan, turn, ct: ct);
        Assert.Null(await turn.GetAsync(Topic));
        await turn.Desk(Reviewer).PutAsync<Verdict>(null);
        await Reached(finished.Task);
        turn.Cancel();
        await Reached(live);

        // Dispatch saw the row complete.
        Assert.Equal("ready", (await turn.GetAsync(Topic))!.Value);
    }

    /// <summary>K5. `Flow.KeepAsync` takes into account the latest state of every change that arrives while the plan runs.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task A_change_after_the_first_condition_was_read_is_pending_for_the_next_pass()
    {
        // Pause the last condition after the runner has passed the sales desk.
        var passedSales = false;
        var reading = Signal();
        var release = Signal();
        var store = new DealershipStore
        {
            AfterRead = async fact =>
            {
                if (passedSales && fact.Name == nameof(Escalation) && reading.TrySetResult())
                    await release.Task;
            }
        };
        var quoted = Signal();
        using var services = Services(store).With(Writer, async desk =>
        {
            await DraftAsync(desk);
            quoted.SetResult();
        }).AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(Topic, "repair");
        await buyer.PutAsync(new Escalation(false));
        var plan = new CasePlan().Decide<Answer>(Writer).When(Topic, value =>
        {
            passedSales = true;
            return value == "sale";
        }).Decide<Verdict>(Reviewer).When<Escalation>(e => e.Needed);

        // Neither condition is on a specialist's desk. Both writes land during the same read.
        var live = services.Runner().KeepAsync(plan, turn, ct: TestContext.Current.CancellationToken);
        await Reached(reading.Task);
        await buyer.PutAsync(Topic, "parts");
        await buyer.PutAsync(Topic, "sale");
        release.SetResult();

        // The final topic opens sales without a third message.
        await Reached(quoted.Task);
        turn.Cancel();
        await Reached(live);
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    /// <summary>K6. `Flow.KeepAsync` throws the failure of a specialist to its caller. Calling it again continues from the recorded decisions.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_host_restarts_a_failed_review_without_repeating_the_draft()
    {
        // The supervisor fails once.
        var failure = new InvalidOperationException("Review unavailable");
        var checks = 0;
        var approved = Signal();
        using var services = Services().With(Reviewer, async desk =>
        {
            if (++checks == 1) throw failure;
            await ReviewAsync(desk);
            approved.SetResult();
        }).BuildServiceProvider();
        var turn = services.Open();
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;

        // The host chooses when to reopen the review.
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            flow.KeepAsync(Review(), turn, ct: ct)));
        var draft = await turn.GetAsync<Answer>();
        var live = flow.KeepAsync(Review(), turn, ct: ct);
        await Reached(approved.Task);
        turn.Cancel();
        await Reached(live);

        // The supervisor approved the same draft on the second attempt.
        Assert.Equal(2, checks);
        Assert.Equal(draft!.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>K7. Canceling the caller's token ends `Flow.KeepAsync` with `OperationCanceledException`. Canceling its scope ends it normally.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_caller_cancels_the_watch_but_closing_the_conversation_ends_it_normally()
    {
        // One conversation is idle. The other is still drafting.
        var thinking = Signal();
        var release = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            thinking.SetResult();
            await release.Task;
            await DraftAsync(desk);
        }).AddPerson(Reviewer).BuildServiceProvider();
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var idle = flow.KeepAsync(new CasePlan().Decide<Verdict>(Reviewer), services.Open(), ct: caller.Token);
        var turn = services.Open("busy");
        var busy = flow.KeepAsync(Review(), turn, ct: ct);
        await Reached(thinking.Task);

        // The operator leaves the screen and the buyer closes the other conversation.
        caller.Cancel();
        turn.Cancel();
        release.SetResult();

        // Only the operator's call reports cancellation.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => idle);
        await Reached(busy);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>K8. `Flow.KeepAsync` seats a waiting specialist again when an input they took changes, including an input that was absent. A job whose data arrives later finishes this way.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_clerk_resumes_when_the_missing_stock_arrives()
    {
        // The clerk takes an empty slot. A person at the next desk takes nothing.
        var waiting = Signal();
        var ready = Signal();
        var seats = 0;
        var people = 0;
        using var services = Services().With(Writer, async desk =>
        {
            seats++;
            if (await desk.GetAsync<Stock>() is { Value: { } stock })
                await desk.PutAsync(new Answer(stock.Model));
        }).AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().AtOnce(row => row.Decide<Answer>(Writer).Decide<Verdict>(Reviewer));
        var screen = new Screen(step =>
        {
            if (step.Who == Reviewer && step.State == FlowStepState.Waiting) people++;
            if (step.Who == Writer && step.State == FlowStepState.Waiting) waiting.TrySetResult();
            if (step.State == FlowStepState.Decided) ready.TrySetResult();
        });

        // The warehouse supplies the missing car.
        var live = services.Runner().KeepAsync(plan, turn, screen, TestContext.Current.CancellationToken);
        await Reached(waiting.Task);
        await turn.Desk("warehouse").PutAsync(new Stock("Coupe"));
        await Reached(ready.Task);
        turn.Cancel();
        await Reached(live);

        // Only the clerk returned to work.
        Assert.Equal((2, 1), (seats, people));
        Assert.Equal("Coupe", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    [SeenBy(Writer)]
    private sealed record Stock(string Model);

    private sealed class Screen(Action<FlowStep> report) : IProgress<FlowStep>
    {
        public void Report(FlowStep value) => report(value);
    }
}
