using ControlBatyr.Requirements;
using FlowBatyr.Ai;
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
    public async Task The_journal_preserves_each_attempt_and_its_usage()
    {
        // Arrange
        var model = new Model("{}", """{"model":"Van","price":20}""");
        var journal = new Journal();
        using var services = OfferDesk(model, journal);
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));

        // Act
        await services.Runner().RunAsync(new CasePlan().Decide<Offer>(Writer), turn, ct: TestToken);

        // Assert
        Assert.Equal([1, 2], journal.Select(call => call.Attempt));
        Assert.Equal([2, 4], journal.Select(call => call.Messages.Count));
        Assert.Equal(["{}", """{"model":"Van","price":20}"""], journal.Select(call => call.Answer));
        foreach (var call in journal)
        {
            Assert.Equal(Writer, call.Who);
            Assert.Equal("sales", call.Model);
            Assert.Equal(new Card(nameof(Request), "Van"), Assert.Single(call.Cards));
            var sent = model.Calls[call.Attempt - 1].Messages;
            Assert.Equal(sent.Select(m => m.Role), call.Messages.Select(m => m.Role));
            Assert.Equal(sent.Select(m => m.Text), call.Messages.Select(m => m.Text));
            Assert.Equal(10, call.Usage!.InputTokenCount);
            Assert.Equal(4, call.Usage.OutputTokenCount);
            Assert.True(call.Duration >= TimeSpan.Zero);
        }
    }

    /// <summary>J1. A registered `IAiJournal` receives every attempt with the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task Each_attempt_has_its_own_schema_and_safe_options()
    {
        // Arrange
        var model = new Model("{}", """{"model":"Van","price":20}""");
        var journal = new Journal();
        using var services = OfferDesk(model, journal);
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));

        // Act
        await services.Runner().RunAsync(new CasePlan().Decide<Offer>(Writer), turn, ct: TestToken);

        // Assert
        foreach (var call in journal)
        {
            var options = model.Calls[call.Attempt - 1].Options!;
            Assert.NotSame(options, call.Options);
            Assert.Equal(0.4f, call.Options.Temperature);
            Assert.IsType<ChatResponseFormatJson>(call.Options.ResponseFormat);
            Assert.Equal(options.ResponseFormat, call.Options.ResponseFormat);
            Assert.Null(call.Options.RawRepresentationFactory);
            Assert.Null(call.Options.AdditionalProperties);
        }

        Assert.NotSame(journal[0].Options, journal[1].Options);
    }

    private static ServiceProvider OfferDesk(Model model, Journal journal)
    {
        var options = new ChatOptions
        {
            Temperature = 0.4f,
            AdditionalProperties = new() { ["state"] = new object() },
            RawRepresentationFactory = _ => new object()
        };

        return Services(projections: cards => cards.Show<Request>(Writer, request => request.Text))
            .AddKeyedSingleton<IChatClient>("sales", model)
            .AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Offer>(Writer, model: "sales", options: options)
            .BuildServiceProvider();
    }

    /// <summary>J2. `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one.</summary>
    [FactAttribute]
    [Requirement<AiCall>(nameof(AiCall.Decisions))]
    public async Task Only_an_accepted_review_lists_the_versions_it_recorded()
    {
        // Arrange
        var model = new Model("{}", """{"verdict":{"approved":true},"note":"Ready","choice":{"code":"A"},"remark":null,"explanation":"OK"}""");
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Check>(Writer).BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk("warehouse").PutAsync(new Catalog([new Car("A")], []));

        // Act
        await services.Runner().RunAsync(new CasePlan().Decide<Verdict>(Writer), turn, ct: TestToken);

        // Assert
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
    public async Task A_failed_call_retains_the_provider_error()
    {
        // Arrange
        var failure = new InvalidOperationException("Provider unavailable");
        var model = new Model { Respond = _ => throw failure };
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide(Sales.Reply, Writer);

        // Act
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            services.Runner().RunAsync(plan, turn, ct: TestToken));

        // Assert
        Assert.Same(failure, error);
        var call = Assert.Single(journal);
        Assert.Null(call.Answer);
        Assert.Null(call.Usage);
        Assert.Empty(call.Decisions);
        Assert.Equal(failure.Message, call.Problem);
    }

    /// <summary>J3. `IAiJournal` receives a failed or canceled call with its problem, and the failure still reaches the caller. Unknown usage is `null`.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task A_canceled_call_leaves_a_reason_in_the_journal()
    {
        // Arrange
        var started = Signal();
        var release = Signal();
        var model = HoldUntilCanceled(started, release.Task);
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        var turn = services.Open();
        var plan = new CasePlan().Decide(Sales.Reply, Writer);

        // Act
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var run = services.Runner().RunAsync(plan, turn, ct: caller.Token);
        await Reached(started.Task);
        caller.Cancel();
        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

        // Assert
        var call = Assert.Single(journal);
        Assert.Null(call.Answer);
        Assert.Null(call.Usage);
        Assert.Empty(call.Decisions);
        Assert.False(string.IsNullOrWhiteSpace(call.Problem));
    }

    private static Model HoldUntilCanceled(TaskCompletionSource started, Task release) =>
        new()
        {
            Respond = async token =>
            {
                started.SetResult();
                await release;
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Missing cancellation");
            }
        };
}
