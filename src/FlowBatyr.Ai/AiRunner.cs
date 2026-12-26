using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

/// <summary>Asks a model using projected cards from an existing desk.</summary>
public sealed class AiRunner
{
    private readonly IAiProfileProvider profiles;
    private readonly IAiJournal? journal;
    private readonly Media[] media;

    /// <summary>Creates a runner for direct requests using the supplied profile provider.</summary>
    public AiRunner(IAiProfileProvider profiles, IAiJournal? journal = null)
        : this(profiles, journal, [])
    {
    }

    internal AiRunner(IAiProfileProvider profiles, IAiJournal? journal, Media[] media)
    {
        this.profiles = profiles;
        this.journal = journal;
        this.media = media;
    }

    /// <summary>Returns a validated structured reply without writing facts, even for properties marked with Put.</summary>
    /// <remarks>Supply the task on the desk. Omit cards to use current projections, or name cards to load deferred inputs. Set maxAttempts to two to allow one correction.</remarks>
    public async Task<T> AskAsync<T>(
        Desk desk,
        IReadOnlyList<FactKey>? cards = null,
        int maxAttempts = 1,
        string? profile = null)
    {
        ValidateAttempts(maxAttempts);
        // Direct replies use the same type restrictions as decisions.
        _ = new FactKey<T>(typeof(T).Name);
        var prompt = await QuestionAsync(desk, cards);
        var reply = new StructuredReply<T>(prompt.Cards.SelectMany(card => card.Sources).ToArray());
        return await SendAsync(desk, prompt, reply, profile, null, maxAttempts);
    }

    /// <summary>Returns a plain text reply without requesting a schema or writing facts.</summary>
    /// <remarks>Omit cards to use current projections. Set maxAttempts to two to allow one correction.</remarks>
    public async Task<string> AskAsync(
        Desk desk,
        IReadOnlyList<FactKey>? cards = null,
        int maxAttempts = 1,
        string? profile = null)
    {
        ValidateAttempts(maxAttempts);
        var prompt = await QuestionAsync(desk, cards);
        return await SendAsync(desk, prompt, new PlainTextReply(), profile, null, maxAttempts);
    }

    private async Task<Prompt> QuestionAsync(Desk desk, IReadOnlyList<FactKey>? cards)
    {
        var prompt = await new Presentation(cards, media).OpenAsync(desk, null);
        if (prompt.Cards.Count == 0)
        {
            throw new InvalidOperationException("A direct request needs a projected question or other visible content.");
        }

        return prompt;
    }

    internal static void ValidateAttempts(int maxAttempts)
    {
        if (maxAttempts is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), "Choose one or two model attempts.");
        }
    }

    internal async Task<T> SendAsync<T>(
        Desk desk,
        Prompt prompt,
        IReply<T> reply,
        string? profile,
        ChatOptions? options,
        int maxAttempts)
    {
        for (var number = 1; ; number++)
        {
            desk.Token.ThrowIfCancellationRequested();
            var messages = prompt.Messages.Select(message => message.Clone()).ToArray();
            var settings = Settings(options, reply.Format);
            var request = AiRequest.Create(desk.Who, profile, number, messages, settings);
            var selected = await profiles.ResolveAsync(request, desk.Token);
            desk.Token.ThrowIfCancellationRequested();
            settings.ModelId = selected.ModelId;
            var attempt = new Attempt<T>(desk, reply, journal);
            var entry = journal is null ? null : Start(desk, prompt, settings, profile, selected.Reason, number);
            try
            {
                return await attempt.SendAsync(selected.Client, messages, settings, entry);
            }
            catch (InvalidReply error)
            {
                if (number == maxAttempts)
                {
                    throw new AiAnswerException(error.Message);
                }

                prompt.Messages.Add(new(ChatRole.Assistant, error.Text));
                prompt.Messages.Add(new(ChatRole.User, $"Please correct the answer. {error.Message}"));
            }
        }
    }

    private static ChatOptions Settings(ChatOptions? options, ChatResponseFormat? format)
    {
        var settings = options?.Clone() ?? new ChatOptions();
        // The journal must contain the whole conversation. The provider alone selects the model.
        settings.ModelId = null;
        settings.Instructions = null;
        settings.ConversationId = null;
        settings.ContinuationToken = null;
        settings.AllowBackgroundResponses = false;
        settings.Tools = null;
        settings.ToolMode = null;
        settings.ResponseFormat = format;
        return settings;
    }

    private static AiCall Start(
        Desk desk,
        Prompt prompt,
        ChatOptions settings,
        string? profile,
        string? reason,
        int number)
    {
        var snapshot = settings.Clone();
        snapshot.RawRepresentationFactory = null;
        snapshot.AdditionalProperties = null;
        return new AiCall(
            desk.Id,
            desk.Who,
            settings.ModelId,
            prompt.Cards,
            prompt.Messages.Select(message => message.Clone()).ToArray(),
            snapshot,
            number,
            null,
            null,
            default,
            null,
            [])
        {
            Profile = profile,
            ProfileReason = reason
        };
    }

    private sealed class InvalidReply(string text, string problem) : Exception(problem)
    {
        internal string Text { get; } = text;
    }

    private sealed class Attempt<T>(Desk desk, IReply<T> reply, IAiJournal? journal)
    {
        private readonly List<Fact> written = [];
        private readonly Stopwatch timer = new();
        private ChatResponse? response;

        internal async Task<T> SendAsync(IChatClient client, ChatMessage[] messages, ChatOptions settings, AiCall? entry)
        {
            if (entry is not null)
            {
                await journal!.StartedAsync(entry);
            }

            Exception? failure = null;
            try
            {
                desk.Token.ThrowIfCancellationRequested();
                timer.Start();
                response = await client.GetResponseAsync(messages, settings, desk.Token);
                timer.Stop();
                desk.Token.ThrowIfCancellationRequested();
                var value = Read(response.Text);
                desk.Token.ThrowIfCancellationRequested();
                await reply.SaveAsync(desk, value, written);
                return value;
            }
            catch (Exception error)
            {
                failure = error;
                throw;
            }
            finally
            {
                if (entry is not null)
                {
                    await FinishAsync(entry, failure);
                }
            }
        }

        private T Read(string text)
        {
            try
            {
                return reply.Read(text);
            }
            catch (Exception error) when (error is JsonException or ValidationException)
            {
                throw new InvalidReply(text, error.Message);
            }
        }

        private async Task FinishAsync(AiCall entry, Exception? failure)
        {
            var result = entry with
            {
                ResponseModel = response?.ModelId,
                Answer = response?.Text,
                Usage = response?.Usage,
                Duration = timer.Elapsed,
                Problem = failure?.Message,
                Decisions = written.ToArray(),
                State = desk.Token.IsCancellationRequested ? CallState.Canceled
                    : failure is null ? CallState.Completed : CallState.Failed
            };
            try
            {
                await journal!.RecordAsync(result);
            }
            catch (Exception journalError) when (failure is not null)
            {
                throw new AggregateException(failure, journalError);
            }
        }
    }
}
