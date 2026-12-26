using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

internal static class Keys
{
    internal static readonly FactKey<string> Message = new();
    internal static readonly FactKey<string> Needs = new();
    internal static readonly FactKey<string> Price = new();
    internal static readonly FactKey<string> Reply = new();
}

internal sealed class Buyer(string text) : ISpecialist
{
    public async Task DecideAsync(Desk desk) => await desk.PutAsync(Keys.Message, $"Buyer: {text}");
}

internal sealed class Intake : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var message = await desk.GetAsync(Keys.Message);
        await desk.PutAsync(Keys.Needs, message?.Value);
    }
}

sealed class Inventory() : Lookup("Stock")
{
    protected override string Find(string question, string? price)
    {
        var terms = price is null ? ". Price pending." : $" for {price}.";
        var wagon = "Our five-seat Willow wagon is in stock" + terms;
        return question.Contains("Friday", StringComparison.OrdinalIgnoreCase)
            ? wagon + " Friday pickup needs confirmation."
            : wagon;
    }
}

sealed class Credit() : Lookup("Finance")
{
    protected override string Find(string question, string? price)
    {
        if (price is null)
        {
            return "A monthly estimate needs a confirmed price.";
        }

        var amount = decimal.Parse(
            price,
            System.Globalization.NumberStyles.Currency,
            System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        return $"Estimated ${amount / 60:0} per month for 60 months at 0% APR with no deposit, subject to credit approval.";
    }
}

abstract class Lookup(string name) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var question = await desk.GetAsync(Keys.Needs);
        var price = await desk.GetAsync(Keys.Price);
        await Task.Delay(350, desk.Token);
        await desk.PutAsync(new FactKey<string>(name), Find(question!.Value!, price?.Value));
    }

    protected abstract string Find(string question, string? price);
}

internal sealed class Script : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var prompt = messages.First(m => m.Role == ChatRole.User);
        var cards = prompt.Contents.OfType<TextContent>()
            .Select(c => c.Text.TrimEnd())
            .Select(s => s.Split(": ", 2)).Where(parts => parts.Length == 2)
            .Select(parts => new Line(parts[0], parts[1].Trim())).ToArray();
        await Task.Delay(300, cancellationToken);

        var reply = cards.LastOrDefault(c => c.Name == "Reply");
        var checking = options?.ResponseFormat is ChatResponseFormatJson { Schema: { } schema }
            && schema.GetProperty("properties").TryGetProperty("approved", out _);
        var answer = checking && reply is not null ? Check(cards, reply.Text) : Draft(cards);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, answer));
    }

    private static string Draft(Line[] cards)
    {
        // Omit the price once so the supervisor can ask for a revision.
        var revised = cards.Any(c => c.Name == "Review");
        var stock = revised ? cards.Last(c => c.Name == "Stock").Text : "We have a family wagon in stock.";
        var finance = cards.Last(c => c.Name == "Finance").Text;
        return JsonSerializer.Serialize(new
        {
            Reply = $"{stock} {finance}"
        });
    }

    private static string Check(Line[] cards, string reply)
    {
        var price = cards.LastOrDefault(c => c.Name == "Price")?.Text;
        var quoted = price is null
            ? reply.Contains("price pending", StringComparison.OrdinalIgnoreCase) && !reply.Contains('$')
            : reply.Contains(price, StringComparison.Ordinal);
        var valid = quoted && !reply.Contains("guaranteed", StringComparison.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(new
        {
            approved = valid,
            comment = valid ? null : "Include the current price or say price pending. Avoid guarantees."
        });
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private sealed record Line(string Name, string Text);
}
