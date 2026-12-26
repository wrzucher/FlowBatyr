using FocusBatyr;

namespace FlowBatyr;

/// <summary>The outcome of a single specialist invocation.</summary>
public enum CallState
{
    /// <summary>The specialist returned normally.</summary>
    Completed,

    /// <summary>Resolution or execution failed.</summary>
    Failed,

    /// <summary>The desk, its scope or the caller canceled this invocation.</summary>
    Canceled
}

/// <summary>An invocation with its exact observations, committed versions and optional exception.</summary>
/// <remarks>The desk ID is empty if no desk was opened. The run ID is null for a direct call.</remarks>
public sealed record Call(
    Guid Desk,
    string Who,
    CallState State,
    IReadOnlyList<FactRef> Taken,
    IReadOnlyList<Fact> Written,
    Exception? Error = null,
    Guid? RunId = null)
{
    /// <summary>Names of the enclosing child flows, outermost first. Empty for the main plan and direct calls.</summary>
    public IReadOnlyList<string> FlowPath { get; init; } = [];

    /// <summary>Returns the single review of this exact draft from a successful call, or null.</summary>
    public Review? ReviewOf(Fact draft)
    {
        if (State != CallState.Completed || Written.OfType<Fact<Review>>().ToArray() is not [var verdict])
        {
            return null;
        }

        var references = verdict.BasedOn.Where(input => input.Name == draft.Name);
        return references.SequenceEqual([draft.Ref]) ? verdict.Value : null;
    }
}

/// <summary>A decision about the draft cited by this fact's direct inputs.</summary>
public sealed record Review(bool Approved, string? Comment = null);

/// <summary>The reason the plan ended.</summary>
public enum FlowState
{
    /// <summary>All calls succeeded and the lead, if present, met the answer requirements.</summary>
    Settled,

    /// <summary>A call failed.</summary>
    Failed,

    /// <summary>Execution was canceled.</summary>
    Canceled,

    /// <summary>The lead did not write exactly one usable answer.</summary>
    NoAnswer,

    /// <summary>No unambiguous review of this exact draft was written.</summary>
    Unverified,

    /// <summary>The last allowed attempt was rejected.</summary>
    Rejected
}

/// <summary>The outcome of one run, the admitted answer and the call that ended the run early, if any.</summary>
/// <remarks>The run ID links this outcome to the calls in the journal.</remarks>
public sealed record FlowResult(Guid RunId, FlowState State, Fact? Answer, Call? StoppedAt)
{
    /// <summary>Whether the plan completed successfully, with or without a lead.</summary>
    public bool Settled => State == FlowState.Settled;
}
