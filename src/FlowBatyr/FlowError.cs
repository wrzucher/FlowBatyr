namespace FlowBatyr;

/// <summary>A problem in the source. Line zero denotes a definition supplied without locations.</summary>
public sealed record FlowError(int Line, string Message)
{
    /// <summary>Includes the source line when available.</summary>
    public override string ToString() => Line > 0 ? $"Line {Line}: {Message}" : Message;
}

/// <summary>The supplied definition cannot be built into a plan.</summary>
public sealed class FlowDefinitionException : Exception
{
    internal FlowDefinitionException(IReadOnlyList<FlowError> errors)
        : base(string.Join(Environment.NewLine, errors)) => Errors = errors;

    /// <summary>Problems found while building the plan.</summary>
    public IReadOnlyList<FlowError> Errors
    {
        get;
    }
}
