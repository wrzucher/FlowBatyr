using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FocusBatyr;
using static FlowBatyr.Tests.AiDisplays;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class JournalRequirements
{
    /// <summary>J1. A registered `IAiJournal` receives every attempt with the desk ID, the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task The_journal_preserves_each_attempt_and_its_usage()
    {
        // Arrange
        var model = new Model("{}", """{"model":"Van","price":20}""");
        var journal = new Journal();
        using var services = OfferDesk(model, journal);
        var turn = services.OpenForAi();
        await turn.Desk(Customer).PutAsync(new Request("Van"));

        // Act
        var run = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal([1, 2], journal.Select(call => call.Attempt));
        Assert.Equal([2, 4], journal.Select(call => call.Messages.Count));
        Assert.Equal(["{}", """{"model":"Van","price":20}"""], journal.Select(call => call.Answer));
        foreach (var call in journal)
        {
            Assert.Equal(Writer, call.Who);
            Assert.Equal("sales", call.Profile);
            Assert.Equal(run.Desk, call.Desk);
            Assert.Equal("Van", Assert.IsType<Card<string>>(Assert.Single(call.Cards)).Value);
            var sent = model.Calls[call.Attempt - 1].Messages;
            Assert.Equal(sent.Select(m => m.Role), call.Messages.Select(m => m.Role));
            Assert.Equal(sent.Select(m => m.Text), call.Messages.Select(m => m.Text));
            Assert.Equal(10, call.Usage!.InputTokenCount);
            Assert.Equal(4, call.Usage.OutputTokenCount);
            Assert.True(call.Duration >= TimeSpan.Zero);
        }
    }

    /// <summary>J1. A registered `IAiJournal` receives every attempt with the desk ID, the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task Each_attempt_has_its_own_schema_and_safe_options()
    {
        // Arrange
        var model = new Model("{}", """{"model":"Van","price":20}""");
        var journal = new Journal();
        using var services = OfferDesk(model, journal);
        var turn = services.OpenForAi();
        await turn.Desk(Customer).PutAsync(new Request("Van"));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        foreach (var call in journal)
        {
            Assert.Null(call.Model);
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
            AdditionalProperties = new() { ["state"] = "provider state" },
            RawRepresentationFactory = _ => "provider state"
        };

        return Services()
            .AddKeyedSingleton<IChatClient>("sales", model)
            .AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Offer>(Writer, profile: "sales", options: options, cards: [Inquiry])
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
            .AddAiSpecialist<Check>(Writer, cards: [Options]).BuildServiceProvider();
        var turn = services.OpenForAi();
        await turn.Desk("warehouse").PutAsync(new Catalog([new Car("A")], []));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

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

    /// <summary>J3. `IAiJournal` receives a failed or canceled call with its problem. The caller sees the failure and unknown usage is `null`.</summary>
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
        var turn = services.OpenForAi();

        // Act
        var callResult = await services.Runner().CallAsync(turn, Writer, TestToken);
        var error = Assert.IsType<InvalidOperationException>(callResult.Error);

        // Assert
        Assert.Same(failure, error);
        var call = Assert.Single(journal);
        Assert.Null(call.Answer);
        Assert.Null(call.Usage);
        Assert.Empty(call.Decisions);
        Assert.Equal(failure.Message, call.Problem);
    }

    /// <summary>J3. `IAiJournal` receives a failed or canceled call with its problem. The caller sees the failure and unknown usage is `null`.</summary>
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
        var turn = services.OpenForAi();

        // Act
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var run = services.Runner().CallAsync(turn, Writer, caller.Token);
        await Reached(started.Task);
        caller.Cancel();
        release.SetResult();
        Assert.Equal(CallState.Canceled, (await run).State);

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

    /// <summary>J4. `IAiJournal.StartedAsync` records the actual request before each model attempt. `RecordAsync` links its outcome by request ID, desk ID and attempt number, including cancellation.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.StartedAsync))]
    public async Task A_canceled_retry_preserves_both_requests_and_outcomes()
    {
        // Arrange
        var journal = new Journal();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var model = new Model
        {
            Respond = token =>
            {
                if (journal.Requests.Count == 2)
                {
                    caller.Cancel();
                    token.ThrowIfCancellationRequested();
                }

                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "{}")));
            }
        };
        using var services = OfferDesk(model, journal);
        var turn = services.OpenForAi();

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, caller.Token);

        // Assert
        Assert.Equal(CallState.Canceled, call.State);
        Assert.Equal([1, 2], journal.Requests.Select(request => request.Attempt));
        Assert.Equal([2, 4], journal.Requests.Select(request => request.Messages.Count));
        Assert.All(journal.Requests, request => Assert.Equal(call.Desk, request.Desk));
        Assert.All(journal.Requests, request => Assert.Null(request.State));
        Assert.Equal([1, 2], journal.Select(attempt => attempt.Attempt));
        Assert.All(journal, attempt => Assert.Equal(call.Desk, attempt.Desk));
        Assert.Equal(CallState.Failed, journal[0].State);
        Assert.Equal(CallState.Canceled, journal[1].State);
    }

    /// <summary>J5. If the second write of a split answer fails, the failed attempt and the call both retain the first recorded version.</summary>
    [FactAttribute]
    [Requirement<AiCall>(nameof(AiCall.Decisions))]
    public async Task The_journal_preserves_the_first_saved_part_after_a_write_failure()
    {
        // Arrange
        var model = new Model("""{"verdict":{"approved":true},"note":"Ready","choice":{"code":"A"},"remark":null,"explanation":"OK"}""");
        var journal = new Journal();
        using var services = Services().AddSingleton<IFactStore>(new InterruptedArchive())
            .AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Check>(Writer, cards: [Options]).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Import(Stored(new FactKey<Catalog>(nameof(Catalog)), new Catalog([new Car("A")], [])));

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var attempt = Assert.Single(journal);
        Assert.Equal(CallState.Failed, call.State);
        Assert.Equal(CallState.Failed, attempt.State);
        Assert.IsType<IOException>(call.Error);
        var saved = Assert.IsType<Fact<Verdict>>(Assert.Single(call.Written));
        Assert.Same(saved, Assert.Single(attempt.Decisions));
        Assert.Null(await turn.GetAsync(Sales.Note));
        Assert.Null(await turn.GetAsync<Choice>());
    }

    private sealed class InterruptedArchive : IFactStore
    {
        public Task SaveAsync<T>(ScopeAddress floor, Fact<T> fact, CancellationToken ct) =>
            fact.Name == Sales.Note.Name ? throw new IOException("Archive unavailable.") : Task.CompletedTask;

        public Task<IReadOnlyList<FactLookup>> FindManyAsync(IReadOnlyList<FactRef> requested, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
