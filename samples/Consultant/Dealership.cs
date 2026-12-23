using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

static class Warehouse
{
    internal static readonly FactKey<string> Price = new("Price");
    internal const string ListPrice = "$24,000";

    internal static async Task<bool> ChangeAsync(Scope scope, Command command)
    {
        var current = await scope.GetAsync(Price);
        if (current is null || current.Id != command.Version)
        {
            return false;
        }

        var next = current.Value == ListPrice ? "$22,800" : ListPrice;
        await scope.Desk("warehouse").PutAsync(Price, command.Action == "withdraw" ? null : next);
        return true;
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
        var question = await desk.GetAsync(new FactKey<string>("Question"));
        await desk.GetAsync(new FactKey<string[]>("Needs"));
        var price = await desk.GetAsync(Warehouse.Price);
        await Task.Delay(2200, desk.Token);
        await desk.PutAsync(new FactKey<string>(name), Find(question!.Value!, price?.Value));
    }

    protected abstract string Find(string question, string? price);
}

sealed class Script : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var cards = messages.ElementAt(1).Contents.OfType<TextContent>()
            .Select(c => c.Text.Split(": ", 2)).ToDictionary(parts => parts[0], parts => parts[1].Trim());
        await Task.Delay(1800, cancellationToken);

        var answer = Answer(cards);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, answer));
    }

    static string Answer(Dictionary<string, string> cards)
    {
        var finance = WantsFinance(cards["Question"]);
        if (cards.TryGetValue("Reply", out var reply))
        {
            return Review(reply, finance, cards.GetValueOrDefault("Price"));
        }

        if (cards.ContainsKey("Needs"))
        {
            return Draft(cards);
        }

        string[] desks = finance ? ["stock", "finance"] : ["stock"];
        return JsonSerializer.Serialize(new
        {
            Needs = desks
        });
    }

    static bool WantsFinance(string text) =>
        new[] { "month", "finance", "payment" }.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    static string Draft(Dictionary<string, string> cards)
    {
        // Leave out the price once so the supervisor has a reason to return the draft.
        var stock = cards.ContainsKey("Correction") ? cards["Stock"] : "We have a family wagon in stock.";
        return WantsFinance(cards["Question"]) ? $"{stock} {cards["Finance"]}" : stock;
    }

    static string Review(string reply, bool finance, string? price)
    {
        var quoted = price is null
            ? reply.Contains("price pending", StringComparison.OrdinalIgnoreCase) && !reply.Contains('$')
            : reply.Contains(price);
        var valid = quoted && !reply.Contains("guaranteed", StringComparison.OrdinalIgnoreCase)
            && (!finance || reply.Contains("estimate", StringComparison.OrdinalIgnoreCase));
        return JsonSerializer.Serialize(new
        {
            Approval = valid ? "approve" : "revise",
            Correction = valid ? null : "Give the current price or say price pending. Label monthly payments as estimates. Make no guarantees."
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
}
