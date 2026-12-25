using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

/// <summary>Receives one record for each model attempt.</summary>
public interface IAiJournal
{
    /// <summary>Records the request before sending it to the model.</summary>
    Task StartedAsync(AiCall call) => Task.CompletedTask;

    /// <summary>Records the call even when the desk was canceled.</summary>
    Task RecordAsync(AiCall call);
}

/// <summary>The input, reply and recorded facts of one model attempt.</summary>
public sealed record AiCall(
    Guid Desk, string Who, string? Model, IReadOnlyList<Card> Cards, IReadOnlyList<ChatMessage> Messages,
    ChatOptions Options, int Attempt, string? Answer, UsageDetails? Usage, TimeSpan Duration, string? Problem,
    IReadOnlyList<Fact> Decisions, CallState? State = null);

/// <summary>The model gave two invalid answers.</summary>
public sealed class AiAnswerException(string reason) : Exception(reason);
