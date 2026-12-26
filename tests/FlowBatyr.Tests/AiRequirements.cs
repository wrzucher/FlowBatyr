using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FocusBatyr;
using static FlowBatyr.Tests.AiDisplays;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class AiRequirements
{
    /// <summary>S1. `AddAiSpecialist` with a text key sends the instruction and selected cards, requests a JSON object with a nonempty `text` field and writes that text.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_consultant_reads_named_cards_and_records_a_nonempty_reply()
    {
        // Arrange
        var model = new Model("""{"text":"  "}""", """{"text":"Available today"}""");
        using var services = Services()
            .AddSingleton<IChatClient>(model).AddAiSpecialist(Writer, Sales.Reply, "Answer briefly.", cards: [Inquiry])
            .BuildServiceProvider();
        var turn = services.OpenForAi();
        var request = await turn.Desk(Customer).PutAsync(new Request("Coupe"));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var format = Assert.IsType<ChatResponseFormatJson>(model.Calls.First().Options!.ResponseFormat);
        Assert.Equal("string", format.Schema!.Value.GetProperty("properties").GetProperty("text").GetProperty("type").GetString());
        var messages = model.Calls.First().Messages;
        Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(m => m.Role));
        Assert.Equal("Answer briefly.", messages[0].Text);
        Assert.Contains("Inquiry: Coupe", messages[1].Text);
        var reply = await turn.GetAsync(Sales.Reply);
        Assert.Equal("Available today", reply!.Value);
        Assert.Equal(request.Id, Assert.Single(reply.BasedOn, f => f.Name == nameof(Request)).Id);
    }

    /// <summary>S2. `AddAiSpecialist&lt;T&gt;` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_offer_description_and_schema_produce_a_typed_offer()
    {
        // Arrange
        var model = new Model("""{"model":"Van","price":20}""");
        var options = new ChatOptions { Temperature = 0.2f };
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Offer>(Writer, options: options).BuildServiceProvider();
        var turn = services.OpenForAi();

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var call = Assert.Single(model.Calls);
        Assert.Equal("Choose a car for this buyer.", call.Messages[0].Text);
        var format = Assert.IsType<ChatResponseFormatJson>(call.Options!.ResponseFormat);
        var fields = format.Schema!.Value.GetProperty("properties");
        Assert.Equal("Model on offer", fields.GetProperty("model").GetProperty("description").GetString());
        Assert.Equal("integer", fields.GetProperty("price").GetProperty("type").GetString());
        Assert.Equal(options.Temperature, call.Options.Temperature);
        Assert.Null(options.ResponseFormat);
        Assert.Equal(new Offer("Van", 20), (await turn.GetAsync<Offer>())!.Value);
    }

    /// <summary>S3. With `[Put]` on properties of `T`, `AddAiSpecialist&lt;T&gt;` records each marked non-null property as its own fact and does not record `T`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_whole_review_is_checked_before_any_marked_property_is_written()
    {
        // Arrange
        const string invalid = """{"verdict":{"approved":false},"note":"Wrong","choice":{"code":"X"},"remark":null,"explanation":"Internal"}""";
        const string valid = """{"verdict":{"approved":true},"note":"Ready","choice":{"code":"A"},"remark":null,"explanation":"Internal"}""";
        var journal = new Journal();
        var model = new Model(invalid, valid);
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Check>(Writer, cards: [Options]).BuildServiceProvider();
        var turn = services.OpenForAi();
        await turn.Desk("warehouse").PutAsync(new Catalog([new Car("A")], []));
        journal.BeforeRecord = call => CheckFirstAttemptAsync(call, turn);

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(2, model.Calls.Count);
        Assert.True((await turn.GetAsync<Verdict>())!.Value!.Approved);
        Assert.Equal("Ready", (await turn.GetAsync(Sales.Note))!.Value);
        Assert.Equal("A", (await turn.GetAsync<Choice>())!.Value!.Code);
        Assert.Null(await turn.GetAsync<Check>());
        Assert.Null(await turn.GetAsync<Remark>());
        Assert.Null(await turn.GetAsync<string>());
    }

    private static async Task CheckFirstAttemptAsync(AiCall call, FocusBatyr.Scope turn)
    {
        if (call.Attempt != 1)
        {
            return;
        }

        Assert.Null(await turn.GetAsync<Verdict>());
        Assert.Null(await turn.GetAsync(Sales.Note));
        Assert.Null(await turn.GetAsync<Choice>());
    }

    /// <summary>S4. `AddAiSpecialist&lt;T&gt;` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_nested_shortlist_schema_follows_the_current_catalog_keys()
    {
        // Arrange
        var model = new Model("""{"cars":[{"code":"Coupé"}]}""", """{"cars":[{"code":"Van"}]}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist<Shortlist>(Writer, cards: [Options])
            .BuildServiceProvider();
        var turn = services.OpenForAi();
        var warehouse = turn.Desk("warehouse");

        // Act
        foreach (var code in new[] { "Coupé", "Van" })
        {
            await warehouse.PutAsync(new Catalog([new Car(code)], ["Blue"]));
            await services.Runner().CallAsync(turn, Writer, TestToken);
        }

        // Assert
        Assert.Equal(2, model.Calls.Count);
        Assert.Equal("Coupé", OnlyCarCode(model.Calls[0].Options!));
        Assert.Equal("Van", OnlyCarCode(model.Calls[1].Options!));
    }

    private static string? OnlyCarCode(ChatOptions options)
    {
        var format = Assert.IsType<ChatResponseFormatJson>(options.ResponseFormat);
        var items = format.Schema!.Value.GetProperty("properties").GetProperty("cars").GetProperty("items");
        var codes = items.GetProperty("properties").GetProperty("code").GetProperty("enum");
        return Assert.Single(codes.EnumerateArray()).GetString();
    }

    /// <summary>S5. `AddAiSpecialist&lt;T&gt;` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_consultant_gets_one_correction_with_the_bad_value_and_allowed_codes()
    {
        // Arrange
        var model = new Model("""{"code":"X"}""", """{"code":"B"}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist<Choice>(Writer, cards: [Options])
            .BuildServiceProvider();
        var turn = services.OpenForAi();
        await turn.Desk("warehouse").PutAsync(new Catalog([new Car("A"), new Car("B")], []));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(2, model.Calls.Count);
        var messages = model.Calls.Last().Messages;
        Assert.Equal(ChatRole.Assistant, messages[^2].Role);
        Assert.Equal("""{"code":"X"}""", messages[^2].Text);
        Assert.Equal(ChatRole.User, messages[^1].Role);
        Assert.Contains("code", messages[^1].Text);
        Assert.Contains("'X'", messages[^1].Text);
        Assert.Contains("A, B", messages[^1].Text);
        Assert.Equal("B", (await turn.GetAsync<Choice>())!.Value!.Code);
    }

    /// <summary>S6. A second invalid answer fails the call with `AiAnswerException` and records nothing.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Two_invalid_offers_leave_the_desk_without_a_decision()
    {
        // Arrange
        var model = new Model("{", """{"model":"Van"}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist<Offer>(Writer)
            .BuildServiceProvider();
        var turn = services.OpenForAi();

        // Act
        var callResult = await services.Runner().CallAsync(turn, Writer, TestToken);
        var error = Assert.IsType<AiAnswerException>(callResult.Error);

        // Assert
        Assert.Contains("price", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, model.Calls.Count);
        Assert.Null(await turn.GetAsync<Offer>());
    }

    /// <summary>S7. `AddAiSpecialist&lt;T&gt;` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_discount_above_the_price_is_returned_to_the_consultant()
    {
        // Arrange
        var model = new Model("""{"price":10,"discount":12}""", """{"price":10,"discount":2}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist<Quote>(Writer)
            .BuildServiceProvider();
        var turn = services.OpenForAi();

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Contains("Discount exceeds the price.", model.Calls.Last().Messages.Last().Text);
        Assert.Equal(new Quote(10, 2), (await turn.GetAsync<Quote>())!.Value);
    }

    /// <summary>S8. `AddAiSpecialist` uses the `IChatClient` registered under the profile name by default. An absent name fails the call, and no other model is called.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Only_the_named_model_can_answer_for_the_dealer()
    {
        // Arrange
        var other = new Model("Other");
        var approved = new Model("""{"text":"Approved"}""");
        using var services = Services().AddSingleton<IChatClient>(other).AddKeyedSingleton<IChatClient>("sales", approved)
            .AddAiSpecialist(Writer, Sales.Reply, profile: "sales")
            .AddAiSpecialist(Reviewer, Sales.Note, profile: "missing").BuildServiceProvider();
        var turn = services.OpenForAi();

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);
        var failed = await services.Runner().CallAsync(turn, Reviewer, TestToken);
        Assert.IsType<InvalidOperationException>(failed.Error);

        // Assert
        Assert.Single(approved.Calls);
        Assert.Empty(other.Calls);
        Assert.Equal("Approved", (await turn.GetAsync(Sales.Reply))!.Value);
        Assert.Null(await turn.GetAsync(Sales.Note));
    }

    /// <summary>S9. `AddAiContent&lt;T&gt;` renders media from the typed display value of a selected card.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_buyers_audio_travels_with_its_card()
    {
        // Arrange
        var audio = new DataContent(new byte[] { 1, 2, 3 }, "audio/wav");
        var model = new Model("""{"text":"Heard"}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist(Writer, Sales.Reply, cards: [Voice])
            .AddAiContent<Request>(value => [new TextContent(value.Text), audio]).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Project(Writer, Voice, Rule, async (_, view) =>
        {
            view.Show((await view.ReadAsync(Input))!.Value!);
        });
        await turn.Desk(Customer).PutAsync(new Request("Voice note"));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var message = Assert.Single(Assert.Single(model.Calls).Messages);
        Assert.Contains("Voice note", message.Text);
        Assert.Same(audio, message.Contents.Last());
    }

    /// <summary>S10. Cancellation of the desk reaches the model call, and a late answer records nothing.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_late_model_reply_cannot_escape_the_canceled_desk()
    {
        // Arrange
        var called = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = Signal();
        var model = new Model
        {
            Respond = async token =>
            {
                called.SetResult(token);
                await release.Task;
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Late"));
            }
        };
        using var services = Services().AddSingleton<IChatClient>(model).AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var turn = services.OpenForAi();

        // Act
        var run = services.Runner().CallAsync(turn, Writer, caller.Token);
        await Reached(called.Task);
        caller.Cancel();
        release.SetResult();

        // Assert
        Assert.Equal(CallState.Canceled, (await run).State);
        Assert.True((await called.Task).IsCancellationRequested);
        Assert.Null(await turn.GetAsync(Sales.Reply));
    }

    /// <summary>S11. An AI specialist never renders raw source fields or attaches media from a hidden card.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Only_projected_words_and_visible_media_reach_the_consultant()
    {
        // Arrange
        var model = new Model("""{"text":"Ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiContent<Request>(_ => [new TextContent("Hidden attachment")])
            .AddAiSpecialist(Writer, Sales.Reply, cards: [History, Voice]).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Project(Writer, Voice, Rule, (_, _) => Task.CompletedTask);
        turn.Project(Writer, History, Rule, async (_, view) =>
        {
            await view.ReadAsync(Input);
            view.Show("Offer delivery");
        });
        await turn.Desk(Customer).PutAsync(new Request("Private wording"));
        await turn.Desk(Reviewer).PutAsync(new Remark("Internal"));

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var message = Assert.Single(Assert.Single(model.Calls).Messages);
        Assert.Single(message.Contents);
        Assert.Equal("History: Offer delivery", message.Text.Trim());
    }

    /// <summary>S12. `AddAiSpecialist&lt;T&gt;` ignores a field that `T` does not have. A missing required field is an invalid answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_model_can_correct_a_missing_price_and_include_extra_fields()
    {
        // Arrange
        var model = new Model("""{"model":"Van"}""", """{"model":"Van","price":20,"extra":true}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Offer>(Writer).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(2, model.Calls.Count);
        Assert.Equal(new Offer("Van", 20), Assert.IsType<Fact<Offer>>(Assert.Single(call.Written)).Value);
    }

    private static readonly FactKey<decimal?> Price = new();

    private sealed record Rate([property: Put(typeof(AiRequirements), nameof(Price))] decimal? Price);

    /// <summary>S13. A nullable value marked with `[Put]` can target a matching nullable fact key. A null value skips the write.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_nullable_price_keeps_its_declared_type_and_skips_empty_values()
    {
        // Arrange
        var model = new Model("""{"price":19.75}""", """{"price":null}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Rate>(Writer).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var priced = await services.Runner().CallAsync(turn, Writer, TestToken);
        var empty = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(19.75m, Assert.IsType<Fact<decimal?>>(Assert.Single(priced.Written)).Value);
        Assert.Equal(CallState.Completed, empty.State);
        Assert.Empty(empty.Written);
    }

    private sealed record Quantity([property: System.ComponentModel.DataAnnotations.Range(1, 12)] int Count);

    private sealed record Order([property: Put] Verdict Verdict, [property: Put] Quantity Quantity);

    /// <summary>S14. Invalid annotations on a nested answer prevent all split writes until the model corrects the answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Invalid_order_details_block_every_part_of_the_answer()
    {
        // Arrange
        var model = new Model(
            """{"verdict":{"approved":false},"quantity":{"count":0}}""",
            """{"verdict":{"approved":true},"quantity":{"count":2}}""");
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist<Order>(Writer).BuildServiceProvider();
        var turn = services.Open();

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Empty(journal[0].Decisions);
        Assert.Equal(CallState.Failed, journal[0].State);
        Assert.Equal(2, call.Written.Count);
        Assert.Equal(2, (await turn.GetAsync<Quantity>())!.Value!.Count);
    }

    /// <summary>S15. A request with no displayed cards includes a short user message without reading other visible inputs.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task An_empty_display_has_a_nonempty_user_message()
    {
        // Arrange
        var model = new Model("""{"text":"Ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Import(Input, _ => throw new InvalidOperationException());

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        var message = Assert.Single(Assert.Single(model.Calls).Messages);
        Assert.Equal(ChatRole.User, message.Role);
        Assert.False(string.IsNullOrWhiteSpace(message.Text));
        Assert.Empty(call.Taken);
    }
}
