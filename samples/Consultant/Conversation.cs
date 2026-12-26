using FlowBatyr;
using FocusBatyr;

internal sealed record Screen(
    Guid Session,
    string Provider,
    string State,
    IReadOnlyList<ChatLine> Chat,
    IReadOnlyList<Display> Cards,
    Guid? Approved,
    Guid? Sent,
    string? Notice);

internal sealed record Evidence(Guid Id, string Name, string? Author, string? Value);

internal sealed record Display(Guid Id, string Name, string? Author, string? Value, IReadOnlyList<Evidence> Basis);

internal sealed record Outcome(string State, Fact<string>? Answer, string? Notice = null);

internal sealed class Conversation(IServiceScope services, PreparedFlow prepared) : IAsyncDisposable
{
    private readonly Scope turn = services.ServiceProvider.GetRequiredService<Scope>();
    private readonly Flow flow = services.ServiceProvider.GetRequiredService<Flow>();
    private Task<Outcome> work = Task.FromResult(new Outcome("Ready", null));
    private Guid? sent;
    private FactRef quote;
    private string? notice;

    internal async Task<Fact<string>> StartAsync(string text, string? price, IEnumerable<Message> history)
    {
        await prepared.OpenAsync(turn);
        foreach (var message in history)
        {
            turn.Import(message.Version);
        }

        quote = (await turn.Desk("warehouse").PutAsync(Keys.Price, price)).Ref;
        var desk = turn.Desk("buyer");
        await new Buyer(text).DecideAsync(desk);
        var question = desk.Written.OfType<Fact<string>>().Single();
        work = RunAsync();
        return question;
    }

    internal Task FinishAsync() => work;

    private async Task<Outcome> RunAsync()
    {
        var result = await flow.RunAsync(turn, prepared.Plan, turn.Token);
        var failed = result.Calls.FirstOrDefault(c => c.State == CallState.Failed);
        return new Outcome(result.State.ToString(), result.Answer as Fact<string>, Failure(failed));
    }

    private static string? Failure(Call? call) => call?.Error is { } error
        ? $"{call.Who} failed ({error.GetType().Name}). Check the model configuration."
        : null;

    internal async Task<bool> ChangePriceAsync(Guid? version, string? next)
    {
        if ((await turn.GetAsync(Keys.Price))?.Id != version || version is null)
        {
            return false;
        }

        await turn.Desk("warehouse").PutAsync(Keys.Price, next);
        notice = "Price changed. Earlier decisions keep their original inputs. Ask again for a fresh quote.";
        return true;
    }

    internal async Task<bool> EditAsync(Guid? version, string text)
    {
        if (!work.IsCompleted || version is null || sent == version)
        {
            return false;
        }

        var editor = turn.Desk("seller", Keys.Reply, Keys.Price);
        if ((await editor.GetAsync(Keys.Reply))?.Id != version)
        {
            return false;
        }

        quote = (await editor.GetAsync(Keys.Price))!.Ref;
        notice = null;
        var draft = await editor.PutAsync(Keys.Reply, text);
        work = ReviewAsync(draft);
        return true;
    }

    private async Task<Outcome> ReviewAsync(Fact<string> draft)
    {
        var call = await flow.CallAsync(turn, prepared.Plan, "supervisor", turn.Token);
        return call.ReviewOf(draft) switch
        {
            { Approved: true } => new Outcome("Settled", draft),
            { Approved: false } => new Outcome("Rejected", null),
            _ => new Outcome("Unverified", null, Failure(call))
        };
    }

    internal async Task<Message?> SendAsync(Guid? version)
    {
        if (!work.IsCompletedSuccessfully || sent is not null ||
            work.Result.Answer is not { Value: { } text } answer || answer.Id != version)
        {
            return null;
        }

        // This showroom requires a fresh quote. A price change never schedules more work.
        if ((await turn.GetAsync(Keys.Price))?.Ref != quote)
        {
            return null;
        }

        // Deliver only the checked draft. The buyer never sees provisional replies.
        var seller = turn.Desk("seller", Keys.Reply);
        if ((await seller.GetAsync(Keys.Reply))?.Ref != answer.Ref)
        {
            return null;
        }

        var delivery = await seller.PutAsync(Keys.Message, $"Seller: {text}");
        sent = answer.Id;
        var buyer = turn.Desk("buyer", Keys.Message);
        await new Receipt(delivery.Ref).DecideAsync(buyer);
        return new Message("Seller", text, delivery);
    }

    internal async Task<Screen> ScreenAsync(Guid id, string provider, IReadOnlyList<ChatLine> chat)
    {
        var status = work.IsCompletedSuccessfully ? work.Result :
            new Outcome(work.IsCompleted ? "Failed" : "Working", null);
        var cards = new List<Display>();
        foreach (var name in new[] { "Needs", "Price", "Stock", "Finance", "Reply" })
        {
            if (await turn.GetAsync(new FactKey<string>(name)) is { } fact)
            {
                cards.Add(await DescribeAsync(fact, fact.Name, fact.Value));
            }
        }

        var reply = cards.FirstOrDefault(card => card.Name == Keys.Reply.Name);
        if (reply is not null && await turn.GetAsync<Review>() is { Value: { } review } verdict &&
            verdict.BasedOn.Contains(new FactRef(reply.Id, reply.Name)))
        {
            cards.Add(await DescribeAsync(verdict, "Approval", review.Approved ? "approve" : "revise"));
            if (review.Comment is { } note)
            {
                cards.Add(await DescribeAsync(verdict, "Correction", note));
            }
        }

        var admitted = sent ?? (cards.Any(c => c.Id == quote.Id) ? status.Answer?.Id : null);
        return new Screen(id, provider, status.State, chat, cards, admitted, sent, status.Notice ?? notice);
    }

    private async Task<Display> DescribeAsync(Fact fact, string name, string? value)
    {
        var evidence = new List<Evidence>();
        foreach (var input in fact.BasedOn)
        {
            var source = await turn.FindAsync(input.Id);
            var text = source switch
            {
                null => input.Id == Guid.Empty ? "Empty at the time" : "Outside this turn",
                Fact<string> line when line.Name != PreparedFlow.TextFact.Name => line.Value ?? "Withdrawn",
                Fact<Review> decision => decision.Value?.Comment ?? "Reviewed",
                _ => "Presentation rule"
            };
            evidence.Add(new Evidence(input.Id, input.Name, source?.Author, text));
        }

        return new Display(fact.Id, name, fact.Author, value, evidence);
    }

    public async ValueTask DisposeAsync()
    {
        turn.Cancel();
        await ((Task)work).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        services.Dispose();
    }
}

internal sealed class Receipt(FactRef expected) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        if ((await desk.GetAsync(Keys.Message))?.Ref != expected)
        {
            throw new InvalidOperationException("Unexpected delivery.");
        }
    }
}
