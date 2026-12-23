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
        // Arrange
        var thinking = Signal();
        var release = Signal();
        var desks = new List<WeakReference<Desk>>();
        var updates = Enumerable.Range(0, 102).Select(_ => Signal()).ToArray();
        using var services = Services()
            .With(Writer, desk => DraftWhenReleasedAsync(desk, desks, thinking, release.Task))
            .BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("0"));
        var plan = new CasePlan().Decide<Answer>(Writer);
        var live = services.Runner().KeepAsync(plan, turn, CompletionScreen(updates), TestToken);

        // Act
        await ChangeRequestsAsync(buyer, updates, thinking.Task, release);

        // Assert
        // Old desks can die while the current watch is still live.
        GC.Collect();
        Assert.DoesNotContain(desks.Take(90), reference => reference.TryGetTarget(out _));
        await buyer.PutAsync(new Request("101"));
        await Reached(updates[101].Task);
        Assert.Equal(103, desks.Count);
        Assert.Equal("101", (await turn.GetAsync<Answer>())!.Value!.Text);
        turn.Cancel();
        await Reached(live);
    }

    private static async Task ChangeRequestsAsync(
        Desk buyer,
        TaskCompletionSource[] updates,
        Task thinking,
        TaskCompletionSource release)
    {
        await Reached(updates[0].Task);
        await buyer.PutAsync(new Request("pending"));
        await Reached(thinking);
        await buyer.PutAsync(new Request("1"));
        release.SetResult();
        await Reached(updates[1].Task);
        for (var i = 2; i <= 100; i++)
        {
            await buyer.PutAsync(new Request(i.ToString()));
            await Reached(updates[i].Task);
        }
    }

    private static async Task DraftWhenReleasedAsync(
        Desk desk,
        List<WeakReference<Desk>> desks,
        TaskCompletionSource thinking,
        Task release)
    {
        // Let the previous model call unwind even when another request is already queued.
        await Task.Yield();
        desks.Add(new(desk));
        var text = (await desk.GetAsync<Request>())!.Value!.Text;
        if (text == "pending")
        {
            thinking.SetResult();
            await release;
        }

        await desk.PutAsync(new Answer(text));
    }

    private static Screen CompletionScreen(TaskCompletionSource[] updates)
    {
        var index = 0;
        return new Screen(step =>
        {
            if (step.State == FlowStepState.Decided)
            {
                updates[index++].SetResult();
            }
        });
    }

    /// <summary>K2. `Flow.KeepAsync` seats only the specialists affected by a change. A write that is on nobody's desk seats nobody.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task Only_the_consultant_reacts_to_a_changed_request()
    {
        // Arrange
        var office = new QuoteAfterClearance();
        using var services = office.Staff().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide<Escalation>("manager").Decide<Answer>(Writer);
        var buyer = turn.Desk(Customer);
        var live = services.Runner().KeepAsync(plan, turn, ct: TestToken);

        // Act
        await buyer.PutAsync(Topic, "internal");
        await buyer.PutAsync(new Request("Delivery"));
        await Reached(office.Changed.Task);
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal(1, office.Checks);
        Assert.Equal(2, office.Quotes);
        Assert.Equal("Delivery", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    private sealed class QuoteAfterClearance
    {
        internal int Quotes;
        internal int Checks;
        internal readonly TaskCompletionSource Changed = Signal();

        internal IServiceCollection Staff()
        {
            return Services().With("manager", async desk =>
            {
                Checks++;
                await desk.PutAsync(new Escalation(false));
            }).With(Writer, async desk =>
            {
                Quotes++;
                await DraftAsync(desk);
                if (Quotes == 2)
                {
                    Changed.TrySetResult();
                }
            });
        }
    }

    /// <summary>K3. `Flow.KeepAsync` whose plan spent its returns seats nobody until a change arrives from outside the plan.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task An_exhausted_quote_stays_stopped_until_the_buyer_changes_it()
    {
        // Arrange
        var office = new RejectTwice();
        using var services = office.Staff().BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(new Request("Coupe"));

        // Act
        var live = services.Runner().KeepAsync(Review(), turn, ct: TestToken);
        Assert.Equal(2, office.Reviews);
        Assert.False(live.IsCompleted);
        await buyer.PutAsync(new Request("Van"));
        await Reached(office.Refreshed.Task);
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal(3, office.Reviews);
    }

    private sealed class RejectTwice
    {
        internal int Reviews;
        internal readonly TaskCompletionSource Refreshed = Signal();

        internal IServiceCollection Staff()
        {
            return Services().With(Reviewer, async desk =>
            {
                Assert.True(++Reviews <= 3);
                if (Reviews < 3)
                {
                    await desk.PutAsync(new Remark($"Correction {Reviews}"));
                }

                var draft = await desk.GetAsync<Answer>();
                if (Reviews == 3)
                {
                    Assert.Contains("Van", draft!.Value!.Text);
                }

                await desk.PutAsync(new Verdict(Reviews == 3));
                if (Reviews == 3)
                {
                    Refreshed.SetResult();
                }
            });
        }
    }

    /// <summary>K4. `Flow.KeepAsync` continues when the decision it waits for is recorded, even if no other specialist sees that fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task A_persons_first_null_decision_releases_the_row_even_without_readers()
    {
        // Arrange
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
        var waiting = await flow.RunAsync(plan, turn, ct: TestToken);
        Assert.Equal(["manager", Reviewer], waiting.StoppedAt.Select(s => s.Who));

        // Act
        await turn.Desk("manager").PutAsync(new Escalation(false));
        var live = flow.KeepAsync(plan, turn, ct: TestToken);
        Assert.Null(await turn.GetAsync(Topic));
        await turn.Desk(Reviewer).PutAsync<Verdict>(null);
        await Reached(finished.Task);
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal("ready", (await turn.GetAsync(Topic))!.Value);
    }

    /// <summary>K5. `Flow.KeepAsync` takes into account the latest state of every change that arrives while the plan runs.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task A_change_after_the_first_condition_was_read_is_pending_for_the_next_pass()
    {
        // Arrange
        var pause = new SalesPause();
        var quoted = Signal();
        using var services = Services(pause.Store()).With(Writer, async desk =>
        {
            await DraftAsync(desk);
            quoted.SetResult();
        }).AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(Topic, "repair");
        await buyer.PutAsync(new Escalation(false));
        var plan = pause.Plan();

        // Act
        var live = services.Runner().KeepAsync(plan, turn, ct: TestToken);
        await Reached(pause.Reading.Task);
        // Both changes arrive after sales has already checked its condition.
        await buyer.PutAsync(Topic, "parts");
        await buyer.PutAsync(Topic, "sale");
        pause.Release.SetResult();

        // Assert
        await Reached(quoted.Task);
        turn.Cancel();
        await Reached(live);
        Assert.NotNull(await turn.GetAsync<Answer>());
    }

    private sealed class SalesPause
    {
        internal readonly TaskCompletionSource Reading = Signal();
        internal readonly TaskCompletionSource Release = Signal();
        private bool passedSales;

        internal CasePlan Plan() => new CasePlan()
            .Decide<Answer>(Writer).When(Topic, CheckTopic)
            .Decide<Verdict>(Reviewer).When<Escalation>(e => e.Needed);

        private bool CheckTopic(string topic)
        {
            passedSales = true;
            return topic == "sale";
        }

        internal DealershipStore Store() => new()
        {
            AfterRead = async fact =>
            {
                if (passedSales && fact.Name == nameof(Escalation) && Reading.TrySetResult())
                {
                    await Release.Task;
                }
            }
        };
    }

    /// <summary>K6. `Flow.KeepAsync` throws the failure of a specialist to its caller. Calling it again continues from the recorded decisions.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_host_restarts_a_failed_review_without_repeating_the_draft()
    {
        // Arrange
        var failure = new InvalidOperationException("Review unavailable");
        var checks = 0;
        var approved = Signal();
        using var services = Services().With(Reviewer, async desk =>
        {
            if (++checks == 1)
            {
                throw failure;
            }

            await ReviewAsync(desk);
            approved.SetResult();
        }).BuildServiceProvider();
        var turn = services.Open();
        var flow = services.Runner();

        // Act
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            flow.KeepAsync(Review(), turn, ct: TestToken)));
        var draft = await turn.GetAsync<Answer>();
        var live = flow.KeepAsync(Review(), turn, ct: TestToken);
        await Reached(approved.Task);
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal(2, checks);
        Assert.Equal(draft!.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
    }

    /// <summary>K7. Canceling the caller's token ends `Flow.KeepAsync` with `OperationCanceledException`. Canceling its scope ends it normally.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_caller_cancels_the_watch_but_closing_the_conversation_ends_it_normally()
    {
        // Arrange
        var thinking = Signal();
        var release = Signal();
        using var services = Services().With(Writer, async desk =>
        {
            thinking.SetResult();
            await release.Task;
            await DraftAsync(desk);
        }).AddPerson(Reviewer).BuildServiceProvider();
        var flow = services.Runner();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var idle = flow.KeepAsync(new CasePlan().Decide<Verdict>(Reviewer), services.Open(), ct: caller.Token);
        var turn = services.Open("busy");
        var busy = flow.KeepAsync(Review(), turn, ct: TestToken);
        await Reached(thinking.Task);

        // Act
        caller.Cancel();
        turn.Cancel();
        release.SetResult();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => idle);
        await Reached(busy);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>K8. `Flow.KeepAsync` seats a waiting specialist again when an input they took changes, including an input that was absent. A job whose data arrives later finishes this way.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.KeepAsync))]
    public async Task The_clerk_resumes_when_the_missing_stock_arrives()
    {
        // Arrange
        var office = new WaitForStock();
        using var services = office.Staff().BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().AtOnce(row => row.Decide<Answer>(Writer).Decide<Verdict>(Reviewer));
        var screen = office.Observe();

        // Act
        var live = services.Runner().KeepAsync(plan, turn, screen, TestToken);
        await Reached(office.Waiting.Task);
        await turn.Desk("warehouse").PutAsync(new Stock("Coupe"));
        await Reached(office.Ready.Task);
        turn.Cancel();
        await Reached(live);

        // Assert
        Assert.Equal(2, office.Seats);
        Assert.Equal(1, office.People);
        Assert.Equal("Coupe", (await turn.GetAsync<Answer>())!.Value!.Text);
    }

    private sealed class WaitForStock
    {
        internal readonly TaskCompletionSource Waiting = Signal();
        internal readonly TaskCompletionSource Ready = Signal();
        internal int Seats;
        internal int People;

        internal IServiceCollection Staff()
        {
            return Services().With(Writer, async desk =>
            {
                Seats++;
                if (await desk.GetAsync<Stock>() is { Value: { } stock })
                {
                    await desk.PutAsync(new Answer(stock.Model));
                }
            }).AddPerson(Reviewer);
        }

        internal Screen Observe() => new Screen(step =>
            {
                if (step.Who == Reviewer && step.State == FlowStepState.Waiting)
                {
                    People++;
                }

                if (step.Who == Writer && step.State == FlowStepState.Waiting)
                {
                    Waiting.TrySetResult();
                }

                if (step.State == FlowStepState.Decided)
                {
                    Ready.TrySetResult();
                }
            });
    }

    [SeenBy(Writer)]
    private sealed record Stock(string Model);

    private sealed class Screen(Action<FlowStep> report) : IProgress<FlowStep>
    {
        public void Report(FlowStep value) => report(value);
    }
}
