using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace FlowBatyr.Files;

/// <summary>Reads YAML with English keys into a portable flow definition.</summary>
public sealed class FlowFile
{
    private FlowFile()
    {
    }

    /// <summary>Reads the document structure and preserves the original source for diagnostics.</summary>
    public static FlowDefinition Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var reader = new DeserializerBuilder()
            .WithDuplicateKeyChecking()
            .WithEnforceNullability()
            .WithTypeMapping<IReadOnlyList<string>, List<string>>()
            .WithAttributeOverride<PlanCommand>(c => c.Line, new YamlIgnoreAttribute())
            .Build();
        using var input = new StringReader(text);
        var scanner = new Scanner(input);
        try
        {
            var document = reader.Deserialize<Document>(new Parser(scanner))
                ?? throw new YamlException("Expected a flow document.");
            return document.Definition().WithSource(text);
        }
        catch (YamlException error)
        {
            var position = error is SyntaxErrorException ? scanner.CurrentPosition : error.Start;
            var message = error.InnerException?.Message ?? error.Message;
            throw new FlowFileException([new FlowError((int)position.Line, message)]);
        }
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
