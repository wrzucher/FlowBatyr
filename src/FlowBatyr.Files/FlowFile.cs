namespace FlowBatyr.Files;

/// <summary>Reads English or Russian YAML into a portable flow definition.</summary>
public sealed class FlowFile
{
    private FlowFile()
    {
    }

    /// <summary>Reads the document structure and preserves the original source for diagnostics.</summary>
    public static FlowDefinition Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Reader().Read(text).WithSource(text);
    }
}

/// <summary>The input does not match the YAML document format.</summary>
public sealed class FlowFileException : Exception
{
    internal FlowFileException(IReadOnlyList<FlowError> errors)
        : base(string.Join(Environment.NewLine, errors)) => Errors = errors;

    /// <summary>Format problems with one-based source lines.</summary>
    public IReadOnlyList<FlowError> Errors
    {
        get;
    }
}
