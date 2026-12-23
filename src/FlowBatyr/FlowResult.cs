namespace FlowBatyr;

/// <summary>The reason a run ended.</summary>
public enum FlowState
{
    /// <summary>All applicable decisions are current.</summary>
    Settled,
    /// <summary>A decision is due later.</summary>
    Waiting,
    /// <summary>A revision would exceed its allowance.</summary>
    ReturnsSpent,
    /// <summary>All work is done but a required decision failed its check.</summary>
    Rejected
}

/// <summary>The stage of a specialist's seat.</summary>
public enum FlowStepState
{
    /// <summary>The specialist is about to start.</summary>
    Seated,
    /// <summary>A decision was recorded.</summary>
    Decided,
    /// <summary>The specialist left the decision open.</summary>
    Waiting,
    /// <summary>The desk was canceled.</summary>
    Interrupted,
    /// <summary>The specialist failed.</summary>
    Failed
}

/// <summary>A seat and the changed inputs that prompted it.</summary>
public sealed record FlowStep(string Fact, string Who, FlowStepState State, int Returns, IReadOnlyList<string> Because)
{
    /// <summary>The version ID of the FlowRun that reported this step.</summary>
    public Guid Run
    {
        get; init;
    }
}

/// <summary>Lists the steps that stopped the run in plan order.</summary>
/// <remarks>Rejected and exhausted steps show Decided because their last decisions still stand.</remarks>
public sealed record FlowResult(FlowState State, IReadOnlyList<FlowStep> StoppedAt)
{
    /// <summary>Whether every applicable decision is current and meets its requirements.</summary>
    public bool Settled => State == FlowState.Settled;
}
