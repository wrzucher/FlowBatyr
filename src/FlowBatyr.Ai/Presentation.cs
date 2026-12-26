using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed record Prompt(IReadOnlyList<Card> Cards, List<ChatMessage> Messages);

internal sealed class Presentation(IReadOnlyList<FactKey>? keys)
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

    private static async Task<IReadOnlyList<Card>> OpenAsync(Desk desk, FactKey key)
    {
        if (key is FactKey<string> text)
        {
            return await desk.OpenCardsAsync(text);
        }

        if (key is FactKey<AIContent> content)
        {
            return await desk.OpenCardsAsync(content);
        }

        return await Media.For(key.Type, key.Name).OpenAsync(desk, key.Name);
    }

    private static void Render(Card card, List<AIContent> contents)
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
        else
        {
            var type = card.GetType().GenericTypeArguments[0];
            contents.AddRange(Media.For(type, card.Name).Render(card));
        }
    }

    // The desk can mix unrelated Card<T> types. Recover T only at this boundary.
    private abstract class Media
    {
        internal static Media For(Type type, string name)
        {
            if (!typeof(IAiContentSource).IsAssignableFrom(type))
            {
                throw new InvalidOperationException($"'{name}' needs a projected value implementing IAiContentSource.");
            }

            return (Media)Activator.CreateInstance(typeof(Media<>).MakeGenericType(type))!;
        }

        internal abstract Task<IReadOnlyList<Card>> OpenAsync(Desk desk, string name);

        internal abstract IReadOnlyList<AIContent> Render(Card card);
    }

    private sealed class Media<T> : Media
        where T : IAiContentSource
    {
        internal override async Task<IReadOnlyList<Card>> OpenAsync(Desk desk, string name) =>
            await desk.OpenCardsAsync(new FactKey<T>(name));

        internal override IReadOnlyList<AIContent> Render(Card card) => ((Card<T>)card).Value.ToAiContent();
    }
}
