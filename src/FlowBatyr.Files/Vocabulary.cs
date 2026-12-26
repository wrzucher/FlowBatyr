using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader
{
    private sealed record Entry(string Name, int Line, YamlNode Value);

    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["Этажи"] = "Floors",
        ["План"] = "Plan",
        ["Специалисты"] = "Specialists",
        ["Факты"] = "Facts",
        ["Одновременно"] = "Together",
        ["Позвать"] = "Call",
        ["Ведёт"] = "Lead",
        ["Ответ"] = "Answer",
        ["Проверяет"] = "Reviewer",
        ["Попыток"] = "Attempts",
        ["Как"] = "How",
        ["Профиль"] = "Profile",
        ["Model"] = "Profile",
        ["Модель"] = "Profile",
        ["Решает"] = "By",
        ["Кладёт"] = "From",
        ["Значение"] = "Value",
        ["Живёт"] = "Lives",
        ["Копится"] = "Accumulates",
        ["Можно пропустить"] = "Optional",
        ["Несколько"] = "Several",
        ["Поля"] = "Fields",
        ["Видят"] = "Seen",
        ["Варианты"] = "Options",
        ["Когда"] = "When",
        ["все"] = "everyone",
        ["да"] = "yes",
        ["нет"] = "no"
    };

    private static string Word(string key) => key.StartsWith("Варианты поля ", StringComparison.Ordinal)
        ? "Options of " + key["Варианты поля ".Length..] : Aliases.GetValueOrDefault(key, key);

    private static int Line(YamlNode node) => (int)node.Start.Line;

    private void Error(int line, string message) => errors.Add(new FlowError(line, message));

    private string Scalar(YamlNode node)
    {
        if (node is YamlScalarNode { Value: { } value } && !string.IsNullOrWhiteSpace(value))
        {
            return value.Trim();
        }

        Error(Line(node), "Expected non-empty text. Quote text containing a colon followed by a space.");
        return "";
    }

    private static YamlNode? Node(IReadOnlyList<Entry> entries, string key) =>
        entries.FirstOrDefault(entry => entry.Name == key)?.Value;

    private string? Get(IReadOnlyList<Entry> entries, string key) =>
        Node(entries, key) is { } node ? Scalar(node) : null;

    private bool Flag(IReadOnlyList<Entry> entries, string key)
    {
        if (Node(entries, key) is not { } node)
        {
            return false;
        }

        var value = Word(Scalar(node));
        if (value is not ("yes" or "no"))
        {
            Error(Line(node), $"Use yes or no for {key}.");
        }

        return value == "yes";
    }

    private int? Integer(YamlNode? node, string key)
    {
        if (node is null)
        {
            return null;
        }

        if (node is YamlScalarNode scalar && int.TryParse(scalar.Value, System.Globalization.CultureInfo.InvariantCulture, out var count))
        {
            return count;
        }

        Error(Line(node), $"Expected a whole number for {key}.");
        return null;
    }

    private IReadOnlyList<string>? Values(YamlNode? node) => node switch
    {
        null => null,
        YamlSequenceNode list => list.Children.Select(Scalar).ToArray(),
        _ => [Scalar(node)]
    };

    private IEnumerable<YamlNode> Sequence(YamlNode? node, string label)
    {
        if (node is YamlSequenceNode list)
        {
            return list.Children;
        }

        if (node is not null and not YamlScalarNode { Value: null or "" })
        {
            Error(Line(node), $"Expected a list under '{label}'.");
        }

        return [];
    }

    private IEnumerable<Entry> Pairs(YamlNode? node, string label)
    {
        if (node is null or YamlScalarNode { Value: null or "" })
        {
            yield break;
        }

        if (node is not YamlMappingNode map)
        {
            Error(Line(node), $"Expected names and values under '{label}'.");
            yield break;
        }

        foreach (var pair in map.Children)
        {
            yield return new Entry(Scalar(pair.Key), Line(pair.Key), pair.Value);
        }
    }

    private IReadOnlyList<Entry> Block(YamlNode node, string label, params string[] words)
    {
        var result = new List<Entry>();
        foreach (var entry in Pairs(node, label))
        {
            var key = Word(entry.Name);
            var fieldOptions = words.Contains("Options of ") && key.StartsWith("Options of ", StringComparison.Ordinal);
            if (!words.Contains(key) && !fieldOptions)
            {
                var aliases = Aliases.Where(pair => words.Contains(pair.Value)).Select(pair => pair.Key);
                var hint = Spelling.Hint(entry.Name, words.Concat(aliases));
                Error(entry.Line, $"Unknown word in '{label}' '{entry.Name}'.{hint}");
            }
            else if (result.Any(item => item.Name == key))
            {
                Error(entry.Line, $"Repeated '{key}' in '{label}'.");
            }
            else
            {
                result.Add(entry with
                {
                    Name = key
                });
            }
        }

        return result;
    }
}
