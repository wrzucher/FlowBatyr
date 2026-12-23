using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed class AiSpecialist(IChatClient client, Projections projections, Media[] media,
    IAiJournal? journal, string? instruction, string? model, ChatOptions? options,
    Func<IReadOnlyList<Fact>, IAnswer> createAnswer) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var facts = await desk.GetAllAsync();
        var (cards, messages) = Present(desk, facts);
        var answer = createAnswer(facts);
        var settings = options?.Clone() ?? new ChatOptions();
        // The journal must contain the whole conversation used for this seat.
        settings.Instructions = null;
        settings.ConversationId = null;
        settings.ContinuationToken = null;
        settings.AllowBackgroundResponses = false;
        settings.Tools = null;
        settings.ToolMode = null;
        settings.ResponseFormat = answer.Format;

        if (!await AttemptAsync(desk, cards, messages, settings, answer, 1))
        {
            await AttemptAsync(desk, cards, messages, settings, answer, 2);
        }
    }

    private async Task<bool> AttemptAsync(
        Desk desk,
        IReadOnlyList<Card> cards,
        List<ChatMessage> messages,
        ChatOptions settings,
        IAnswer answer,
        int attempt)
    {
        desk.Token.ThrowIfCancellationRequested();
        var decisions = new List<Fact>();
        ChatResponse? response = null;
        Exception? failure = null;
        string? problem = null;
        var sent = messages.ToArray();
        var timer = Stopwatch.StartNew();
        try
        {
            response = await client.GetResponseAsync(sent, settings.Clone(), desk.Token);
            timer.Stop();
            desk.Token.ThrowIfCancellationRequested();
            problem = await SaveAsync(desk, answer, response, messages, decisions, attempt);
            return problem is null;
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            if (journal is not null)
            {
                var call = new AiCall(
                    desk.Who,
                    model ?? response?.ModelId ?? settings.ModelId,
                    cards,
                    sent,
                    Snapshot(settings),
                    attempt,
                    response?.Text,
                    response?.Usage,
                    timer.Elapsed,
                    failure?.Message ?? problem,
                    decisions);
                await RecordAsync(journal, call, failure);
            }
        }
    }

    private static ChatOptions Snapshot(ChatOptions settings)
    {
        var snapshot = settings.Clone();
        snapshot.RawRepresentationFactory = null;
        snapshot.AdditionalProperties = null;
        return snapshot;
    }

    private static async Task<string?> SaveAsync(
        Desk desk,
        IAnswer answer,
        ChatResponse response,
        List<ChatMessage> messages,
        List<Fact> decisions,
        int attempt)
    {
        IReadOnlyList<Decision> proposed;
        try
        {
            proposed = answer.Read(response.Text);
        }
        catch (Exception error) when (error is JsonException or ValidationException)
        {
            var problem = error.Message;
            if (attempt == 2)
            {
                throw new AiAnswerException(problem);
            }

            messages.Add(new(ChatRole.Assistant, response.Text));
            messages.Add(new(ChatRole.User, $"Please correct the answer. {problem}"));
            return problem;
        }

        foreach (var decision in proposed)
        {
            decisions.Add(await desk.PutAsync(new FactKey<object>(decision.Name), decision.Value));
        }

        return null;
    }

    private static async Task RecordAsync(IAiJournal journal, AiCall call, Exception? failure)
    {
        try
        {
            await journal.RecordAsync(call);
        }
        catch (Exception journalError) when (failure is not null)
        {
            throw new AggregateException(failure, journalError);
        }
    }

    private (List<Card>, List<ChatMessage>) Present(Desk desk, IReadOnlyList<Fact> facts)
    {
        var cards = new List<Card>();
        var contents = new List<AIContent>();
        foreach (var (fact, card) in projections.Present(desk.Who, facts))
        {
            cards.Add(card);
            var label = $"{card.Fact}: ";
            contents.Add(new TextContent((card.Text.StartsWith(label, StringComparison.Ordinal)
                ? card.Text : label + card.Text) + "\n"));
            foreach (var source in media)
            {
                contents.AddRange(source.Render(fact.Value!));
            }
        }

        var messages = new List<ChatMessage>();
        if (instruction is not null)
        {
            messages.Add(new(ChatRole.System, instruction));
        }

        messages.Add(new(ChatRole.User, contents));
        return (cards, messages);
    }
}
