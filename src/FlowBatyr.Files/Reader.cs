using FocusBatyr;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader(Type[] floors)
{
    private readonly List<FlowFileError> errors = [];
    private readonly Dictionary<string, Type?> homes = [];
    private readonly Dictionary<string, Role> roles = [];
    private readonly Dictionary<string, Definition> facts = [];
    private readonly List<List<FileStep>> rows = [];

    internal FlowFile Read(string text)
    {
        var root = Block(Parse(text), "file", "Floors", "Specialists", "Facts", "Plan");
        ReadFloors(root.GetValueOrDefault("Floors"));
        ReadSpecialists(root.GetValueOrDefault("Specialists"));
        foreach (var entry in Pairs(root.GetValueOrDefault("Facts"), "Facts"))
        {
            ReadFact(entry);
        }

        ReadPlan(root.GetValueOrDefault("Plan"));
        Validate();
        if (errors.Count > 0)
        {
            throw new FlowFileException(errors.Distinct().OrderBy(e => e.Line).ToArray());
        }

        return new FlowFile(text, floors, roles, facts.Values.ToArray(), rows);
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
            throw new FlowFileException([new FlowFileError(line, message)]);
        }

        if (yaml.Documents.Count != 1)
        {
            throw new FlowFileException([new FlowFileError(1, "Expected one YAML document.")]);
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

    private void ReadFloors(YamlNode? node)
    {
        foreach (var entry in Pairs(node, "Floors"))
        {
            var name = Scalar(entry.Value);
            var floor = floors.FirstOrDefault(t => t.Name == name && typeof(IFloor).IsAssignableFrom(t));
            if (floor is null)
            {
                Unknown(entry.Line, "floor type", name, floors.Select(t => t.Name));
            }

            homes[entry.Name] = floor;
        }
    }

    private void ReadSpecialists(YamlNode? node)
    {
        foreach (var entry in Pairs(node, "Specialists"))
        {
            var role = Block(entry.Value, entry.Name, "How", "Model");
            roles[entry.Name] = new Role(Get(role, "How"), Get(role, "Model"));
        }
    }

    private void ReadPlan(YamlNode? node)
    {
        if (node is not YamlSequenceNode plan)
        {
            Error(node is null ? 1 : Line(node), "Expected a list of steps under Plan.");
            return;
        }

        if (plan.Children.Count == 0)
        {
            Error(Line(plan), "Plan needs at least one step.");
        }

        foreach (var step in plan)
        {
            ReadRow(step);
        }
    }

    private static readonly string[] FactWords =
    [
        "By", "From", "Value", "Lives", "Accumulates", "Optional",
        "Several", "Fields", "Seen", "Options", "Options of "
    ];

    private void ReadFact(Entry entry)
    {
        var before = errors.Count;
        var map = Block(entry.Value, entry.Name, FactWords);
        var fact = Define(entry, map);
        ReadFieldOptions(entry, map, fact);
        facts[entry.Name] = fact;
        if (errors.Count > before)
        {
            invalidFacts.Add(entry.Name);
        }
    }

    private Definition Define(Entry entry, Dictionary<string, YamlNode> map)
    {
        var name = entry.Name;
        var by = Get(map, "By");
        var home = Get(map, "Lives");
        CheckSource(entry, map, by, home);

        var fields = map.TryGetValue("Fields", out var list) ? Names(list).Select(n => n.Name).ToArray() : [];
        if (fields.Distinct().Count() != fields.Length)
        {
            Error(Line(map["Fields"]), $"Repeated field in '{name}'.");
        }

        var several = Flag(map, "Several");
        var options = ReadOptions(map.GetValueOrDefault("Options"), fields);
        if (several && options.Count == 0)
        {
            Error(Line(map["Several"]), $"'{name}' needs Options for Several.");
        }

        if (fields.Length > 0 && options.Count > 0)
        {
            Error(entry.Line, $"Use Options of a field on '{name}' with Fields.");
        }

        return new Definition(name, entry.Line)
        {
            By = by,
            Floor = home is null ? null : homes.GetValueOrDefault(home),
            Accumulates = Flag(map, "Accumulates"),
            Optional = Flag(map, "Optional"),
            Several = several,
            Fields = fields,
            Options = options,
            Cards = ReadCards(Pairs(map.GetValueOrDefault("Seen"), "Seen"), fields),
            Value = map.TryGetValue("Value", out var value) ? Initial(value, several, options) : null
        };
    }

    private void CheckSource(Entry entry, Dictionary<string, YamlNode> map, string? by, string? home)
    {
        var name = entry.Name;
        if (by is not null && !roles.ContainsKey(by))
        {
            Unknown(Line(map["By"]), "specialist", by, roles.Keys);
        }

        if (home is not null && !homes.ContainsKey(home))
        {
            Unknown(Line(map["Lives"]), "floor", home, homes.Keys);
        }

        if (new[] { "By", "From", "Value" }.Count(map.ContainsKey) != 1)
        {
            Error(entry.Line, $"Give '{name}' one source: By, From or Value.");
        }

        if (name == nameof(FlowRun))
        {
            Error(entry.Line, "'FlowRun' is reserved for the current run.");
        }

        if (name == FlowFile.TextFact.Name)
        {
            Error(entry.Line, $"'{name}' is reserved for the file text.");
        }
    }

    private void ReadFieldOptions(Entry entry, Dictionary<string, YamlNode> map, Definition fact)
    {
        var name = fact.Name;
        var fields = fact.Fields;
        foreach (var (key, limits) in map.Where(pair => pair.Key.StartsWith("Options of ", StringComparison.Ordinal)))
        {
            var field = key["Options of ".Length..];
            if (!fields.Contains(field))
            {
                var source = Pairs(entry.Value, name).First(e => Word(e.Name) == key);
                Unknown(source.Line, $"field of '{name}'", field, fields);
            }

            fact.Limits[field] = ReadOptions(limits, fields);
        }
    }

    private object Initial(YamlNode value, bool several, Dictionary<string, Option> options)
    {
        var items = several ? Names(value).ToArray() : [new Entry(Scalar(value), Line(value), value)];
        foreach (var item in items)
        {
            if (options.Count > 0 && !options.ContainsKey(item.Name))
            {
                Unknown(item.Line, "option", item.Name, options.Keys);
            }
        }

        return several ? items.Select(i => i.Name).ToArray() : items[0].Name;
    }

    private Dictionary<string, Option> ReadOptions(YamlNode? node, string[] fields)
    {
        var result = new Dictionary<string, Option>();
        foreach (var item in Pairs(node, "Options"))
        {
            if (item.Value is YamlScalarNode)
            {
                result[item.Name] = new Option(Scalar(item.Value), []);
            }
            else
            {
                var entries = Pairs(item.Value, item.Name).ToArray();
                var hints = entries.Where(e => Word(e.Name) == "When").ToArray();
                if (hints.Length != 1)
                {
                    Error(item.Line, $"Give option '{item.Name}' one When description.");
                }

                var hint = hints.Length == 0 ? "" : Scalar(hints[0].Value);
                result[item.Name] = new Option(hint, ReadCards(entries.Except(hints), fields));
            }
        }

        return result;
    }

    private Dictionary<string, Words> ReadCards(IEnumerable<Entry> entries, string[] fields)
    {
        var result = new Dictionary<string, Words>();
        foreach (var entry in entries)
        {
            var who = Word(entry.Name) == "everyone" ? "everyone" : entry.Name;
            if (who != "everyone" && !roles.ContainsKey(who))
            {
                Unknown(entry.Line, "specialist", who, roles.Keys);
            }

            var words = new Words(Scalar(entry.Value), entry.Line);
            if (!result.TryAdd(who, words))
            {
                Error(entry.Line, $"Repeated card for '{who}'.");
            }

            foreach (System.Text.RegularExpressions.Match match in Words.Slot.Matches(words.Text))
            {
                var key = match.Groups[1].Value;
                if (key != "value" && !fields.Contains(key) && !roles.ContainsKey(key))
                {
                    Unknown(entry.Line, "field or specialist", key, fields.Concat(roles.Keys).Append("value"));
                }
            }
        }

        return result;
    }
}
