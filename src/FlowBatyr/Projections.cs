using FocusBatyr;

namespace FlowBatyr;

/// <summary>A fact rendered for one specialist.</summary>
public sealed record Card(string Fact, string Text);

/// <summary>Renders facts already selected by a Focus desk.</summary>
public sealed class Projections
{
    private readonly Dictionary<Audience, ICardText> cards = [];

    internal IFileCards? FileCards
    {
        get; init;
    }

    /// <summary>Sets the words for a fact named after T.</summary>
    public Projections Show<T>(string who, Func<T, string?> card) =>
        Show(new FactKey<T>(typeof(T).Name), who, card);

    /// <summary>Sets the words for a named fact. Returning null hides its card.</summary>
    public Projections Show<T>(FactKey<T> fact, string who, Func<T, string?> card)
    {
        if (!cards.TryAdd(new Audience(fact.Name, who), new CardText<T>(card)))
        {
            throw new InvalidOperationException($"'{fact.Name}' already has a projection for '{who}'.");
        }

        return this;
    }

    /// <summary>Renders non-empty inputs in the supplied order, including historical inputs.</summary>
    public IReadOnlyList<Card> Render(string who, IEnumerable<Fact> facts) =>
        Present(who, facts).Select(item => item.Card).ToArray();

    internal IEnumerable<PresentedCard> Present(string who, IEnumerable<Fact> facts) =>
        FileCards?.Present(who, facts) ?? Registered(who, facts);

    private IEnumerable<PresentedCard> Registered(string who, IEnumerable<Fact> facts)
    {
        foreach (var fact in facts)
        {
            if (fact.Value is null)
            {
                continue;
            }

            var text = cards.TryGetValue(new Audience(fact.Name, who), out var words)
                ? words.Render(fact.Value)
                : $"{fact.Name}: {fact.Value}";
            if (text is not null)
            {
                yield return new PresentedCard(fact, new Card(fact.Name, text));
            }
        }
    }

    private sealed record Audience(string Fact, string Who);

    private interface ICardText
    {
        string? Render(object value);
    }

    private sealed class CardText<T>(Func<T, string?> render) : ICardText
    {
        public string? Render(object value) => render((T)value);
    }
}

internal sealed record PresentedCard(Fact Fact, Card Card);

internal interface IFileCards
{
    IEnumerable<PresentedCard> Present(string who, IEnumerable<Fact> inputs);
}
