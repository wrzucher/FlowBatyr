using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

sealed class Lookup(string name, Func<string, string> lookup) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var question = await desk.GetAsync(new FactKey<string>("Question"));
        await desk.GetAsync(new FactKey<string[]>("Needs"));
        await Task.Delay(2200, desk.Token);
        await desk.PutAsync(new FactKey<string>(name), lookup(question!.Value!));
    }
}

sealed class Script : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var cards = messages.ElementAt(1).Contents.OfType<TextContent>()
            .Select(c => c.Text.Split(": ", 2)).ToDictionary(parts => parts[0], parts => parts[1].Trim());
        await Task.Delay(1800, cancellationToken);

        var answer = cards.TryGetValue("Reply", out var reply) ? Review(reply, WantsFinance(cards["Question"]))
            : cards.ContainsKey("Needs") ? Draft(cards)
            : JsonSerializer.Serialize(new { Needs = WantsFinance(cards["Question"])
                ? new[] { "stock", "finance" } : ["stock"] });
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, answer));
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

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
