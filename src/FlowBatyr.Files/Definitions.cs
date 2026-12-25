using System.Text.RegularExpressions;
using FocusBatyr;

namespace FlowBatyr.Files;

internal sealed record Role(string Name, string? How, string? Model);

internal sealed record Words(string Who, string Text, int Line)
{
    internal static readonly Regex Slot = new(@"\{([^{}\r\n]+)\}");
}

internal sealed record Option(string Code, string Hint, IReadOnlyList<Words> Cards);

internal sealed record Limit(string Field, IReadOnlyList<Option> Options);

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

    internal string[]? Initial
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

    internal IReadOnlyList<Words> Cards { get; init; } = [];

    internal IReadOnlyList<Option> Options { get; init; } = [];

    internal List<Limit> Limits { get; } = [];

    internal Binding Binding { get; set; } = null!;

    internal FactKey<string> CardKey { get; } = new(name);

    internal IReadOnlyList<Option> Allowed(string field) =>
        Limits.FirstOrDefault(limit => limit.Field == field)?.Options ?? [];

    internal Words? Template(string who, string? option)
    {
        var selected = Options.FirstOrDefault(o => o.Code == option);
        return selected?.Cards.FirstOrDefault(c => c.Who == who)
            ?? selected?.Cards.FirstOrDefault(c => c.Who == "everyone")
            ?? Cards.FirstOrDefault(c => c.Who == who)
            ?? Cards.FirstOrDefault(c => c.Who == "everyone");
    }

    internal bool Visible(string who) =>
        Template(who, null) is not null || Options.Any(o => Template(who, o.Code) is not null);

    internal string? Render<T>(string who, T value)
    {
        if (value is string[] choices)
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
                return value as string ?? "";
            }

            if (Fields.Contains(key))
            {
                return typeof(T).GetProperty(key)?.GetValue(value)?.ToString() ?? "unknown";
            }

            var other = Render(key, value);
            hidden |= other is null;
            return other ?? "";
        });
        return hidden ? null : text;
    }
}

internal sealed record Command(string[] Roles, int Line, Definition? Answer = null, string? Reviewer = null, int Attempts = 1);
