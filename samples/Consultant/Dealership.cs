using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

sealed class Inventory() : Lookup("Stock")
{
    protected override string Find(string question)
    {
        const string wagon = "Our five-seat Willow wagon is in stock for $24,000.";
        return question.Contains("Friday", StringComparison.OrdinalIgnoreCase)
            ? wagon + " Friday pickup needs confirmation."
            : wagon;
    }
}

sealed class Credit() : Lookup("Finance")
{
    protected override string Find(string question) =>
        "Estimated $400 per month for 60 months at 0% APR with no deposit, subject to credit approval.";
}

abstract class Lookup(string name) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var question = await desk.GetAsync(new FactKey<string>("Question"));
        await desk.GetAsync(new FactKey<string[]>("Needs"));
        await Task.Delay(2200, desk.Token);
        await desk.PutAsync(new FactKey<string>(name), Find(question!.Value!));
    }

    protected abstract string Find(string question);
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
            return Review(reply, finance);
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

    static string Review(string reply, bool finance)
    {
        var valid = reply.Contains("$24,000") && !reply.Contains("guaranteed", StringComparison.OrdinalIgnoreCase)
            && (!finance || reply.Contains("estimate", StringComparison.OrdinalIgnoreCase));
        return JsonSerializer.Serialize(new
        {
            Approval = valid ? "approve" : "revise",
            Correction = valid ? null : "Include $24,000. Label monthly payments as estimates. Make no guarantees."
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
