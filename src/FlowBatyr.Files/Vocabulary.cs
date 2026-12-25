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
        ["Модель"] = "Model",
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

    private void Error(int line, string message) => errors.Add(new FlowFileError(line, message));

    private string Scalar(YamlNode node)
    {
        if (node is YamlScalarNode { Value: { } value } && !string.IsNullOrWhiteSpace(value))
        {
            return value.Trim();
        }

        Error(Line(node), "Expected non-empty text. Quote text containing a colon followed by a space.");
        return "";
    }

    private string? Get(BlockMap map, string key) =>
        map.TryGetValue(key, out var node) ? Scalar(node) : null;

    private bool Flag(BlockMap map, string key)
    {
        if (!map.TryGetValue(key, out var node))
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

    private IEnumerable<Entry> Names(YamlNode node)
    {
        if (node is YamlSequenceNode list)
        {
            foreach (var item in list)
            {
                yield return new Entry(Scalar(item), Line(item), item);
            }
        }
        else
        {
            yield return new Entry(Scalar(node), Line(node), node);
        }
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

        foreach (var (key, value) in map.Children)
        {
            yield return new Entry(Scalar(key), Line(key), value);
        }
    }

    private BlockMap Block(YamlNode node, string label, params string[] words)
    {
        var result = new BlockMap();
        foreach (var entry in Pairs(node, label))
        {
            var key = Word(entry.Name);
            var fieldOptions = words.Contains("Options of ") && key.StartsWith("Options of ", StringComparison.Ordinal);
            if (!words.Contains(key) && !fieldOptions)
            {
                var aliases = Aliases.Where(pair => words.Contains(pair.Value)).Select(pair => pair.Key);
                Unknown(entry.Line, $"word in '{label}'", entry.Name, words.Concat(aliases));
                continue;
            }

            if (!result.TryAdd(key, entry.Value))
            {
                Error(entry.Line, $"Repeated '{key}' in '{label}'.");
            }
        }

        return result;
    }

    private sealed class BlockMap
    {
        private readonly Dictionary<string, YamlNode> values = [];

        internal IEnumerable<string> Keys => values.Keys;

        internal YamlNode this[string key] => values[key];

        internal bool ContainsKey(string key) => values.ContainsKey(key);

        internal bool TryAdd(string key, YamlNode value) => values.TryAdd(key, value);

        internal YamlNode? GetValueOrDefault(string key) => values.GetValueOrDefault(key);

        internal bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out YamlNode? value) =>
            values.TryGetValue(key, out value);
    }

    private void Unknown(int line, string kind, string name, IEnumerable<string> known)
    {
        var matches = known.Where(candidate => Close(name, candidate)).Distinct().Take(2).ToArray();
        var hint = matches.Length == 1 ? $" Did you mean '{matches[0]}'?" : "";
        Error(line, $"Unknown {kind} '{name}'.{hint}");
    }

    // Suggest only a single edit or a transposition. Never change a name automatically.
    private static bool Close(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > 1)
        {
            return false;
        }

        if (left.Length > right.Length)
        {
            return Close(right, left);
        }

        var i = 0;
        while (i < left.Length && left[i] == right[i])
        {
            i++;
        }

        if (i == left.Length)
        {
            return true;
        }

        if (left.Length != right.Length)
        {
            return left[i..] == right[(i + 1)..];
        }

        var substitution = left[(i + 1)..] == right[(i + 1)..];
        var swapped = i + 1 < left.Length && left[i] == right[i + 1] && left[i + 1] == right[i];
        return substitution || (swapped && left[(i + 2)..] == right[(i + 2)..]);
    }
}
