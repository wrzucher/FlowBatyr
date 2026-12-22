using FocusBatyr;

namespace FlowBatyr;

/// <summary>A fact rendered for one specialist.</summary>
public sealed record Card(string Fact, string Text);

/// <summary>Renders facts already selected by a Focus desk.</summary>
public sealed class Projections
{
    private readonly Dictionary<(string Fact, string Who), Func<object, string?>> cards = [];

    internal Func<string, IEnumerable<Fact>, IEnumerable<(Fact Fact, Card Card)>>? FileCards { get; init; }

    /// <summary>Sets the words for a fact named after T.</summary>
    public Projections Show<T>(string who, Func<T, string?> card) =>
        Show(new FactKey<T>(typeof(T).Name), who, card);

    /// <summary>Sets the words for a named fact. Returning null hides its card.</summary>
    public Projections Show<T>(FactKey<T> fact, string who, Func<T, string?> card)
    {
        if (!cards.TryAdd((fact.Name, who), value => card((T)value)))
            throw new InvalidOperationException($"'{fact.Name}' already has a projection for '{who}'.");
        return this;
    }

    /// <summary>Renders non-empty inputs in the supplied order, including historical inputs.</summary>
    public IReadOnlyList<Card> Render(string who, IEnumerable<Fact> facts) =>
        Present(who, facts).Select(item => item.Card).ToArray();

    internal IEnumerable<(Fact Fact, Card Card)> Present(string who, IEnumerable<Fact> facts) =>
        FileCards?.Invoke(who, facts) ?? Registered(who, facts);

    private IEnumerable<(Fact, Card)> Registered(string who, IEnumerable<Fact> facts)
    {
        foreach (var fact in facts)
        {
            if (fact.Value is null) continue;
            var text = cards.TryGetValue((fact.Name, who), out var show)
                ? show(fact.Value)
                : $"{fact.Name}: {fact.Value}";
            if (text is not null) yield return (fact, new Card(fact.Name, text));
        }

    }
}
