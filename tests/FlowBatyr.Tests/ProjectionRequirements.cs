using ControlBatyr.Requirements;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class ProjectionRequirements
{
    /// <summary>V1. `Projections.Render` gives each specialist their own words for the same fact.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task The_same_request_has_different_words_for_sales_and_review()
    {
        // Each desk uses its own wording.
        using var services = Services(projections: p => p
            .Show<Request>(Writer, r => $"Offer {r.Text}")
            .Show<Request>(Reviewer, r => $"Check {r.Text}")).BuildServiceProvider();
        var request = await services.Open().Desk(Customer).PutAsync(new Request("delivery"));

        // Display the same request at both desks.
        var cards = services.GetRequiredService<Projections>();
        var sales = cards.Render(Writer, [request]);
        var review = cards.Render(Reviewer, [request]);

        // Each employee gets the right instruction.
        Assert.Equal("Offer delivery", Assert.Single(sales).Text);
        Assert.Equal("Check delivery", Assert.Single(review).Text);
    }

    /// <summary>V2. `Projections.Render` leaves out a card whose projection returns `null`.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task A_projection_can_hide_a_card()
    {
        // Hide internal enquiries.
        using var services = Services().BuildServiceProvider();
        var request = await services.Open().Desk(Customer).PutAsync(new Request("internal"));

        // Render the consultant's desk.
        var cards = new Projections().Show<Request>(Writer, _ => null).Render(Writer, [request]);

        // No fallback text leaks through.
        Assert.Empty(cards);
    }

    /// <summary>V3. `Projections.Render` shows a fact without a projection as its name and its value.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task An_unconfigured_card_shows_the_fact_name_and_value()
    {
        // The buyer selected a topic without special wording.
        using var services = Services().BuildServiceProvider();
        var topic = await services.Open().Desk(Customer).PutAsync(Topic, "delivery");

        // Show the topic as supplied.
        var card = Assert.Single(new Projections().Render(Writer, [topic]));

        // The label and value are both visible.
        Assert.Equal(Topic.Name, card.Fact);
        Assert.Contains(Topic.Name, card.Text);
        Assert.Contains("delivery", card.Text);
    }

    /// <summary>V4. `Projections.Render` keeps the order of the facts it is given and renders each item of an accumulating fact as its own card.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task Each_message_keeps_its_place_on_the_desk()
    {
        // The buyer sends two messages on one topic.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(Topic, "cars");
        await buyer.PutAsync(Messages, "Blue");
        await buyer.PutAsync(Messages, "Sedan");

        // Show the topic after the conversation.
        var desk = turn.Desk(Writer, Messages, Topic);
        var cards = new Projections().Show(Messages, Writer, m => m).Show(Topic, Writer, t => t)
            .Render(Writer, await desk.GetAllAsync());

        // Neither message was collapsed or reordered.
        Assert.Equal(["Blue", "Sedan", "cars"], cards.Select(c => c.Text));
    }

    /// <summary>V5. `Projections.Render` over `Fact.BasedOn` shows what the author read, after the facts have changed.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task Historical_cards_show_the_request_the_consultant_read()
    {
        // The consultant answers a request for a van.
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));
        await DraftAsync(turn.Desk(Writer));

        // The buyer changes their mind before the audit.
        await turn.Desk(Customer).PutAsync(new Request("Coupe"));
        var answer = await turn.GetAsync<Answer>();
        var cards = new Projections().Show<Request>(Writer, r => r.Text).Render(Writer, answer!.BasedOn);

        // The old desk still shows the van and no empty remark.
        Assert.Equal("Van", Assert.Single(cards).Text);
    }

    /// <summary>V6. `Projections.Show` rejects a second projection of the same fact for the same specialist.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Show))]
    public void A_second_wording_for_one_fact_and_one_employee_is_rejected()
    {
        // Sales already has words for the topic.
        var cards = new Projections().Show(Topic, Writer, t => t);

        // Another department tries to replace them.
        var error = Assert.Throws<InvalidOperationException>(() => cards.Show(Topic, Writer, _ => "Other"));

        // The conflict identifies the desk and the fact.
        Assert.Contains(Writer, error.Message);
        Assert.Contains(Topic.Name, error.Message);
    }
}
