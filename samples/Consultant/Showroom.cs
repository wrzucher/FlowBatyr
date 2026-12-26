using System.Threading.Channels;
using FlowBatyr;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.AspNetCore.Http.HttpResults;

internal sealed record Command(Guid Session, string Action, Guid? Version, string? Text);

internal sealed record Message(string Role, string Text, Fact<string> Version);

internal sealed record ChatLine(string Role, string Text);

// Only the worker touches the state below. Everyone else sends a request and waits for its reply.
internal sealed class Showroom : IAsyncDisposable
{
    private readonly IServiceScopeFactory services;
    private readonly string path;
    private readonly string provider;
    private readonly Channel<Request> requests =
        Channel.CreateUnbounded<Request>(new UnboundedChannelOptions { SingleReader = true });

    private readonly Task worker;
    private readonly List<Message> history = [];
    private Guid id = Guid.NewGuid();
    private Conversation? current;
    private string? price = "$24,000";

    public Showroom(IServiceScopeFactory services, string path, string provider)
    {
        this.services = services;
        this.path = path;
        this.provider = provider;
        worker = WorkAsync();
    }

    public Task<IResult> RequestAsync(Command? command)
    {
        var request = new Request(command);
        return requests.Writer.TryWrite(request)
            ? request.Reply.Task
            : Task.FromResult<IResult>(TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable));
    }

    private async Task WorkAsync()
    {
        await foreach (var request in requests.Reader.ReadAllAsync())
        {
            try
            {
                request.Reply.SetResult(await HandleAsync(request.Command));
            }
            catch (Exception error)
            {
                // The sender gets the error. The next request still has a worker.
                request.Reply.SetException(error);
            }
        }

        await CloseAsync();
    }

    private async Task<IResult> HandleAsync(Command? command)
    {
        try
        {
            if (command is null)
            {
                return TypedResults.Ok(await ViewAsync());
            }

            if (command.Session != id)
            {
                return TypedResults.Conflict();
            }

            if (command.Action == "replies")
            {
                return RepliesAfter(command.Version);
            }

            return await ApplyAsync(command) ? TypedResults.Ok() : TypedResults.Conflict();
        }
        catch (Exception error) when (error is FlowFileException or FlowDefinitionException)
        {
            return TypedResults.BadRequest(error.Message);
        }
    }

    private IResult RepliesAfter(Guid? after)
    {
        // A reader's cursor belongs to a sent message, never to a draft or a question.
        var last = after is null ? -1 : history.FindLastIndex(m => m.Role == "Seller" && m.Version.Id == after);
        if (after is not null && last < 0)
        {
            return TypedResults.Conflict();
        }

        var replies = history.Skip(last + 1).Where(m => m.Role == "Seller")
            .Select(m => new PublishedReply(m.Version.Id, m.Text)).ToArray();
        return TypedResults.Ok(replies);
    }

    private async Task<bool> ApplyAsync(Command command)
    {
        var text = command.Text?.Trim();
        switch (command.Action)
        {
            case "new":
                await CloseAsync();
                history.Clear();
                id = Guid.NewGuid();
                price = "$24,000";
                return true;
            case "ask" when !string.IsNullOrEmpty(text):
                await AskAsync(text);
                return true;
            case "price" or "withdraw" when current is not null:
                var next = command.Action == "withdraw" ? null : price == "$24,000" ? "$22,800" : "$24,000";
                if (!await current.ChangePriceAsync(command.Version, next))
                {
                    return false;
                }

                price = next;
                return true;
            case "edit" when current is not null && !string.IsNullOrEmpty(text):
                return await current.EditAsync(command.Version, text);
            case "send" when current is not null:
                if (await current.SendAsync(command.Version) is not { } sent)
                {
                    return false;
                }

                history.Add(sent);
                return true;
            default:
                return false;
        }
    }

    private async Task AskAsync(string text)
    {
        var definition = FlowFile.Read(await File.ReadAllTextAsync(path));
        var prepared = Flow.Build(definition);
        await CloseAsync();
        var conversation = new Conversation(services.CreateScope(), prepared);
        try
        {
            var question = await conversation.StartAsync(text, price, history.TakeLast(20));
            history.Add(new Message("Buyer", text, question));
            current = conversation;
        }
        catch
        {
            await conversation.DisposeAsync();
            throw;
        }
    }

    private async Task<Screen> ViewAsync()
    {
        var chat = history.Select(m => new ChatLine(m.Role, m.Text)).ToArray();
        return current is null ? new Screen(id, provider, "Ready", chat, [], null, null, null)
            : await current.ScreenAsync(id, provider, chat);
    }

    private async Task CloseAsync()
    {
        if (current is not null)
        {
            await current.DisposeAsync();
            current = null;
        }
    }

    // The demonstration is one more client, so it polls the desk just like the browser.
    internal async Task DemonstrateAsync()
    {
        var screen = await LookAsync();
        var question = "Can I get a family wagon for less than $25,000 and pay monthly?";
        var buyer = new BuyerDesk(this, screen.Session);
        var asked = await buyer.AskAsync(question);
        if (asked is not Ok)
        {
            throw new InvalidOperationException((asked as BadRequest<string>)?.Value ?? "The question was refused.");
        }

        screen = await WaitForReplyAsync();
        Print(screen);
        if (await buyer.RepliesAsync() is not Ok<PublishedReply[]> { Value.Length: 0 })
        {
            throw new InvalidOperationException("The buyer saw a draft before the seller sent it.");
        }

        var send = new Command(screen.Session, "send", screen.Approved, null);
        if (screen.Approved is null || await RequestAsync(send) is not Ok)
        {
            throw new InvalidOperationException($"No approved reply. {screen.Notice}");
        }

        var repeated = await RequestAsync(send) is Ok;
        screen = await LookAsync();
        if (repeated || screen.Chat.Count != 2 ||
            await buyer.RepliesAsync() is not Ok<PublishedReply[]> { Value: [var reply] } ||
            reply.Text != screen.Chat[^1].Text ||
            await buyer.RepliesAsync(reply.Id) is not Ok<PublishedReply[]> { Value.Length: 0 })
        {
            throw new InvalidOperationException("The reply was not delivered exactly once.");
        }

        Console.WriteLine($"Delivered once to the local buyer: {reply.Text}");
    }

    private async Task<Screen> WaitForReplyAsync()
    {
        var screen = await LookAsync();
        while (screen.State == "Working")
        {
            await Task.Delay(100);
            screen = await LookAsync();
        }

        return screen;
    }

    private async Task<Screen> LookAsync() =>
        await RequestAsync(null) is Ok<Screen> { Value: { } screen }
            ? screen
            : throw new InvalidOperationException("The showroom is closed.");

    private void Print(Screen screen)
    {
        Console.WriteLine($"{provider} · {screen.State}");
        foreach (var card in screen.Cards)
        {
            Console.WriteLine($"{card.Name} [{card.Id}] {card.Value} ({card.Basis.Count} inputs)");
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Accepted requests still get their replies. Then the worker closes the conversation.
        requests.Writer.TryComplete();
        await worker;
    }

    private sealed record Request(Command? Command)
    {
        internal TaskCompletionSource<IResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
