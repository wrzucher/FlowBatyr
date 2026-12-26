using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.AiDisplays;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class ProjectionRequirements
{
    /// <summary>V1. An AI specialist opens the selected cards in order and takes only projected rows, including each displayed entry of a series.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task The_selected_rows_keep_their_order()
    {
        // Arrange
        var model = new Model("""{"text":"Ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist(Writer, Sales.Reply, cards: [History, Inquiry]).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Project(Writer, History, Rule, async (_, view) =>
        {
            foreach (var item in await view.ReadAllAsync(Entries))
            {
                view.Show(item.Value!, item.Ref);
            }
        });
        var buyer = turn.Desk(Customer);
        var first = await buyer.PutAsync(Entries, "Blue");
        var second = await buyer.PutAsync(Entries, "Sedan");
        await buyer.PutAsync(new Request("Price"));

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal("History: Blue\nHistory: Sedan\nInquiry: Price\n", Assert.Single(Assert.Single(model.Calls).Messages).Text);
        Assert.Contains(first.Ref, call.Taken);
        Assert.Contains(second.Ref, call.Taken);
    }

    /// <summary>V2. A selected raw fact with no projection fails the call before any request, without taking the fact.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task A_visible_raw_fact_is_not_a_message()
    {
        // Arrange
        var model = new Model("""{"text":"Ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist(Writer, Sales.Reply, cards: [Rule]).BuildServiceProvider();
        var turn = services.OpenForAi();

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.IsType<FocusException>(call.Error);
        Assert.Empty(model.Calls);
        Assert.Empty(call.Taken);
    }

    /// <summary>V3. The journal keeps the displayed version after another desk changes its source, and the reply cites the original version.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.RecordAsync))]
    public async Task A_later_message_does_not_rewrite_the_display()
    {
        // Arrange
        var journal = new Journal();
        var model = new Model("""{"text":"Van"}""");
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .AddAiSpecialist(Writer, Sales.Reply, cards: [Inquiry]).BuildServiceProvider();
        var turn = services.OpenForAi();
        var buyer = turn.Desk(Customer);
        var original = await buyer.PutAsync(new Request("Van"));

        // Act
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);
        await buyer.PutAsync(new Request("Coupe"));

        // Assert
        var card = Assert.IsType<Card<string>>(Assert.Single(Assert.Single(journal).Cards));
        Assert.Equal("Van", card.Value);
        Assert.Same(original, Assert.Single(card.Sources));
        Assert.Contains(original.Ref, Assert.Single(call.Written).BasedOn);
    }

    /// <summary>V4. An AI specialist opens a deferred projection before sending the prompt and leaves unrelated loaders untouched.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Only_the_requested_display_fetches_its_inputs()
    {
        // Arrange
        var model = new Model("""{"text":"Ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist(Writer, Sales.Reply, cards: [Inquiry]).BuildServiceProvider();
        var turn = services.OpenForAi();
        turn.Import(Input, _ => Task.FromResult<Fact<Request>?>(Stored(Input, new Request("Van"))));
        turn.Import(new FactKey<Catalog>(nameof(Catalog)), _ => throw new InvalidOperationException());

        // Act
        await services.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal("Inquiry: Van\n", Assert.Single(Assert.Single(model.Calls).Messages).Text);
    }

    /// <summary>R10. Without explicit keys, direct calls and registered specialists use current projections. Deferred inputs open only for named cards.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.CallAsync))]
    public async Task Direct_and_registered_calls_can_share_the_desk_question_or_select_no_cards()
    {
        // Arrange
        var model = new Model("Direct", """{"text":"Registered"}""", "Empty");
        var journal = new Journal();
        using var services = Services().AddSingleton<IAiJournal>(journal)
            .AddSingleton<IChatClient>(model).AddAiSpecialist(Writer, Sales.Reply).BuildServiceProvider();
        var turn = services.OpenForAi();
        var question = await turn.Desk(Customer).PutAsync(new Request("When can I collect the car?"));
        var ai = services.GetRequiredService<AiRunner>();

        // Act
        await ai.AskAsync(turn.Desk(Writer));
        var call = await services.Runner().CallAsync(turn, Writer, TestToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ai.AskAsync(turn.Desk(Writer), []));

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        Assert.Equal(2, journal.Count);
        Assert.Equal(question.Ref, Assert.Single(Assert.Single(journal[0].Cards).Sources).Ref);
        Assert.Equal(question.Ref, Assert.Single(Assert.Single(journal[1].Cards).Sources).Ref);
        Assert.Equal(journal[0].Messages.Single().Text, journal[1].Messages.Single().Text);
        Assert.Equal(2, model.Calls.Count);
    }
}
