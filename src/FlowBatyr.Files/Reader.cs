using FocusBatyr;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader(Type[] floors, IReadOnlyList<FactKey> bindings)
{
    private readonly List<FlowFileError> errors = [];
    private readonly Dictionary<string, Type?> homes = [];
    private readonly Dictionary<string, Role> roles = [];
    private readonly Dictionary<string, Definition> facts = [];
    private readonly List<Command> commands = [];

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

        return new FlowFile(text, roles.Values.ToArray(), facts.Values.ToArray(), commands);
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
            roles[entry.Name] = new Role(entry.Name, Get(role, "How"), Get(role, "Model"));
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
            ReadCommand(step);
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
        if (entry.Name.Length == 0)
        {
            return;
        }

        var fact = Define(entry, map);
        ReadFieldOptions(entry, map, fact);
        Bind(fact);
        facts[entry.Name] = fact;
        if (errors.Count > before)
        {
            invalidFacts.Add(entry.Name);
        }
    }

    private void Bind(Definition fact)
    {
        var keys = bindings.Where(k => k.Name == fact.Name).ToArray();
        var type = keys.FirstOrDefault()?.Type;
        if (keys.Length > 1)
        {
            Error(fact.Line, $"Repeated binding for '{fact.Name}'.");
        }

        if (fact.Fields.Length == 0)
        {
            var expected = fact.Several ? typeof(string[]) : typeof(string);
            if (type is not null && type != expected)
            {
                Error(fact.Line, $"'{fact.Name}' requires a {expected.Name} key.");
            }

            type = expected;
        }
        else if (type is null || fact.Initial is not null || !SupportsFields(fact, type))
        {
            Error(fact.Line, $"'{fact.Name}' needs a compatible typed key for Fields and a By or From source.");
            return;
        }

        fact.Binding = Binding.Create(type, fact.Name);
    }

    private bool SupportsFields(Definition fact, Type type)
    {
        var properties = type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0).ToArray();
        var model = fact.By is not null && roles.TryGetValue(fact.By, out var role) && role.How is not null;
        if (properties.Any(p => p.CustomAttributes.Any(a => a.AttributeType.IsGenericType &&
            a.AttributeType.GetGenericTypeDefinition() == typeof(OneOfAttribute<>))))
        {
            Error(fact.Line, $"'{fact.Name}' cannot use OneOf in a file binding. Use Options of a field.");
            return false;
        }

        return (!model || (type.IsClass && !type.IsAbstract && properties.Length == fact.Fields.Length))
            && fact.Fields.All(field => properties.Any(p => p.Name == field && (!model || p.PropertyType == typeof(string))));
    }

    private Definition Define(Entry entry, BlockMap map)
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
            Initial = map.TryGetValue("Value", out var value) ? Initial(value, several, options) : null
        };
    }

    private void CheckSource(Entry entry, BlockMap map, string? by, string? home)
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

        if (name == nameof(Review))
        {
            Error(entry.Line, "'Review' is supplied by the reviewer in the plan.");
        }

        if (name == FlowFile.TextFact.Name)
        {
            Error(entry.Line, $"'{name}' is reserved for the file text.");
        }
    }

    private void ReadFieldOptions(Entry entry, BlockMap map, Definition fact)
    {
        var name = fact.Name;
        var fields = fact.Fields;
        foreach (var key in map.Keys.Where(key => key.StartsWith("Options of ", StringComparison.Ordinal)))
        {
            var field = key["Options of ".Length..];
            if (!fields.Contains(field))
            {
                var source = Pairs(entry.Value, name).First(e => Word(e.Name) == key);
                Unknown(source.Line, $"field of '{name}'", field, fields);
            }

            var options = ReadOptions(map[key], fields);
            foreach (var card in options.SelectMany(option => option.Cards))
            {
                Error(card.Line, $"'{name}.{field}' cannot define a card for '{card.Who}'. Use Seen on the fact.");
            }

            fact.Limits.Add(new Limit(field, options));
        }
    }

    private string[] Initial(YamlNode value, bool several, IReadOnlyList<Option> options)
    {
        var items = several ? Names(value).ToArray() : [new Entry(Scalar(value), Line(value), value)];
        foreach (var item in items)
        {
            if (options.Count > 0 && !options.Any(o => o.Code == item.Name))
            {
                Unknown(item.Line, "option", item.Name, options.Select(o => o.Code));
            }
        }

        return items.Select(i => i.Name).ToArray();
    }

    private IReadOnlyList<Option> ReadOptions(YamlNode? node, string[] fields)
    {
        var result = new List<Option>();
        foreach (var item in Pairs(node, "Options"))
        {
            if (item.Value is YamlScalarNode)
            {
                result.Add(new Option(item.Name, Scalar(item.Value), []));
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
                result.Add(new Option(item.Name, hint, ReadCards(entries.Except(hints), fields)));
            }
        }

        return result;
    }

    private IReadOnlyList<Words> ReadCards(IEnumerable<Entry> entries, string[] fields)
    {
        var result = new List<Words>();
        foreach (var entry in entries)
        {
            var who = Word(entry.Name) == "everyone" ? "everyone" : entry.Name;
            if (who != "everyone" && !roles.ContainsKey(who))
            {
                Unknown(entry.Line, "specialist", who, roles.Keys);
            }

            var words = new Words(who, Scalar(entry.Value), entry.Line);
            if (result.Any(c => c.Who == who))
            {
                Error(entry.Line, $"Repeated card for '{who}'.");
            }

            result.Add(words);
            foreach (System.Text.RegularExpressions.Match match in Words.Slot.Matches(words.Text))
            {
                var key = match.Groups[1].Value;
                if (key == "value" ? fields.Length > 0 : !fields.Contains(key) && !roles.ContainsKey(key))
                {
                    Unknown(entry.Line, "field or specialist", key, fields.Concat(roles.Keys).Append("value"));
                }
            }
        }

        return result;
    }
}
