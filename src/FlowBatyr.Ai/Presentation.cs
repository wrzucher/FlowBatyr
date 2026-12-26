using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed record Prompt(IReadOnlyList<Card> Cards, List<ChatMessage> Messages);

internal sealed class Presentation(IReadOnlyList<FactKey>? keys, Media[] media)
{
    internal async Task<Prompt> OpenAsync(Desk desk, string? instruction)
    {
        var cards = new List<Card>();
        var contents = new List<AIContent>();
        foreach (var card in await SelectAsync(desk))
        {
            if (card.Projection is null)
            {
                throw new FocusException($"'{card.Name}' must be projected before it can be sent to a model.");
            }

            var before = contents.Count;
            Render(card, contents);
            if (contents.Count > before)
            {
                cards.Add(card);
            }
        }

        var messages = new List<ChatMessage>();
        if (instruction is not null)
        {
            messages.Add(new(ChatRole.System, instruction));
        }

        if (contents.Count == 0)
        {
            contents.Add(new TextContent("No cards are available for this request."));
        }

        messages.Add(new(ChatRole.User, contents));
        foreach (var card in cards)
        {
            desk.Take(card);
        }

        return new Prompt(cards, messages);
    }

    private async Task<IReadOnlyList<Card>> SelectAsync(Desk desk)
    {
        if (keys is null)
        {
            var visible = await desk.PeekCardsAsync();
            return visible.Where(card => card.Projection is not null).ToArray();
        }

        var result = new List<Card>();
        foreach (var key in keys)
        {
            result.AddRange(await OpenAsync(desk, key));
        }

        return result;
    }

    private async Task<IReadOnlyList<Card>> OpenAsync(Desk desk, FactKey key)
    {
        if (key is FactKey<string> text)
        {
            return await desk.OpenCardsAsync(text);
        }

        if (key is FactKey<AIContent> content)
        {
            return await desk.OpenCardsAsync(content);
        }

        var renderer = media.FirstOrDefault(source => source.Type == key.Type)
            ?? throw new InvalidOperationException($"No content renderer for '{key.Name}'.");
        return await renderer.OpenAsync(desk, key.Name);
    }

    private void Render(Card card, List<AIContent> contents)
    {
        if (card is Card<string> text)
        {
            var label = $"{card.Name}: ";
            var value = text.Value;
            contents.Add(new TextContent((value.StartsWith(label, StringComparison.Ordinal) ? value : label + value) + "\n"));
        }
        else if (card is Card<AIContent> content)
        {
            contents.Add(content.Value);
        }

        var supported = card is Card<string> or Card<AIContent>;
        foreach (var source in media)
        {
            if (source.Render(card) is { } rendered)
            {
                supported = true;
                contents.AddRange(rendered);
            }
        }

        if (!supported)
        {
            throw new InvalidOperationException($"No content renderer for '{card.Name}'.");
        }
    }
}

internal abstract class Media
{
    internal abstract Type Type
    {
        get;
    }

    internal abstract Task<IReadOnlyList<Card>> OpenAsync(Desk desk, string name);

    internal abstract IEnumerable<AIContent>? Render(Card card);
}

internal sealed class Media<T>(Func<T, IEnumerable<AIContent>> contents) : Media
{
    internal override Type Type => typeof(T);

    internal override async Task<IReadOnlyList<Card>> OpenAsync(Desk desk, string name) =>
        await desk.OpenCardsAsync(new FactKey<T>(name));

    internal override IEnumerable<AIContent>? Render(Card card) => card is Card<T> typed ? contents(typed.Value) : null;
}
