using System.Collections.Concurrent;
using FlowBatyr;
using FocusBatyr;

sealed class Conversation : IProgress<FlowStep>
{
    static readonly FactKey<string> Question = new("Question"), Reply = new("Reply"), Approval = new("Approval");
    static readonly FactKey[] Inputs = [Question, new FactKey<string[]>("Needs"),
        new FactKey<string>("Stock"), new FactKey<string>("Finance")];

    readonly Scope scope;
    readonly CasePlan plan;
    readonly Flow flow;
    readonly List<Message> chat = [];
    readonly ConcurrentDictionary<string, Fact> cards = new();
    readonly ConcurrentDictionary<string, FlowStep> steps = new();
    readonly Task watch;
    Task<string> run = Task.FromResult("Ready");
    Guid? sent;
    string? interruption;

    public Guid Id { get; }

    public Conversation(Guid id, Scope scope, CasePlan plan, Flow flow)
    {
        (Id, this.scope, this.plan, this.flow) = (id, scope, plan, flow);
        watch = WatchAsync();
    }

    public void Close() => scope.Cancel();

    async Task WatchAsync()
    {
        var screen = scope.Desk("screen", [.. Inputs, Reply, Approval, new FactKey<string>("Correction")]);
        await foreach (var fact in screen.ChangesAsync()) cards[fact.Name] = fact;
    }

    public void Report(FlowStep step)
    {
        steps[step.Fact] = step;
        if (step.State == FlowStepState.Interrupted) interruption = step.Who + " interrupted by a change";
    }

    public async Task<bool> ApplyAsync(Command command)
    {
        var text = command.Text?.Trim();
        if (command.Action == "ask" && !string.IsNullOrEmpty(text))
        {
            chat.Add(new("Buyer", text));
            interruption = null;
            var transcript = string.Join("\n", chat.Select(m => $"{m.Role}: {m.Text}"));
            await scope.Desk("buyer").PutAsync(Question, transcript);
            run = RunAfterAsync(run);
            return true;
        }

        var reply = await scope.GetAsync(Reply);
        if (!run.IsCompleted || reply is null || command.Version != reply.Id || sent == reply.Id) return false;
        if (command.Action == "edit" && !string.IsNullOrEmpty(text))
        {
            // A refusal must leave the seller's own wording in place.
            var seller = scope.Desk("seller", Inputs);
            await seller.GetAllAsync();
            await seller.PutAsync(Reply, text);
            steps.TryRemove(Reply.Name, out _);
            run = RunAfterAsync(run);
            return true;
        }
        if (command.Action != "send" || !await ApprovedAsync(reply)) return false;
        chat.Add(new("Seller", reply.Value!));
        sent = reply.Id;
        return true;
    }

    async Task<bool> ApprovedAsync(Fact<string> reply) =>
        run.IsCompletedSuccessfully && run.Result == nameof(FlowState.Settled) && sent != reply.Id
        && await scope.GetAsync(Approval) is { Value: "approve" } verdict
        && verdict.BasedOn.Any(input => input.Id == reply.Id && input.Name == Reply.Name)
        && !await scope.IsOutdatedAsync(verdict) && !await scope.IsOutdatedAsync(reply);

    async Task<string> RunAfterAsync(Task previous)
    {
        await previous;
        if (scope.Token.IsCancellationRequested) return "Closed";
        try { return (await flow.RunAsync(plan, scope, this)).State.ToString(); }
        catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { return "Closed"; }
        catch (Exception error) { return $"Failed ({error.GetType().Name})"; }
    }

    public async Task<object> ViewAsync(bool scripted)
    {
        var state = watch.IsFaulted ? "Desk unavailable" : run.IsCompleted ? await run : "Working";
        var items = new List<object>();
        foreach (var fact in cards.Values)
        {
            items.Add(new
            {
                fact.Id, fact.Name, fact.Value, fact.Author, fact.CreatedAt,
                outdated = await scope.IsOutdatedAsync(fact),
                basis = fact.BasedOn.Where(f => f.Id != Guid.Empty).Select(f => new
                {
                    f.Name, f.Id, f.Author, value = f.Name == FlowBatyr.Files.FlowFile.TextFact.Name ? null : f.Value
                })
            });
        }
        var reply = await scope.GetAsync(Reply);
        return new
        {
            session = Id, scripted, state, chat = chat.ToArray(), cards = items, interruption,
            steps = steps.Values.Select(s => new { s.Fact, s.Who, state = s.State.ToString(), s.Because, s.Returns }).ToArray(),
            sent, approved = reply is not null && await ApprovedAsync(reply) ? reply.Id : (Guid?)null
        };
    }

    sealed record Message(string Role, string Text);
}
