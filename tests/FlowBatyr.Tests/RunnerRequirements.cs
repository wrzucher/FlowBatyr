using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class RunnerRequirements
{
    private static readonly FactKey<string> Rule = new();
    private static readonly FactKey<string> Summary = new();
    private static readonly FactKey<string> PrivateNote = new();
    private static readonly FactKey<Catalog> Cars = new(nameof(Catalog));
    private static readonly FactKey<Request> Voice = new();

    /// <summary>R1. `AiRunner.AskAsync&lt;T&gt;` returns a validated answer in one attempt by default. It takes the visible projected cards and leaves all writes to the caller, including properties marked with `[Put]`.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task Two_questions_at_one_desk_are_independent_and_neither_writes()
    {
        // Arrange
        var model = new Model("""{"verdict":{"approved":true}}""", """{"price":20,"discount":30}""");
        var journal = new Journal();
        var runner = new AiRunner(new Profiles(model), journal);
        using var services = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        var turn = services.GetRequiredService<Scope>();
        turn.Project(Writer, Summary, Rule, (text, view) =>
        {
            view.Show(text);
            return Task.CompletedTask;
        });
        var rule = turn.Desk(Customer);
        var version = await rule.PutAsync(Rule, "Check the lease.");
        await rule.PutAsync(PrivateNote, "Internal cost");
        var desk = turn.Desk(Writer, Rule, Summary, PrivateNote);

        // Act
        var answer = await runner.AskAsync<Recommendation>(desk);
        await Assert.ThrowsAsync<AiAnswerException>(() => runner.AskAsync<Quote>(desk));

        // Assert
        Assert.True(answer.Verdict.Approved);
        Assert.Empty(desk.Written);
        Assert.Null(await turn.GetAsync<Verdict>());
        Assert.Equal(version.Ref, Assert.Single(desk.Taken));
        CheckRequests(desk, model, journal);
    }

    private static void CheckRequests(Desk desk, Model model, Journal journal)
    {
        Assert.Equal(2, model.Calls.Count);
        Assert.Contains(model.Calls[0].Messages, message => message.Text.Contains("Check the lease."));
        Assert.DoesNotContain(model.Calls[0].Messages, message => message.Text.Contains("Internal cost"));
        Assert.Equal(2, journal.Count);
        Assert.NotEqual(journal[0].RequestId, journal[1].RequestId);
        Assert.All(journal, call => Assert.Equal(desk.Id, call.Desk));
    }

    /// <summary>R2. `AiRunner.AskAsync` returns plain text without requesting a schema. The profile provider sees the role, attempt, actual response shape and media types of the rendered request.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task The_profile_sees_the_rendered_voice_attachment_and_a_plain_text_request()
    {
        // Arrange
        var model = new Model("A van is available.");
        var profiles = new Profiles(model);
        var audio = new DataContent(new byte[] { 1, 2, 3 }, "audio/wav");
        using var services = new ServiceCollection().AddFocusBatyr().AddFlowBatyrAi()
            .AddSingleton<IAiProfileProvider>(profiles).BuildServiceProvider();
        var voiceNote = new FactKey<VoiceNote>("VoiceNote");
        var turn = services.GetRequiredService<Scope>();
        turn.Project(Writer, voiceNote, Rule, (text, view) =>
        {
            view.Show(new VoiceNote(text, audio));
            return Task.CompletedTask;
        });
        await turn.Desk(Customer).PutAsync(Rule, "Play the request.");
        var desk = turn.Desk(Writer, Rule, voiceNote);
        var runner = services.GetRequiredService<AiRunner>();

        // Act
        var answer = await runner.AskAsync(desk, [voiceNote], profile: "voice");

        // Assert
        Assert.Equal("A van is available.", answer);
        CheckVoiceProfile(Assert.Single(profiles.Requests));
        var call = Assert.Single(model.Calls);
        Assert.Null(call.Options?.ResponseFormat);
        Assert.Contains(audio, call.Messages.SelectMany(message => message.Contents));
        Assert.Empty(desk.Written);
    }

    /// <summary>S9. `IAiContentSource.ToAiContent` supplies media from a typed projected card for direct requests and specialists without registering a renderer.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task A_standalone_runner_renders_the_projected_value_without_an_explicit_key()
    {
        // Arrange
        var model = new Model("Received");
        var runner = new AiRunner(new Profiles(model));
        using var services = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        var turn = services.GetRequiredService<Scope>();
        var note = new FactKey<VoiceNote>("Memo");
        var audio = new DataContent(new byte[] { 1, 2, 3 }, "audio/wav");
        turn.Project(Writer, note, Rule, (text, view) =>
        {
            view.Show(new VoiceNote(text, audio));
            return Task.CompletedTask;
        });
        var version = await turn.Desk(Customer).PutAsync(Rule, "Voice caption");
        var desk = turn.Desk(Writer, Rule, note);

        // Act
        await runner.AskAsync(desk);

        // Assert
        var message = Assert.Single(Assert.Single(model.Calls).Messages);
        Assert.Equal("Voice caption", Assert.IsType<TextContent>(message.Contents[0]).Text);
        Assert.Same(audio, message.Contents[1]);
        Assert.Equal(version.Ref, Assert.Single(desk.Taken));
    }

    private static void CheckVoiceProfile(AiRequest request)
    {
        Assert.Equal(Writer, request.Who);
        Assert.Equal("voice", request.Profile);
        Assert.Equal(1, request.Attempt);
        Assert.False(request.Structured);
        Assert.Contains("audio/wav", request.MediaTypes);
    }

    /// <summary>R7. `AiRunner.AskAsync&lt;T&gt;` uses projected sources for `[OneOf]` constraints. Selecting cards explicitly opens deferred inputs and rejects raw facts.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task Only_the_projected_catalog_can_supply_the_allowed_codes()
    {
        // Arrange
        var model = new Model("""{"code":"missing"}""", """{"code":"van"}""");
        var runner = new AiRunner(new Profiles(model));
        using var services = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        var turn = services.GetRequiredService<Scope>();
        var catalog = Fact<Catalog>.Restore(
            new FactRef(Guid.NewGuid(), Cars.Name),
            new Catalog([new Car("van")], []),
            "stock",
            DateTimeOffset.UtcNow,
            []);
        turn.Import(Cars, _ => Task.FromResult<Fact<Catalog>?>(catalog));
        turn.Project(Writer, Summary, Rule, async (_, view) =>
        {
            var list = await view.ReadAsync(Cars);
            view.Show(list!.Value!.Cars[0].Code);
        });
        await turn.Desk(Customer).PutAsync(Rule, "Read stock");
        var desk = turn.Desk(Writer, Rule, Cars, Summary);
        Assert.Null(await turn.GetAsync(Cars));

        // Act
        await Assert.ThrowsAsync<FocusException>(() => runner.AskAsync<Choice>(desk, [Rule]));
        await Assert.ThrowsAsync<AiAnswerException>(() => runner.AskAsync<Choice>(desk, [Summary]));
        var choice = await runner.AskAsync<Choice>(desk, [Summary]);

        // Assert
        Assert.Equal("van", choice.Code);
        Assert.Equal(2, model.Calls.Count);
        Assert.Contains(catalog.Ref, desk.Taken);
        Assert.Empty(desk.Written);
    }

    /// <summary>R9. Profile selection accepts one or two attempts per request. An unsupported limit fails before the model is called.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task The_profile_is_selected_again_only_for_the_requested_second_attempt()
    {
        // Arrange
        var model = new Model("""{"price":50,"discount":90}""", """{"price":50,"discount":5}""");
        var profiles = new Profiles(model);
        var journal = new Journal();
        var runner = new AiRunner(profiles, journal);
        using var services = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        var desk = await OpenPriceDeskAsync(services);

        // Act
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => runner.AskAsync<Quote>(desk, maxAttempts: 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => runner.AskAsync(desk, maxAttempts: 3));
        var answer = await runner.AskAsync<Quote>(desk, maxAttempts: 2, profile: "pricing");

        // Assert
        Assert.Equal(5, answer.Discount);
        Assert.Equal(2, model.Calls.Count);
        Assert.Equal([1, 2], profiles.Requests.Select(request => request.Attempt));
        Assert.All(profiles.Requests, request => Assert.True(request.Structured));
        Assert.All(profiles.Requests, request => Assert.Equal("pricing", request.Profile));
        Assert.Equal(2, journal.Count);
        Assert.Equal([1, 2], journal.Select(call => call.Attempt));
        Assert.Empty(desk.Written);
    }

    private static async Task<Desk> OpenPriceDeskAsync(IServiceProvider services)
    {
        var turn = services.GetRequiredService<Scope>();
        turn.Project(Writer, Summary, Rule, (text, view) =>
        {
            view.Show(text);
            return Task.CompletedTask;
        });
        await turn.Desk(Customer).PutAsync(Rule, "Check the price.");
        return turn.Desk(Writer, Rule, Summary);
    }

    /// <summary>R11. A direct request with no rendered cards fails before profile selection. An unsupported projected type reports the missing renderer.</summary>
    [FactAttribute]
    [Requirement<AiRunner>(nameof(AiRunner.AskAsync))]
    public async Task Neither_an_empty_desk_nor_an_unrenderable_card_can_spend_a_request()
    {
        // Arrange
        var model = new Model();
        var profiles = new Profiles(model);
        var ai = new AiRunner(profiles);
        using var services = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        var turn = services.GetRequiredService<Scope>();
        turn.Project(Writer, Voice, Rule, (text, view) =>
        {
            view.Show(new Request(text));
            return Task.CompletedTask;
        });
        await turn.Desk(Customer).PutAsync(Rule, "Verify a quote.");
        var raw = turn.Desk(Writer, Rule);
        var typed = turn.Desk(Writer, Rule, Voice);

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => ai.AskAsync(raw));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ai.AskAsync<Offer>(typed, []));
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => ai.AskAsync(typed));

        // Assert
        Assert.Contains(Voice.Name, missing.Message);
        Assert.Empty(profiles.Requests);
        Assert.Empty(model.Calls);
        Assert.Empty(typed.Taken);
    }

    private sealed record Recommendation([property: Put] Verdict Verdict);

    private sealed class Profiles(Model model) : IAiProfileProvider
    {
        internal List<AiRequest> Requests { get; } = [];

        public Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(new AiProfile(model));
        }
    }
}
