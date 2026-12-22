using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

/// <summary>Receives one record for each model attempt.</summary>
public interface IAiJournal
{
    /// <summary>Records the call even when the desk was canceled.</summary>
    Task RecordAsync(AiCall call);
}

/// <summary>The input, reply and recorded facts of one model attempt.</summary>
public sealed record AiCall(
    string Who, string? Model, IReadOnlyList<Card> Cards, IReadOnlyList<ChatMessage> Messages,
    ChatOptions Options, int Attempt, string? Answer, UsageDetails? Usage, TimeSpan Duration, string? Problem,
    IReadOnlyList<Fact> Decisions);

/// <summary>The model gave two invalid answers.</summary>
public sealed class AiAnswerException(string reason) : Exception(reason);
