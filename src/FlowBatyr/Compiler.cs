using System.Reflection;
using System.Text.RegularExpressions;
using FocusBatyr;

namespace FlowBatyr;

internal sealed partial class Compiler(Type[] floors, IReadOnlyList<FactKey> bindings)
{
    private readonly List<FlowError> errors = [];
    private readonly Dictionary<string, Type?> homes = [];
    private readonly Dictionary<string, Role> roles = [];
    private readonly Dictionary<string, Definition> facts = [];
    private readonly List<Command> commands = [];

    internal PreparedFlow Build(FlowDefinition definition)
    {
        foreach (var floor in definition.Floors)
        {
            ReadFloor(floor);
        }

        foreach (var specialist in definition.Specialists)
        {
            ReadSpecialist(specialist);
        }

        foreach (var fact in definition.Facts)
        {
            ReadFact(fact);
        }

        ReadPlan(definition.Plan);
        Validate();
        if (errors.Count > 0)
        {
            throw new FlowDefinitionException(errors.Distinct().OrderBy(error => error.Line).ToArray());
        }

        return new PreparedFlow(definition, roles.Values.ToArray(), facts.Values.ToArray(), commands);
    }

    private void Error(int line, string message) => errors.Add(new FlowError(line, message));

    private void Unknown(int line, string kind, string name, IEnumerable<string> known) =>
        Error(line, $"Unknown {kind} '{name}'.{Spelling.Hint(name, known)}");

    private bool Required(int line, string kind, string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        Error(line, $"Expected non-empty {kind}.");
        return false;
    }

    private void ReadFloor(FloorDefinition floor)
    {
        if (!Required(floor.Line, "floor name", floor.Name) || !Required(floor.Line, "floor type", floor.TypeName))
        {
            return;
        }

        var candidates = floors.Where(type => type.Name == floor.TypeName && typeof(IFloor).IsAssignableFrom(type))
            .Distinct().ToArray();
        if (candidates.Length == 0)
        {
            Unknown(floor.Line, "floor type", floor.TypeName, floors.Select(type => type.Name));
        }
        else if (candidates.Length > 1)
        {
            Error(floor.Line, $"Ambiguous floor type '{floor.TypeName}'.");
        }

        if (!homes.TryAdd(floor.Name, candidates.FirstOrDefault()))
        {
            Error(floor.Line, $"Repeated floor '{floor.Name}'.");
        }
    }

    private void ReadSpecialist(SpecialistDefinition specialist)
    {
        if (!Required(specialist.Line, "specialist name", specialist.Name))
        {
            return;
        }

        if (specialist.Name == "everyone")
        {
            Error(specialist.Line, "The name 'everyone' is reserved for cards shared by all specialists.");
            return;
        }

        if (specialist.How is not null)
        {
            Required(specialist.Line, "How instruction", specialist.How);
        }

        if (specialist.Profile is not null)
        {
            Required(specialist.Line, "profile name", specialist.Profile);
            if (specialist.How is null)
            {
                Error(specialist.Line, $"Profile on '{specialist.Name}' requires How.");
            }
        }

        if (!roles.TryAdd(specialist.Name, new Role(specialist.Name, specialist.How, specialist.Profile)))
        {
            Error(specialist.Line, $"Repeated specialist '{specialist.Name}'.");
        }
    }

    private void ReadFact(FactDefinition source)
    {
        if (!Required(source.Line, "fact name", source.Name))
        {
            return;
        }

        var before = errors.Count;
        CheckSource(source);
        CheckShape(source);
        var fields = source.Fields.ToArray();
        var fact = new Definition(source.Name, source.Line)
        {
            By = source.By,
            Floor = source.Lives is null ? null : homes.GetValueOrDefault(source.Lives),
            Accumulates = source.Accumulates,
            Optional = source.Optional,
            Several = source.Several,
            Fields = fields,
            Options = ReadOptions(source.Options, fields),
            Cards = ReadCards(source.Seen, fields),
            Initial = source.Value?.ToArray()
        };
        ReadFieldOptions(source, fact);
        Bind(fact);
        if (!facts.TryAdd(fact.Name, fact))
        {
            Error(fact.Line, $"Repeated fact '{fact.Name}'.");
        }

        if (errors.Count > before)
        {
            invalidFacts.Add(fact.Name);
        }
    }

    private void CheckSource(FactDefinition fact)
    {
        if (fact.By is { } who && !roles.ContainsKey(who))
        {
            Unknown(fact.Line, "specialist", who, roles.Keys);
        }

        if (fact.From is not null)
        {
            Required(fact.Line, "source name", fact.From);
        }

        if (fact.Lives is { } home && !homes.ContainsKey(home))
        {
            Unknown(fact.Line, "floor", home, homes.Keys);
        }

        if (new[] { fact.By is not null, fact.From is not null, fact.Value is not null }.Count(given => given) != 1)
        {
            Error(fact.Line, $"Give '{fact.Name}' one source: By, From or Value.");
        }

        if (fact.Name == nameof(Review))
        {
            Error(fact.Line, "'Review' is supplied by the reviewer in the plan.");
        }

        if (fact.Name == PreparedFlow.TextFact.Name)
        {
            Error(fact.Line, $"'{fact.Name}' is reserved for the definition text.");
        }
    }

    private void CheckShape(FactDefinition fact)
    {
        if (fact.Fields.Any(string.IsNullOrWhiteSpace) || fact.Fields.Distinct().Count() != fact.Fields.Count)
        {
            Error(fact.Line, $"Empty or repeated field in '{fact.Name}'.");
        }

        if (fact.Several && fact.Options.Count == 0)
        {
            Error(fact.Line, $"'{fact.Name}' needs Options for Several.");
        }

        if (fact.Fields.Count > 0 && fact.Options.Count > 0)
        {
            Error(fact.Line, $"Use Options of a field on '{fact.Name}' with Fields.");
        }

        if (fact.Value is not { } items)
        {
            return;
        }

        CheckInitial(fact, items);
    }

    private void CheckInitial(FactDefinition fact, IReadOnlyList<string> items)
    {
        if (fact.Several && !fact.Optional && items.Count == 0)
        {
            Error(fact.Line, $"Choose at least one option for '{fact.Name}'.");
        }

        if (!fact.Several && items.Count != 1)
        {
            Error(fact.Line, $"'{fact.Name}' needs one initial value.");
        }

        if (fact.Several && items.Distinct().Count() != items.Count)
        {
            Error(fact.Line, $"Repeated option in '{fact.Name}'.");
        }

        foreach (var item in items)
        {
            if (Required(fact.Line, "value", item) && fact.Options.Count > 0 && !fact.Options.Any(o => o.Code == item))
            {
                Unknown(fact.Line, "option", item, fact.Options.Select(o => o.Code));
            }
        }
    }

    private void ReadFieldOptions(FactDefinition source, Definition fact)
    {
        foreach (var choice in source.FieldOptions)
        {
            if (!fact.Fields.Contains(choice.Field))
            {
                Unknown(choice.Line, $"field of '{fact.Name}'", choice.Field, fact.Fields);
            }

            if (fact.Limits.Any(limit => limit.Field == choice.Field))
            {
                Error(choice.Line, $"Repeated options for '{fact.Name}.{choice.Field}'.");
            }

            if (choice.Options.Count == 0)
            {
                Error(choice.Line, $"Expected options for '{fact.Name}.{choice.Field}'.");
            }

            var options = ReadOptions(choice.Options, fact.Fields);
            foreach (var card in options.SelectMany(option => option.Cards))
            {
                Error(card.Line, $"'{fact.Name}.{choice.Field}' cannot define a card for '{card.Who}'. Use Seen on the fact.");
            }

            fact.Limits.Add(new Limit(choice.Field, options));
        }
    }

    private IReadOnlyList<Option> ReadOptions(IReadOnlyList<OptionDefinition> options, string[] fields)
    {
        var result = new List<Option>();
        foreach (var item in options)
        {
            if (!Required(item.Line, "option code", item.Code))
            {
                continue;
            }

            if (result.Any(o => o.Code == item.Code))
            {
                Error(item.Line, $"Repeated option '{item.Code}'.");
            }

            if (string.IsNullOrWhiteSpace(item.Hint))
            {
                Error(item.Line, $"Give option '{item.Code}' one When description.");
            }

            result.Add(new Option(item.Code, item.Hint, ReadCards(item.Seen, fields)));
        }

        return result;
    }

    private IReadOnlyList<Words> ReadCards(IReadOnlyList<CardDefinition> cards, string[] fields)
    {
        var result = new List<Words>();
        foreach (var card in cards)
        {
            if (!Required(card.Line, "card audience", card.Who) || !Required(card.Line, "card text", card.Text))
            {
                continue;
            }

            if (card.Who != "everyone" && !roles.ContainsKey(card.Who))
            {
                Unknown(card.Line, "specialist", card.Who, roles.Keys);
            }

            if (result.Any(c => c.Who == card.Who))
            {
                Error(card.Line, $"Repeated card for '{card.Who}'.");
            }

            result.Add(new Words(card.Who, card.Text, card.Line));
            foreach (Match match in Words.Slot.Matches(card.Text))
            {
                var key = match.Groups[1].Value;
                if (key == "value" ? fields.Length > 0 : !fields.Contains(key) && !roles.ContainsKey(key))
                {
                    Unknown(card.Line, "field or specialist", key, fields.Concat(roles.Keys).Append("value"));
                }
            }
        }

        return result;
    }

    private void Bind(Definition fact)
    {
        var keys = bindings.Where(key => key.Name == fact.Name).ToArray();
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
        if (type.IsByRefLike || type.ContainsGenericParameters || typeof(IFloor).IsAssignableFrom(type))
        {
            return false;
        }

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0).ToArray();
        var model = fact.By is not null && roles.TryGetValue(fact.By, out var role) && role.How is not null;
        if (properties.Any(p => p.CustomAttributes.Any(a => a.AttributeType.IsGenericType &&
            a.AttributeType.GetGenericTypeDefinition() == typeof(OneOfAttribute<>))))
        {
            Error(fact.Line, $"'{fact.Name}' cannot use OneOf in a binding. Use Options of a field.");
            return false;
        }

        return (!model || (type.IsClass && !type.IsAbstract && properties.Length == fact.Fields.Length))
            && fact.Fields.All(field => properties.Any(p => p.Name == field && (!model || p.PropertyType == typeof(string))));
    }
}
