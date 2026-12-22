using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class JournalRequirements
{
    /// <summary>J1. A registered `IAiJournal` receives every attempt with the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task Every_attempt_preserves_its_cards_messages_usage_and_raw_reply()
    {
        // Sales corrects an incomplete offer.
        var model = new Model("{}", """{"model":"Van","price":20}""");
        var journal = new Journal();
        using var services = Services(projections: p => p.Show<Request>(Writer, r => r.Text))
            .AddKeyedSingleton<IChatClient>("sales", model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Offer>(Writer, model: "sales", options: new ChatOptions
            {
                Temperature = 0.4f, AdditionalProperties = new() { ["state"] = new object() },
                RawRepresentationFactory = _ => new object()
            }).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));

        // Review both calls after the quote is ready.
        await services.Runner().RunAsync(new CasePlan().Decide<Offer>(Writer), turn, ct: TestContext.Current.CancellationToken);

        // The first entry still has its original two messages.
        Assert.Equal([1, 2], journal.Select(call => call.Attempt));
        Assert.Equal([2, 4], journal.Select(call => call.Messages.Count));
        Assert.Equal(["{}", """{"model":"Van","price":20}"""], journal.Select(call => call.Answer));
        foreach (var call in journal)
        {
            Assert.Equal((Writer, "sales"), (call.Who, call.Model));
            Assert.Equal(new Card(nameof(Request), "Van"), Assert.Single(call.Cards));
            var sent = model.Calls[call.Attempt - 1].Messages;
            Assert.Equal(sent.Select(m => (m.Role, m.Text)), call.Messages.Select(m => (m.Role, m.Text)));
            var options = model.Calls[call.Attempt - 1].Options!;
            Assert.NotSame(options, call.Options);
            Assert.Equal(0.4f, call.Options.Temperature);
            Assert.IsType<ChatResponseFormatJson>(call.Options.ResponseFormat);
            Assert.Equal(options.ResponseFormat, call.Options.ResponseFormat);
            Assert.Null(call.Options.RawRepresentationFactory);
            Assert.Null(call.Options.AdditionalProperties);
            Assert.Equal(10, call.Usage!.InputTokenCount);
            Assert.Equal(4, call.Usage.OutputTokenCount);
            Assert.True(call.Duration >= TimeSpan.Zero);
        }
        Assert.NotSame(journal[0].Options, journal[1].Options);
    }

    /// <summary>J2. `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one.</summary>
    [FactAttribute]
    [Requirement<AiCall>(nameof(AiCall.Decisions))]
    public async Task Only_an_accepted_review_lists_the_versions_it_recorded()
    {
        // The first check is missing its verdict.
        var model = new Model("{}", """{"verdict":{"approved":true},"note":"Ready","choice":{"code":"A"},"remark":null,"explanation":"OK"}""");
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Check>(Writer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk("warehouse").PutAsync(new Catalog([new Car("A")], []));

        // Ask for the corrected review.
        await services.Runner().RunAsync(new CasePlan().Decide<Verdict>(Writer), turn, ct: TestContext.Current.CancellationToken);

        // Follow the journal IDs to the actual decisions.
        Assert.Empty(journal[0].Decisions);
        Assert.False(string.IsNullOrWhiteSpace(journal[0].Problem));
        Assert.Contains(journal[0].Problem!, model.Calls[1].Messages.Last().Text);
        Assert.Null(journal[1].Problem);
        var ids = journal[1].Decisions.Select(f => f.Id).ToHashSet();
        Assert.Equal(3, ids.Count);
        Assert.Contains((await turn.GetAsync<Verdict>())!.Id, ids);
        Assert.Contains((await turn.GetAsync(Sales.Note))!.Id, ids);
        Assert.Contains((await turn.GetAsync<Choice>())!.Id, ids);
    }

    /// <summary>J3. `IAiJournal` receives a failed or canceled call with its problem, and the failure still reaches the caller. Unknown usage is `null`.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task A_provider_failure_and_a_canceled_call_both_leave_evidence()
    {
        // The first call fails. The second holds until the caller withdraws.
        var failure = new InvalidOperationException("Provider unavailable");
        var started = Signal();
        var release = Signal();
        var attempts = 0;
        var model = new Model
        {
            Respond = async token =>
            {
                if (++attempts == 1) throw failure;
                started.SetResult();
                await release.Task;
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Missing cancellation");
            }
        };
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide(Sales.Reply, Writer);
        var ct = TestContext.Current.CancellationToken;

        // Reception tries again and then cancels.
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            services.Runner().RunAsync(plan, turn, ct: ct)));
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var run = services.Runner().RunAsync(plan, turn, ct: caller.Token);
        await Reached(started.Task);
        caller.Cancel();
        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

        // Neither call supplied an answer or usage.
        Assert.Equal(2, journal.Count);
        Assert.Equal(failure.Message, journal[0].Problem);
        Assert.All(journal, call =>
        {
            Assert.False(string.IsNullOrWhiteSpace(call.Problem));
            Assert.Null(call.Answer);
            Assert.Null(call.Usage);
            Assert.Empty(call.Decisions);
        });
    }
}
