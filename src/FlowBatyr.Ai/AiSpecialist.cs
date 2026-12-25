using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed class AiSpecialist(IChatClient client, Presentation presentation,
    IAiJournal? journal, string? instruction, string? model, ChatOptions? options,
    Func<IReadOnlyList<Fact>, IAnswer> createAnswer, FactKey<string>? instructionSource, string? expectedSource) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        if (instructionSource is not null && (await desk.GetAsync(instructionSource))?.Value != expectedSource)
        {
            throw new FocusException("The instruction source does not match the prepared file.");
        }

        var prompt = await presentation.OpenAsync(desk, instruction);
        var answer = createAnswer(prompt.Cards.SelectMany(card => card.Sources).ToArray());
        var settings = options?.Clone() ?? new ChatOptions();
        // The journal must contain the whole conversation used for this seat.
        settings.Instructions = null;
        settings.ConversationId = null;
        settings.ContinuationToken = null;
        settings.AllowBackgroundResponses = false;
        settings.Tools = null;
        settings.ToolMode = null;
        settings.ResponseFormat = answer.Format;

        if (!await AttemptAsync(desk, prompt.Cards, prompt.Messages, settings, answer, 1))
        {
            await AttemptAsync(desk, prompt.Cards, prompt.Messages, settings, answer, 2);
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
        ChatResponse? response = null;
        Exception? failure = null;
        string? problem = null;
        var sent = messages.ToArray();
        var start = desk.Written.Count;
        var request = await StartAsync(desk, cards, sent, settings, attempt);

        var timer = Stopwatch.StartNew();
        try
        {
            desk.Token.ThrowIfCancellationRequested();
            response = await client.GetResponseAsync(sent, settings.Clone(), desk.Token);
            timer.Stop();
            desk.Token.ThrowIfCancellationRequested();
            problem = await SaveAsync(desk, answer, response, messages, attempt);
            return problem is null;
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            if (journal is not null && request is not null)
            {
                var result = new Outcome(response, timer.Elapsed, failure?.Message ?? problem, start);
                await RecordAsync(journal, Finish(request, desk, result), failure);
            }
        }
    }

    private async Task<AiCall?> StartAsync(
        Desk desk,
        IReadOnlyList<Card> cards,
        ChatMessage[] messages,
        ChatOptions settings,
        int attempt)
    {
        if (journal is null)
        {
            return null;
        }

        var request = new AiCall(
            desk.Id,
            desk.Who,
            model ?? settings.ModelId,
            cards,
            messages,
            Snapshot(settings),
            attempt,
            null,
            null,
            default,
            null,
            []);
        await journal.StartedAsync(request);
        return request;
    }

    private sealed record Outcome(ChatResponse? Response, TimeSpan Duration, string? Problem, int Start);

    private AiCall Finish(AiCall request, Desk desk, Outcome result) =>
        request with
        {
            Model = model ?? result.Response?.ModelId ?? request.Model,
            Answer = result.Response?.Text,
            Usage = result.Response?.Usage,
            Duration = result.Duration,
            Problem = result.Problem,
            Decisions = desk.Written.Skip(result.Start).ToArray(),
            State = desk.Token.IsCancellationRequested ? CallState.Canceled
                : result.Problem is null ? CallState.Completed : CallState.Failed
        };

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
            await decision.SaveAsync(desk);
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
}
