using ControlBatyr.Requirements;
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
        // Arrange
        using var services = Services(projections: p => p
            .Show<Request>(Writer, r => $"Offer {r.Text}")
            .Show<Request>(Reviewer, r => $"Check {r.Text}")).BuildServiceProvider();
        var request = await services.Open().Desk(Customer).PutAsync(new Request("delivery"));

        // Act
        var cards = services.GetRequiredService<Projections>();
        var sales = cards.Render(Writer, [request]);
        var review = cards.Render(Reviewer, [request]);

        // Assert
        Assert.Equal("Offer delivery", Assert.Single(sales).Text);
        Assert.Equal("Check delivery", Assert.Single(review).Text);
    }

    /// <summary>V2. `Projections.Render` leaves out a card whose projection returns `null`.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task A_projection_can_hide_a_card()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var request = await services.Open().Desk(Customer).PutAsync(new Request("internal"));

        // Act
        var cards = new Projections().Show<Request>(Writer, _ => null).Render(Writer, [request]);

        // Assert
        Assert.Empty(cards);
    }

    /// <summary>V3. `Projections.Render` shows a fact without a projection as its name and its value.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task An_unconfigured_card_shows_the_fact_name_and_value()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var topic = await services.Open().Desk(Customer).PutAsync(Topic, "delivery");

        // Act
        var card = Assert.Single(new Projections().Render(Writer, [topic]));

        // Assert
        Assert.Equal(Topic.Name, card.Fact);
        Assert.Contains(Topic.Name, card.Text);
        Assert.Contains("delivery", card.Text);
    }

    /// <summary>V4. `Projections.Render` keeps the order of the facts it is given and renders each item of an accumulating fact as its own card.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task Each_message_keeps_its_place_on_the_desk()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        var buyer = turn.Desk(Customer);
        await buyer.PutAsync(Topic, "cars");
        await buyer.PutAsync(Messages, "Blue");
        await buyer.PutAsync(Messages, "Sedan");

        // Act
        var desk = turn.Desk(Writer, Messages, Topic);
        var cards = new Projections().Show(Messages, Writer, m => m).Show(Topic, Writer, t => t)
            .Render(Writer, await desk.GetAllAsync());

        // Assert
        Assert.Equal(["Blue", "Sedan", "cars"], cards.Select(c => c.Text));
    }

    /// <summary>V5. `Projections.Render` over `Fact.BasedOn` shows what the author read, after the facts have changed.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Render))]
    public async Task Historical_cards_show_the_request_the_consultant_read()
    {
        // Arrange
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await turn.Desk(Customer).PutAsync(new Request("Van"));
        await DraftAsync(turn.Desk(Writer));

        // Act
        await turn.Desk(Customer).PutAsync(new Request("Coupe"));
        var answer = await turn.GetAsync<Answer>();
        var cards = new Projections().Show<Request>(Writer, r => r.Text).Render(Writer, answer!.BasedOn);

        // Assert
        Assert.Equal("Van", Assert.Single(cards).Text);
    }

    /// <summary>V6. `Projections.Show` rejects a second projection of the same fact for the same specialist.</summary>
    [FactAttribute]
    [Requirement<Projections>(nameof(Projections.Show))]
    public void A_second_wording_for_one_fact_and_one_employee_is_rejected()
    {
        // Arrange
        var cards = new Projections().Show(Topic, Writer, t => t);

        // Act
        var error = Assert.Throws<InvalidOperationException>(() => cards.Show(Topic, Writer, _ => "Other"));

        // Assert
        Assert.Contains(Writer, error.Message);
        Assert.Contains(Topic.Name, error.Message);
    }
}
