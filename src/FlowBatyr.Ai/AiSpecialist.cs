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
            await AttemptAsync(desk, cards, messages, settings, answer, 2);
    }

    private async Task<bool> AttemptAsync(Desk desk, IReadOnlyList<Card> cards, List<ChatMessage> messages,
        ChatOptions settings, IAnswer answer, int attempt)
    {
        desk.Token.ThrowIfCancellationRequested();
        var sent = messages.ToArray();
        var decisions = new List<Fact>();
        ChatResponse? response = null;
        Exception? failure = null;
        string? problem = null;
        var start = Stopwatch.GetTimestamp();
        TimeSpan? duration = null;
        try
        {
            response = await client.GetResponseAsync(sent, settings.Clone(), desk.Token);
            duration = Stopwatch.GetElapsedTime(start);
            desk.Token.ThrowIfCancellationRequested();
            IReadOnlyList<Decision> proposed;
            try
            {
                proposed = answer.Read(response.Text);
            }
            catch (Exception error) when (error is JsonException or ValidationException)
            {
                problem = error.Message;
                if (attempt == 2) throw new AiAnswerException(problem);
                messages.Add(new(ChatRole.Assistant, response.Text));
                messages.Add(new(ChatRole.User, $"Please correct the answer. {problem}"));
                return false;
            }

            foreach (var decision in proposed)
                decisions.Add(await desk.PutAsync(new FactKey<object>(decision.Name), decision.Value));
            return true;
        }
        catch (Exception error)
        {
            failure = error;
            problem = error.Message;
            throw;
        }
        finally
        {
            if (journal is not null)
            {
                var snapshot = settings.Clone();
                snapshot.RawRepresentationFactory = null;
                snapshot.AdditionalProperties = null;
                var call = new AiCall(desk.Who, model ?? response?.ModelId ?? settings.ModelId, cards, sent,
                    snapshot, attempt, response?.Text, response?.Usage, duration ?? Stopwatch.GetElapsedTime(start),
                    problem, decisions);
                await RecordAsync(journal, call, failure);
            }
        }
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
            foreach (var source in media) contents.AddRange(source.Render(fact.Value!));
        }

        var messages = new List<ChatMessage>();
        if (instruction is not null) messages.Add(new(ChatRole.System, instruction));
        messages.Add(new(ChatRole.User, contents));
        return (cards, messages);
    }
}
