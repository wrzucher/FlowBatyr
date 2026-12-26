using ControlBatyr.Requirements;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class DefinitionRequirements
{
    /// <summary>F23. `FlowFile.Read` returns a definition without resolving names, binding types, checking templates or building a plan.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void A_draft_can_be_read_before_its_roles_types_and_templates_are_resolved()
    {
        // Arrange
        const string draft = """
            Floors: { site: Showroom }
            Plan: [{ Call: missing }]
            Specialists: { sales: {} }
            Facts:
              Paint: { From: buyer, Fields: [Color], Seen: { sales: "{Shade}" } }
            """;

        // Act
        var definition = FlowFile.Read(draft);

        // Assert
        Assert.Equal("Showroom", Assert.Single(definition.Floors).TypeName);
        Assert.Equal("missing", Assert.Single(definition.Plan).Call);
        var paint = Assert.Single(definition.Facts);
        Assert.Equal("buyer", paint.From);
        Assert.Equal("{Shade}", Assert.Single(paint.Seen).Text);
        var error = Assert.Throws<FlowDefinitionException>(() => Flow.Build(definition));
        Assert.Contains(error.Errors, e => e.Line == 1 && e.Message.Contains("Showroom"));
        Assert.Contains(error.Errors, e => e.Line == 2 && e.Message.Contains("missing"));
        Assert.Contains(error.Errors, e => e.Line == 5 && e.Message.Contains("Shade"));
        Assert.Contains(error.Errors, e => e.Line == 5 && e.Message.Contains("typed key"));
    }

    /// <summary>F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void Unsupported_words_and_malformed_commands_are_reported_before_building()
    {
        // Arrange
        const string draft = """
            Plan:
              - Decide: Reply
              - When: yes
              - Require: yes
              - Returns: 1
              - Cal: sales
              - Together: sales
              - Attempts: many
            """;

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(draft));

        // Assert
        Assert.Equal(Enumerable.Range(2, 7), error.Errors.Select(e => e.Line).Distinct());
        Assert.Contains(error.Errors, e => e.Line == 6 && e.Message.Contains("Did you mean 'Call'"));
    }

    /// <summary>F25. `Flow.Build` accepts a definition created in code. Application specialists can use initial values and projections without model services.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task A_programmatic_specialist_uses_the_same_cards_from_code_and_from_a_file()
    {
        // Arrange
        var definition = new FlowDefinition
        {
            Specialists = [new("sales")],
            Facts =
            [
                new("Price") { Value = ["100"], Seen = [new("sales", "Price {value}")] },
                new("Reply") { By = "sales" }
            ],
            Plan = [new() { Lead = "sales", Answer = "Reply" }]
        };
        const string yaml = """
            Specialists: { sales: {} }
            Facts:
              Price: { Value: 100, Seen: { sales: "Price {value}" } }
              Reply: { By: sales }
            Plan: [{ Lead: sales, Answer: Reply }]
            """;

        // Act
        var fromCode = await OfferAsync(definition);
        var fromFile = await OfferAsync(FlowFile.Read(yaml));

        // Assert
        Assert.Equal("Price 100", fromCode.Value);
        Assert.Equal(fromCode.Value, fromFile.Value);
    }

    private static async Task<Fact<string>> OfferAsync(FlowDefinition definition)
    {
        var reply = new FactKey<string>("Reply");
        using var services = Services().With("sales", async desk =>
        {
            var card = Assert.IsType<Card<string>>(Assert.Single(await desk.PeekCardsAsync()));
            await desk.PutAsync(reply, card.Value);
        }).BuildServiceProvider();
        var turn = services.Open();
        var prepared = Flow.Build(definition);
        await prepared.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, prepared.Plan, TestToken);
        return Assert.IsType<Fact<string>>(result.Answer);
    }

    /// <summary>F26. Unchanged definitions retain their original source text. A definition edited in code uses its own content for decisions and projections.</summary>
    [FactAttribute]
    [Requirement<PreparedFlow>(nameof(PreparedFlow.Text))]
    public void An_edit_in_code_cannot_cite_the_unmodified_document()
    {
        // Arrange
        const string original = """
            # Dealer policy
            Specialists: { sales: {} }
            Facts: { Price: { Value: 100, Seen: { sales: "{value}" } } }
            Plan: [{ Call: sales }]
            """;
        var definition = FlowFile.Read(original);
        var edited = definition with
        {
            Facts = [definition.Facts[0] with { Value = ["200"] }]
        };

        // Act
        var first = Flow.Build(definition);
        var second = Flow.Build(edited);

        // Assert
        Assert.Equal(original, first.Text);
        Assert.Contains("200", second.Text);
        Assert.DoesNotContain("Dealer policy", second.Text);
    }

    /// <summary>F27. Before starting a plan, `Flow.RunAsync` checks that model roles have an adapter registered with `AddFlowBatyrAi`.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_missing_model_adapter_stops_the_plan_before_intake()
    {
        // Arrange
        var called = false;
        using var services = Services().With("intake", _ =>
        {
            called = true;
            return Task.CompletedTask;
        }).BuildServiceProvider();
        var prepared = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: intake }, { Lead: sales, Answer: Reply }]
            Specialists: { intake: {}, sales: { How: Offer a wagon } }
            Facts: { Reply: { By: sales } }
            """));
        var turn = services.Open();
        await prepared.OpenAsync(turn);

        // Act
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            services.Runner().RunAsync(turn, prepared.Plan, TestToken));

        // Assert
        Assert.False(called);
        Assert.Contains("AddFlowBatyrAi", error.Message);
        Assert.Contains("sales", error.Message);
    }

    /// <summary>F28. The shared card audience `everyone` is reserved. A specialist cannot claim that name.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void A_specialist_cannot_claim_the_shared_audience()
    {
        // Arrange
        var definition = new FlowDefinition
        {
            Specialists = [new("everyone")],
            Plan = [new() { Call = "everyone" }]
        };

        // Act
        var error = Assert.Throws<FlowDefinitionException>(() => Flow.Build(definition));

        // Assert
        Assert.Contains(error.Errors, e => e.Line == 0 && e.Message.Contains("everyone"));
    }

    /// <summary>F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void Required_initial_selections_cannot_be_empty()
    {
        // Arrange
        var definition = FlowFile.Read("""
            Plan: [{ Call: sales }]
            Specialists: { sales: {} }
            Facts:
              Routes: { Value: [], Several: yes, Options: { local: Nearby }, Seen: { sales: "{value}" } }
            """);

        // Act
        var error = Assert.Throws<FlowDefinitionException>(() => Flow.Build(definition));

        // Assert
        Assert.Contains(error.Errors, e => e.Line == 4 && e.Message.Contains("Routes"));
    }
}
