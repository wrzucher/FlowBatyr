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
    IReadOnlyList<Fact> Decisions, CallState? State = null)
{
    /// <summary>Identifies this request across its start and completion records.</summary>
    public Guid RequestId { get; init; } = Guid.NewGuid();

    /// <summary>Gets the profile key requested by the caller.</summary>
    public string? Profile
    {
        get; init;
    }

    /// <summary>Gets the selection reason reported by the profile provider.</summary>
    public string? ProfileReason
    {
        get; init;
    }

    /// <summary>Gets the model ID reported by the response, if supplied.</summary>
    public string? ResponseModel
    {
        get; init;
    }
}

/// <summary>The model did not provide a valid answer within the allowed attempts.</summary>
public sealed class AiAnswerException(string reason) : Exception(reason);
