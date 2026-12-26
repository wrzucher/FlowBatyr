using FlowBatyr;
using FlowBatyr.Files;
using FocusBatyr;

internal sealed record Command(Guid Session, string Action, Guid? Version, string? Text);

internal sealed record Message(string Role, string Text, Fact<string> Version);

internal sealed record ChatLine(string Role, string Text);

internal sealed class Showroom(IServiceScopeFactory services, string path, string provider) : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1);
    private readonly List<Message> history = [];
    private Guid id = Guid.NewGuid();
    private Conversation? current;
    private string? price = "$24,000";

    public async Task<IResult> RequestAsync(Command? command)
    {
        await gate.WaitAsync();
        try
        {
            if (command is null)
            {
                return Results.Ok(await ViewAsync());
            }

            if (command.Session != id || !await ApplyAsync(command))
            {
                return Results.Conflict();
            }

            return Results.Ok();
        }
        catch (Exception error) when (error is FlowFileException or FlowDefinitionException)
        {
            return Results.BadRequest(error.Message);
        }
        finally
        {
            gate.Release();
        }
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

    internal async Task DemonstrateAsync()
    {
        await AskAsync("Can I get a family wagon for less than $25,000 and pay monthly?");
        await current!.FinishAsync();
        var view = await ViewAsync();
        Console.WriteLine($"{provider} · {view.State}");
        foreach (var card in view.Cards)
        {
            Console.WriteLine($"{card.Name} [{card.Id}] {card.Value} ({card.Basis.Count} inputs)");
        }

        if (view.Approved is null || !await ApplyAsync(new Command(id, "send", view.Approved, null)))
        {
            throw new InvalidOperationException($"No approved reply. {view.Notice}");
        }

        if (history.Count != 2 || await ApplyAsync(new Command(id, "send", view.Approved, null)))
        {
            throw new InvalidOperationException("The reply was not delivered exactly once.");
        }

        Console.WriteLine($"Delivered once to the local buyer: {history[^1].Text}");
    }

    private async Task CloseAsync()
    {
        if (current is not null)
        {
            await current.DisposeAsync();
            current = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        gate.Dispose();
    }
}
