using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class FileBindingRequirements
{
    private sealed record Advice(string Tires);

    private sealed record Limited([property: OneOf<Colors>] string Color);

    private sealed record Colors(string[] Available);

    /// <summary>F13. `Fields` needs a compatible typed key when the plan is built. An absent or incompatible binding reports the fact name and line.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void A_record_needs_a_binding_with_the_declared_fields()
    {
        // Arrange
        const string text = """
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Pick paint } }
            Facts:
              Finish: { By: stock, Fields: { Color: {} } }
            """;

        // Act
        var absent = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(text)));
        var wrong = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(text), [new FactKey<Advice>("Finish")]));
        var limited = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(text), [new FactKey<Limited>("Finish")]));

        // Assert
        Assert.Contains(limited.Errors, e => e.Line == 4 && e.Message.Contains("OneOf"));
        Assert.Contains(absent.Errors, e => e.Line == 4 && e.Message.Contains("Finish"));
        Assert.Contains(wrong.Errors, e => e.Line == 4 && e.Message.Contains("Finish"));
    }

    /// <summary>F14. `Flow.Build` rejects mixed commands, invalid review settings and a lead before the end of the plan.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void Building_rejects_invalid_commands_and_leads_before_execution()
    {
        // Arrange
        const string template = """
            Specialists: { sales: { How: Offer }, manager: { How: Check } }
            Facts: { Reply: { By: sales, Seen: { manager: "{value}" } } }
            Plan:
              - COMMAND
            """;
        string[] commands =
        [
            "Together: [sales, sales]",
            "Call: sales\n    Together: [sales]", "Lead: manager", "Lead: manager\n    Answer: Missing",
            "Lead: sales\n    Answer: Reply\n    Attempts: 2",
            "Lead: sales\n    Answer: Reply\n    Reviewer: manager\n    Attempts: 0",
            "Lead: sales\n    Answer: Reply\n    Reviewer: sales\n    Attempts: 1",
            "Lead: sales\n    Answer: Reply\n  - Call: sales"
        ];

        // Act
        var errors = commands.Select(command =>
            Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(template.Replace("COMMAND", command))))).ToArray();

        // Assert
        Assert.All(errors, error => Assert.Contains(error.Errors, item => item.Line >= 4));
    }

    /// <summary>F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task The_reviewer_checks_each_draft_and_the_lead_sees_the_rejection_comment()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Lead: sales, Answer: Reply, Reviewer: manager, Attempts: 2 }]
            Specialists: { sales: { How: Offer }, manager: { How: Check } }
            Facts: { Reply: { By: sales, Seen: { manager: "Draft {value}" } } }
            """));
        var model = new Model(
            """{"Reply":"First"}""",
            """{"approved":false,"comment":"Include tax."}""",
            """{"Reply":"With tax"}""",
            """{"approved":true,"comment":null}""");
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.True(result.Settled);
        Assert.Equal("With tax", Assert.IsType<Fact<string>>(result.Answer).Value);
        Assert.Equal(4, calls.Count);
        Assert.Contains("Draft First", model.Calls[1].Messages.Last().Text);
        Assert.Contains("Include tax.", model.Calls[2].Messages.Last().Text);
        var rejection = Assert.IsType<Fact<Review>>(Assert.Single(calls[1].Written));
        Assert.Contains(Assert.Single(calls[0].Written).Ref, rejection.BasedOn);
        Assert.Contains(rejection.Ref, Assert.Single(calls[2].Written).BasedOn);
        Assert.Contains(result.Answer!.Ref, Assert.Single(calls[3].Written).BasedOn);
    }

    /// <summary>F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task A_rejection_without_a_comment_still_asks_the_lead_to_revise()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Lead: sales, Answer: Reply, Reviewer: manager, Attempts: 2 }]
            Specialists: { sales: {}, manager: {} }
            Facts: { Reply: { By: sales, Seen: { manager: "{value}" } } }
            """));
        using var services = Services().AddFlowBatyrAi().BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);

        // Act
        var rejected = await turn.Desk("manager").PutAsync(new Review(false));
        var desk = turn.Desk("sales");
        var feedback = await desk.GetCardAsync(new FactKey<string>(nameof(Review)));

        // Assert
        Assert.Equal("Revise the previous reply.", feedback?.Value);
        Assert.Contains(rejected.Ref, desk.Taken);
    }

    /// <summary>F16. `PreparedFlow.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown.</summary>
    [FactAttribute]
    [Requirement<PreparedFlow>(nameof(PreparedFlow.OpenAsync))]
    public async Task The_sales_prompt_opens_only_its_own_inputs_and_keeps_both_messages()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: sales }]
            Specialists: { sales: { How: Reply }, manager: {} }
            Facts:
              Message: { From: buyer, Accumulates: true, Seen: { sales: "Buyer {value}" } }
              Cost: { From: inventory, Seen: { manager: "{value}" } }
              Price: { From: inventory, Seen: { sales: "Price {value}" } }
              Reply: { By: sales }
            """));
        var model = new Model("""{"Reply":"Available"}""");
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);
        var first = Source("Message", "Hello.");
        var second = Source("Message", "Price?");
        var price = Source("Price", "100");
        turn.Import(first);
        turn.Import(second);
        turn.Import(new FactKey<string>("Price"), _ => Task.FromResult<Fact<string>?>(price));
        turn.Import(new FactKey<string>("Cost"), _ => throw new InvalidOperationException("Private cost."));

        // Act
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        var reply = Assert.Single(Assert.Single(journal.For(result)).Written);
        Assert.Equal([first.Ref, second.Ref, price.Ref], reply.BasedOn.Where(r => r.Name != PreparedFlow.TextFact.Name));
        Assert.Contains("Price 100", Assert.Single(model.Calls).Messages.Last().Text);
    }

    private static Fact<string> Source(string name, string value) =>
        Fact<string>.Restore(new FactRef(Guid.NewGuid(), name), value, null, DateTimeOffset.UnixEpoch, []);

    /// <summary>F17. `PreparedFlow.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported.</summary>
    [FactAttribute]
    [Requirement<PreparedFlow>(nameof(PreparedFlow.OpenAsync))]
    public async Task An_invalid_floor_path_fails_before_importing_a_file_value()
    {
        // Arrange
        const string source = """
            Floors: { dealer: Showroom }
            Plan: [{ Call: sales }]
            Specialists: { sales: {} }
            Facts: { Hours: { Value: Open, Lives: dealer, Seen: { sales: "{value}" } } }
            """;
        var file = Flow.Build(FlowFile.Read(source), typeof(Showroom));
        using var services = Services().AddFlowBatyrAi().BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();
        var dealer = new Showroom("dealer");

        // Act
        await Assert.ThrowsAsync<FocusException>(() => file.OpenAsync(root, dealer, dealer));

        // Assert
        Assert.Null(await root.Open(dealer).GetAsync(PreparedFlow.TextFact));
        Assert.Null(await root.Open(dealer).GetAsync(new FactKey<string>("Hours")));
    }

    /// <summary>F18. A model specialist refuses to use a different file's instruction even if there are no cards to display.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task A_plan_cannot_use_another_files_instruction()
    {
        // Arrange
        const string original = """
            Plan: [{ Lead: sales, Answer: Reply }]
            Specialists: { sales: { How: Make an offer } }
            Facts: { Reply: { By: sales } }
            """;
        var opened = Flow.Build(FlowFile.Read(original));
        var edited = Flow.Build(FlowFile.Read(original.Replace("offer", "appointment")));
        var model = new Model("""{"Reply":"Unexpected"}""");
        using var services = Services().AddFlowBatyrAi().AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();
        await opened.OpenAsync(turn);

        // Act
        var result = await services.Runner().RunAsync(turn, edited.Plan, TestToken);

        // Assert
        Assert.Equal(FlowState.Failed, result.State);
        Assert.Empty(model.Calls);
        Assert.Null(await turn.GetAsync(Sales.Reply));
    }

    /// <summary>F19. Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task An_optional_record_and_an_optional_list_have_independent_null_branches()
    {
        // Arrange
        const string plan = """
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Suggest tires } }
            Facts:
              Advice: { By: stock, Optional: true, Fields: { Tires: {} } }
              Routes: { By: stock, Optional: true, Several: true, Options: { local: { Hint: Nearby } } }
            """;
        var file = Flow.Build(FlowFile.Read(plan), [new FactKey<Advice>("Advice")]);
        var model = new Model("""{"Advice":null,"Routes":null}""");
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Empty(Assert.Single(journal.For(result)).Written);
        var properties = ResponseProperties(model);
        var advice = properties.GetProperty("Advice").GetProperty("anyOf");
        var routes = properties.GetProperty("Routes").GetProperty("anyOf");
        Assert.Equal("string", advice[0].GetProperty("properties").GetProperty("Tires").GetProperty("type").GetString());
        Assert.Equal("null", advice[1].GetProperty("type").GetString());
        Assert.Equal("local", routes[0].GetProperty("items").GetProperty("enum")[0].GetString());
        Assert.Equal("null", routes[1].GetProperty("type").GetString());
    }

    private static System.Text.Json.JsonElement ResponseProperties(Model model)
    {
        var format = Assert.IsType<ChatResponseFormatJson>(model.Calls.First().Options!.ResponseFormat);
        return format.Schema!.Value.GetProperty("properties");
    }

    /// <summary>F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task An_empty_required_selection_cannot_save_an_earlier_decision()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Choose routes } }
            Facts:
              Reply: { By: stock }
              Routes: { By: stock, Several: true, Options: { local: { Hint: Nearby } } }
            """));
        const string empty = """{"Reply":"Ready","Routes":[]}""";
        var model = new Model(empty, empty);
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.Equal(1, ResponseProperties(model).GetProperty("Routes").GetProperty("minItems").GetInt32());
        Assert.Equal(FlowState.Failed, result.State);
        Assert.Empty(Assert.Single(journal.For(result)).Written);
        Assert.Null(await turn.GetAsync(Sales.Reply));
    }

    /// <summary>F21. `Flow.Build` reports a role template inside a field option at its source line instead of silently dropping it.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void The_editor_identifies_a_card_hidden_inside_a_field_option()
    {
        // Arrange
        const string plan = """
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Pick tires }, sales: {} }
            Facts:
              Advice:
                By: stock
                Fields:
                  Tires:
                    Options:
                      winter:
                        Hint: Snow
                        Seen:
                          sales: Offer winter tires
            """;

        // Act
        var error = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(plan), [new FactKey<Advice>("Advice")]));

        // Assert
        Assert.Contains(error.Errors, item => item.Line == 12 && item.Message.Contains("Advice.Tires"));
    }

    /// <summary>F22. The model adapter rejects a model record if deserialization loses a supplied field. No part of that answer is written.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task A_read_only_price_field_cannot_silently_lose_the_models_decision()
    {
        // Arrange
        const string plan = """
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Provide a price } }
            Facts:
              Reply: { By: stock }
              Quote: { By: stock, Fields: { Price: {} } }
            """;
        var file = Flow.Build(FlowFile.Read(plan), [new FactKey<FixedQuote>("Quote")]);
        const string price = """{"Reply":"Available","Quote":{"Price":"100"}}""";
        var model = new Model(price, price);
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.Equal(FlowState.Failed, result.State);
        Assert.Contains("Quote.Price", model.Calls.Last().Messages.Last().Text);
        Assert.Empty(Assert.Single(journal.For(result)).Written);
        Assert.Null(await turn.GetAsync(Sales.Reply));
    }

    private sealed class FixedQuote
    {
        public string Price { get; private set; } = "0";
    }
}
