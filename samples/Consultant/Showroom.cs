using System.Threading.Channels;
using FlowBatyr;
using FlowBatyr.Files;
using FocusBatyr;

sealed record Command(Guid Session, string Action, Guid? Version, string? Text);

abstract record DeskEvent;

sealed record CardChanged(Guid Session, Fact Card) : DeskEvent;

sealed record StepReported(Guid Session, FlowStep Step) : DeskEvent;

sealed class Showroom(Scope root, Flow flow, string path, bool scripted)
{
    private readonly Channel<DeskEvent> events = Channel.CreateUnbounded<DeskEvent>(
        new UnboundedChannelOptions { SingleReader = true });

    internal async Task<IResult> RequestAsync(Command? command)
    {
        var request = new Request(command);
        await events.Writer.WriteAsync(request);
        return await request.Reply.Task;
    }

    // Only this reader changes screen state. Model calls continue while it handles new input.
    internal async Task ServeAsync(Conversation desk)
    {
        await foreach (var update in events.Reader.ReadAllAsync())
        {
            switch (update)
            {
                case CardChanged card when card.Session == desk.Id:
                    desk.Show(card.Card);
                    break;
                case StepReported report when report.Session == desk.Id:
                    await desk.ShowAsync(report.Step);
                    break;
                case Request request:
                    desk = await HandleAsync(desk, request);
                    break;
            }
        }
    }

    internal void Close() => events.Writer.Complete();

    internal async Task<Conversation> OpenAsync()
    {
        var file = FlowFile.Read(await File.ReadAllTextAsync(path));
        var id = Guid.NewGuid();
        var scope = root.Open(new Visit(id.ToString()));
        await file.OpenAsync(scope);
        await scope.Desk("warehouse").PutAsync(Warehouse.Price, Warehouse.ListPrice);
        return new Conversation(id, scope, file.Plan, flow, events.Writer);
    }

    private async Task<Conversation> HandleAsync(Conversation desk, Request request)
    {
        try
        {
            var command = request.Command;
            if (command is null)
            {
                request.Reply.SetResult(Results.Ok(await desk.ViewAsync(scripted)));
            }
            else if (command.Session != desk.Id)
            {
                request.Reply.SetResult(Results.Conflict());
            }
            else if (command.Action == "new")
            {
                var next = await OpenAsync();
                desk.Close();
                desk = next;
                request.Reply.SetResult(Results.Ok());
            }
            else
            {
                var accepted = await desk.ApplyAsync(command);
                request.Reply.SetResult(accepted ? Results.Ok() : Results.Conflict());
            }
        }
        catch (FlowFileException error)
        {
            request.Reply.SetResult(Results.BadRequest(error.Message));
        }
        catch (Exception error)
        {
            request.Reply.SetException(error);
        }

        return desk;
    }

    private sealed record Visit(string Key) : IFloor;

    private sealed record Request(Command? Command) : DeskEvent
    {
        internal TaskCompletionSource<IResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
