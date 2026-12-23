using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlowBatyr.Ai;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Files;

internal sealed class FileAnswer(Definition[] outputs) : IAnswer
{
    public ChatResponseFormat Format { get; } = CreateFormat(outputs);

    private static ChatResponseFormat CreateFormat(Definition[] outputs) => ChatResponseFormat.ForJsonSchema(
        JsonSerializer.SerializeToElement(Object(outputs.Select(f => (f.Name, Schema(f))))), "decision");

    internal static string Instruction(string task, Definition[] outputs)
    {
        var text = new StringBuilder(task);
        foreach (var fact in outputs)
        {
            Append(fact.Name, fact.Options, fact.Several);
            foreach (var (field, options) in fact.Limits)
            {
                Append($"{fact.Name}.{field}", options, false);
            }
        }

        return text.ToString();

        void Append(string name, Dictionary<string, Option> options, bool several)
        {
            if (options.Count == 0)
            {
                return;
            }

            text.Append("\n\n").Append(name).Append(several ? " (choose several)" : " (choose one)");
            foreach (var (code, option) in options)
            {
                text.Append('\n').Append(code).Append(" — ").Append(option.Hint);
            }
        }
    }

    private static JsonObject Schema(Definition fact)
    {
        var schema = fact.Several
            ? new JsonObject { ["type"] = "array", ["items"] = Text(fact.Options) }
            : fact.Fields.Length == 0 ? Text(fact.Options)
            : Object(fact.Fields.Select(name => (name, Text(fact.Limits.GetValueOrDefault(name)))));
        if (fact.Optional)
        {
            schema["type"] = new JsonArray(schema["type"]!.GetValue<string>(), "null");
            if (schema["enum"] is JsonArray codes)
            {
                codes.Add(null);
            }
        }

        return schema;
    }

    private static JsonObject Object(IEnumerable<(string Name, JsonObject Schema)> fields)
    {
        var properties = new JsonObject();
        foreach (var (name, schema) in fields)
        {
            properties[name] = schema;
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = false,
            ["required"] = JsonSerializer.SerializeToNode(properties.Select(p => p.Key).ToArray())
        };
    }

    private static JsonObject Text(Dictionary<string, Option>? options)
    {
        var schema = new JsonObject { ["type"] = "string" };
        if (options is { Count: > 0 })
        {
            schema["enum"] = JsonSerializer.SerializeToNode(options.Keys);
        }

        return schema;
    }

    public IReadOnlyList<Decision> Read(string text)
    {
        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;
        var extra = CheckObject(root, outputs.Select(f => f.Name), "answer");
        var decisions = new List<Decision>();
        foreach (var fact in outputs)
        {
            if (!root.TryGetProperty(fact.Name, out var value) || value.ValueKind == JsonValueKind.Null)
            {
                if (fact.Optional)
                {
                    if (value.ValueKind == JsonValueKind.Undefined && extra is not null)
                    {
                        throw new ValidationException($"Missing '{fact.Name}' and found '{extra}'. Use '{fact.Name}' or set it to null.");
                    }

                    continue;
                }

                throw new ValidationException($"Missing '{fact.Name}'.");
            }

            decisions.Add(new Decision(fact.Name, ReadValue(fact, value)));
        }

        return decisions;
    }

    private static object ReadValue(Definition fact, JsonElement value)
    {
        if (fact.Several)
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                throw new ValidationException($"Expected a list for '{fact.Name}'.");
            }

            return value.EnumerateArray().Select(item => Code(item, fact.Name, fact.Options)).Distinct().ToArray();
        }

        if (fact.Fields.Length == 0)
        {
            return Code(value, fact.Name, fact.Options);
        }

        CheckObject(value, fact.Fields, fact.Name);
        return fact.Fields.ToDictionary(field => field, field =>
            Code(
                value.TryGetProperty(field, out var item) ? item : default,
                $"{fact.Name}.{field}",
                fact.Limits.GetValueOrDefault(field)));
    }

    private static string? CheckObject(JsonElement value, IEnumerable<string> names, string label)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException($"Expected an object for '{label}'.");
        }

        var known = names.ToHashSet();
        var seen = new HashSet<string>();
        string? extra = null;
        foreach (var property in value.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                throw new ValidationException($"Repeated field '{property.Name}' in '{label}'.");
            }

            if (!known.Contains(property.Name))
            {
                extra ??= property.Name;
            }
        }

        return extra;
    }

    private static string Code(JsonElement value, string label, Dictionary<string, Option>? options)
    {
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new ValidationException($"Expected text for '{label}'.");
        }

        var code = value.GetString()!;
        if (options is { Count: > 0 } && !options.ContainsKey(code))
        {
            throw new ValidationException($"'{label}' is '{code}'. Choose from {string.Join(", ", options.Keys)}.");
        }

        return code;
    }
}
