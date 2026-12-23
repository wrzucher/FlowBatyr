using System.Text.RegularExpressions;

namespace FlowBatyr.Files;

internal sealed record Role(string? How, string? Model);

internal sealed record Words(string Text, int Line)
{
    internal static readonly Regex Slot = new(@"\{([^{}\r\n]+)\}");
}

internal sealed record Option(string Hint, Dictionary<string, Words> Cards);

internal sealed class Definition(string name, int line)
{
    internal string Name => name;

    internal int Line => line;

    internal string? By
    {
        get; init;
    }

    internal Type? Floor
    {
        get; init;
    }

    internal object? Value
    {
        get; init;
    }

    internal bool Accumulates
    {
        get; init;
    }

    internal bool Optional
    {
        get; init;
    }

    internal bool Several
    {
        get; init;
    }

    internal string[] Fields { get; init; } = [];

    internal Dictionary<string, Words> Cards { get; init; } = [];

    internal Dictionary<string, Option> Options { get; init; } = [];

    internal Dictionary<string, Dictionary<string, Option>> Limits { get; } = [];

    internal Words? Template(string who, string? option)
    {
        var selected = option is null ? null : Options.GetValueOrDefault(option)?.Cards;
        return selected?.GetValueOrDefault(who) ?? selected?.GetValueOrDefault("everyone")
            ?? Cards.GetValueOrDefault(who) ?? Cards.GetValueOrDefault("everyone");
    }

    internal bool Visible(string who) =>
        Template(who, null) is not null || Options.Keys.Any(code => Template(who, code) is not null);

    internal string? Render(string who, object value)
    {
        if (value is IEnumerable<string> choices)
        {
            var cards = choices.Select(code => Render(who, code)).OfType<string>().ToArray();
            return cards.Length == 0 ? null : string.Join("\n", cards);
        }

        var template = Template(who, value as string);
        if (template is null)
        {
            return null;
        }

        var hidden = false;
        var text = Words.Slot.Replace(template.Text, match =>
        {
            var key = match.Groups[1].Value;
            if (key == "value")
            {
                return value.ToString()!;
            }

            if (Fields.Contains(key))
            {
                return FieldText(value, key);
            }

            var other = Render(key, value);
            if (other is null)
            {
                hidden = true;
            }

            return other ?? "";
        });
        return hidden ? null : text;
    }

    private static string FieldText(object value, string key)
    {
        var field = value is System.Collections.IDictionary fields
            ? fields[key]
            : value.GetType().GetProperty(key)?.GetValue(value);
        return field?.ToString() ?? "unknown";
    }
}

internal sealed record FileCondition(Definition Fact, string Code);

internal sealed record FileStep(Definition Fact, List<FileCondition> Conditions, int Returns, string? Required);
