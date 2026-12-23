using System.Threading.Channels;
using FlowBatyr;
using FocusBatyr;

sealed class Conversation : IProgress<FlowStep>
{
    static readonly FactKey<string> Question = new("Question"), Reply = new("Reply"), Approval = new("Approval");
    static readonly FactKey[] Inputs = [Question, Warehouse.Price, new FactKey<string[]>("Needs"),
        new FactKey<string>("Stock"), new FactKey<string>("Finance")];

    readonly Scope scope;
    readonly CasePlan plan;
    readonly Flow flow;
    readonly List<Message> chat = [];
    readonly Dictionary<string, Fact> cards = new();
    readonly Dictionary<string, FlowStep> steps = new();
    readonly ChannelWriter<DeskEvent> events;
    readonly Task watch;
    Task<string> run = Task.FromResult("Ready");
    Guid? sent;
    FlowStep? interruption;

    public Guid Id
    {
        get;
    }

    public Conversation(Guid id, Scope scope, CasePlan plan, Flow flow, ChannelWriter<DeskEvent> events)
    {
        Id = id;
        this.scope = scope;
        this.plan = plan;
        this.flow = flow;
        this.events = events;
        watch = WatchAsync();
    }

    public void Close() => scope.Cancel();

    async Task WatchAsync()
    {
        var screen = scope.Desk("screen", [.. Inputs, Reply, Approval, new FactKey<string>("Correction")]);
        await foreach (var fact in screen.ChangesAsync())
        {
            events.TryWrite(new CardChanged(Id, fact));
        }
    }

    public void Report(FlowStep step) => events.TryWrite(new StepReported(Id, step));

    internal void Show(Fact fact)
    {
        cards[fact.Name] = fact;
        // Only outside inputs start a run. The initial price arrives before the first question.
        if (fact.Name == Warehouse.Price.Name && cards.ContainsKey(Question.Name))
        {
            run = RunAfterAsync(run);
        }
    }

    internal async Task ShowAsync(FlowStep step)
    {
        var current = await scope.GetAsync<FlowRun>();
        if (current?.Id != step.Run)
        {
            return;
        }

        steps[step.Fact] = step;
        if (step.State == FlowStepState.Interrupted)
        {
            interruption = step;
        }
    }

    public async Task<bool> ApplyAsync(Command command)
    {
        if (command.Action is "price" or "withdraw")
        {
            return await Warehouse.ChangeAsync(scope, command);
        }

        var text = command.Text?.Trim();
        if (command.Action == "ask" && !string.IsNullOrEmpty(text))
        {
            await AskAsync(text);
            return true;
        }

        var reply = await scope.GetAsync(Reply);
        if (!run.IsCompleted || reply is null || command.Version != reply.Id || sent == reply.Id)
        {
            return false;
        }

        if (command.Action == "edit" && !string.IsNullOrEmpty(text))
        {
            await EditAsync(text);
            return true;
        }

        if (command.Action != "send" || !await ApprovedAsync(reply))
        {
            return false;
        }

        chat.Add(new("Seller", reply.Value!));
        sent = reply.Id;
        return true;
    }

    async Task AskAsync(string text)
    {
        chat.Add(new Message("Buyer", text));
        interruption = null;
        var transcript = string.Join("\n", chat.Select(message => $"{message.Role}: {message.Text}"));
        await scope.Desk("buyer").PutAsync(Question, transcript);
        run = RunAfterAsync(run);
    }

    async Task EditAsync(string text)
    {
        // Leave the correction off this desk so a refusal preserves the seller's wording.
        var seller = scope.Desk("seller", Inputs);
        await seller.GetAllAsync();
        await seller.PutAsync(Reply, text);
        steps.Remove(Reply.Name);
        run = RunAfterAsync(run);
    }

    async Task<bool> ApprovedAsync(Fact<string> reply)
    {
        if (!run.IsCompletedSuccessfully || run.Result != nameof(FlowState.Settled) || sent == reply.Id)
        {
            return false;
        }

        var verdict = await scope.GetAsync(Approval);
        if (verdict is not { Value: "approve" })
        {
            return false;
        }

        var reviewed = verdict.BasedOn.Any(input => input.Name == Reply.Name && input.Id == reply.Id);
        return reviewed && !await scope.IsOutdatedAsync(verdict) && !await scope.IsOutdatedAsync(reply);
    }

    async Task<string> RunAfterAsync(Task previous)
    {
        // A previous save may already be in progress when the buyer interrupts.
        await previous;
        if (scope.Token.IsCancellationRequested)
        {
            return "Closed";
        }

        try
        {
            return (await flow.RunAsync(plan, scope, this)).State.ToString();
        }
        catch (OperationCanceledException) when (scope.Token.IsCancellationRequested)
        {
            return "Closed";
        }
        catch (Exception error)
        {
            return $"Failed ({error.GetType().Name})";
        }
    }

    public async Task<object> ViewAsync(bool scripted)
    {
        var state = watch.IsFaulted ? "Desk unavailable" : run.IsCompleted ? await run : "Working";
        var items = new List<object>();
        foreach (var fact in cards.Values)
        {
            items.Add(await CardAsync(fact));
        }

        var reply = await scope.GetAsync(Reply);
        var current = await scope.GetAsync<FlowRun>();
        return new
        {
            session = Id,
            scripted,
            state,
            chat = chat.ToArray(),
            cards = items,
            run = current?.Id,
            interruption = interruption is { } last && last.Run == current?.Id
                ? last.Who + " interrupted by a change" : null,
            steps = steps.Values.Where(step => step.Run == current?.Id).Select(Activity).ToArray(),
            sent,
            approved = reply is not null && await ApprovedAsync(reply) ? reply.Id : (Guid?)null
        };
    }

    async Task<object> CardAsync(Fact fact) => new
    {
        fact.Id,
        fact.Name,
        fact.Value,
        fact.Author,
        fact.CreatedAt,
        outdated = await scope.IsOutdatedAsync(fact),
        basis = fact.BasedOn.Where(input => input.Id != Guid.Empty).Select(Input).ToArray()
    };

    static object Input(Fact fact) => new
    {
        fact.Name,
        fact.Id,
        fact.Author,
        value = fact.Name == FlowBatyr.Files.FlowFile.TextFact.Name ? null : fact.Value
    };

    static object Activity(FlowStep step) => new
    {
        step.Run,
        step.Fact,
        step.Who,
        state = step.State.ToString(),
        step.Because,
        step.Returns
    };

    sealed record Message(string Role, string Text);
}
