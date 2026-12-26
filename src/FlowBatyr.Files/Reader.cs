using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader
{
    private readonly List<FlowError> errors = [];

    internal FlowDefinition Read(string text)
    {
        var root = Block(Parse(text), "file", "Floors", "Specialists", "Facts", "Plan");
        var definition = new FlowDefinition
        {
            Floors = Pairs(Node(root, "Floors"), "Floors")
                .Select(entry => new FloorDefinition(entry.Name, Scalar(entry.Value), entry.Line)).ToArray(),
            Specialists = Pairs(Node(root, "Specialists"), "Specialists").Select(Specialist).ToArray(),
            Facts = Pairs(Node(root, "Facts"), "Facts").Select(Fact).ToArray(),
            Plan = Sequence(Node(root, "Plan"), "Plan").Select(Command).ToArray()
        };
        if (errors.Count > 0)
        {
            throw new FlowFileException(errors.Distinct().OrderBy(e => e.Line).ToArray());
        }

        return definition;
    }

    private static YamlNode Parse(string text)
    {
        var yaml = new YamlStream();
        try
        {
            yaml.Load(new StringReader(text));
        }
        catch (YamlException error)
        {
            var line = Math.Max(1, (int)error.Start.Line);
            var source = text.Split('\n').ElementAtOrDefault(line - 1) ?? "";
            var message = SyntaxProblem(source, error);
            throw new FlowFileException([new FlowError(line, message)]);
        }

        if (yaml.Documents.Count != 1)
        {
            throw new FlowFileException([new FlowError(1, "Expected one YAML document.")]);
        }

        return yaml.Documents[0].RootNode;
    }

    private static string SyntaxProblem(string source, YamlException error)
    {
        if (source.TakeWhile(char.IsWhiteSpace).Contains('\t'))
        {
            return "Use spaces instead of tabs for indentation.";
        }

        if (error.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return "This name was already used in this section. Give each entry a unique name.";
        }

        return $"Check YAML indentation and quote text containing ': '. {error.Message}";
    }

    private SpecialistDefinition Specialist(Entry entry)
    {
        var role = Block(entry.Value, entry.Name, "How", "Profile");
        var name = Word(entry.Name) == "everyone" ? "everyone" : entry.Name;
        return new SpecialistDefinition(name, Get(role, "How"), Get(role, "Profile"), entry.Line);
    }

    private PlanCommand Command(YamlNode node)
    {
        var command = Block(node, "Plan", "Call", "Together", "Lead", "Answer", "Reviewer", "Attempts");
        return new PlanCommand
        {
            Line = Line(node),
            Call = Get(command, "Call"),
            Together = Node(command, "Together") is { } group
                ? Sequence(group, "Together").Select(Scalar).ToArray() : null,
            Lead = Get(command, "Lead"),
            Answer = Get(command, "Answer"),
            Reviewer = Get(command, "Reviewer"),
            Attempts = Integer(Node(command, "Attempts"), "Attempts")
        };
    }

    private static readonly string[] FactWords =
    [
        "By", "From", "Value", "Lives", "Accumulates", "Optional",
        "Several", "Fields", "Seen", "Options", "Options of "
    ];

    private FactDefinition Fact(Entry entry)
    {
        var fact = Block(entry.Value, entry.Name, FactWords);
        return new FactDefinition(entry.Name, entry.Line)
        {
            By = Get(fact, "By"),
            From = Get(fact, "From"),
            Value = Values(Node(fact, "Value")),
            Lives = Get(fact, "Lives"),
            Accumulates = Flag(fact, "Accumulates"),
            Optional = Flag(fact, "Optional"),
            Several = Flag(fact, "Several"),
            Fields = Values(Node(fact, "Fields")) ?? [],
            Seen = Cards(Pairs(Node(fact, "Seen"), "Seen")),
            Options = Options(Node(fact, "Options")),
            FieldOptions = fact.Where(item => item.Name.StartsWith("Options of ", StringComparison.Ordinal))
                .Select(item => new FieldOptions(item.Name["Options of ".Length..], Options(item.Value), item.Line))
                .ToArray()
        };
    }

    private IReadOnlyList<OptionDefinition> Options(YamlNode? node) =>
        Pairs(node, "Options").Select(Option).ToArray();

    private OptionDefinition Option(Entry entry)
    {
        if (entry.Value is YamlScalarNode)
        {
            return new OptionDefinition(entry.Name, Scalar(entry.Value), entry.Line);
        }

        var parts = Pairs(entry.Value, entry.Name).ToArray();
        var hints = parts.Where(part => Word(part.Name) == "When").ToArray();
        if (hints.Length > 1)
        {
            Error(hints[1].Line, $"Repeated 'When' in '{entry.Name}'.");
        }

        var hint = hints.Length == 0 ? "" : Scalar(hints[0].Value);
        return new OptionDefinition(entry.Name, hint, entry.Line)
        {
            Seen = Cards(parts.Except(hints))
        };
    }

    private IReadOnlyList<CardDefinition> Cards(IEnumerable<Entry> entries)
    {
        var cards = new List<CardDefinition>();
        foreach (var entry in entries)
        {
            var who = Word(entry.Name) == "everyone" ? "everyone" : entry.Name;
            if (cards.Any(card => card.Who == who))
            {
                Error(entry.Line, $"Repeated card for '{who}'.");
            }

            cards.Add(new CardDefinition(who, Scalar(entry.Value), entry.Line));
        }

        return cards;
    }
}
