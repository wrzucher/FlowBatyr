using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed class DefinitionAnswer(Definition[] outputs) : IAnswer
{
    public ChatResponseFormat Format { get; } = CreateFormat(outputs);

    private static ChatResponseFormat CreateFormat(Definition[] outputs) => ChatResponseFormat.ForJsonSchema(
        JsonSerializer.SerializeToElement(Object(outputs.Select(f => new Property(f.Name, Schema(f))))), "decision");

    internal static string Instruction(string task, Definition[] outputs)
    {
        var text = new StringBuilder(task);
        foreach (var fact in outputs)
        {
            Append(fact.Name, fact.Options, fact.Several);
            foreach (var limit in fact.Limits)
            {
                Append($"{fact.Name}.{limit.Field}", limit.Options, false);
            }
        }

        return text.ToString();

        void Append(string name, IReadOnlyList<Option> options, bool several)
        {
            if (options.Count == 0)
            {
                return;
            }

            text.Append("\n\n").Append(name).Append(several ? " (choose several)" : " (choose one)");
            foreach (var option in options)
            {
                text.Append('\n').Append(option.Code).Append(" — ").Append(option.Hint);
            }
        }
    }

    private static JsonObject Schema(Definition fact)
    {
        var schema = fact.Several
            ? new JsonObject { ["type"] = "array", ["items"] = Text(fact.Options) }
            : fact.Fields.Length == 0 ? Text(fact.Options)
            : Object(fact.Fields.Select(name => new Property(name, Text(fact.Allowed(name)))));
        if (fact.Several && !fact.Optional)
        {
            schema["minItems"] = 1;
        }

        if (fact.Optional && (fact.Several || fact.Fields.Length > 0))
        {
            return new JsonObject { ["anyOf"] = new JsonArray(schema, new JsonObject { ["type"] = "null" }) };
        }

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

    private sealed record Property(string Name, JsonObject Schema);

    private static JsonObject Object(IEnumerable<Property> fields)
    {
        var properties = new JsonObject();
        foreach (var field in fields)
        {
            properties[field.Name] = field.Schema;
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = false,
            ["required"] = JsonSerializer.SerializeToNode(properties.Select(p => p.Key).ToArray())
        };
    }

    private static JsonObject Text(IReadOnlyList<Option>? options)
    {
        var schema = new JsonObject { ["type"] = "string" };
        if (options is { Count: > 0 })
        {
            schema["enum"] = JsonSerializer.SerializeToNode(options.Select(o => o.Code));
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

            decisions.Add(ReadValue(fact, value));
        }

        return decisions;
    }

    private static Decision ReadValue(Definition fact, JsonElement value)
    {
        if (fact.Several)
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                throw new ValidationException($"Expected a list for '{fact.Name}'.");
            }

            if (!fact.Optional && value.GetArrayLength() == 0)
            {
                throw new ValidationException($"Choose at least one option for '{fact.Name}'.");
            }

            var selected = value.EnumerateArray().Select(item => Code(item, fact.Name, fact.Options)).Distinct();
            return new Decision<string[]>(new FactKey<string[]>(fact.Name), selected.ToArray());
        }

        if (fact.Fields.Length == 0)
        {
            return new Decision<string>(fact.CardKey, Code(value, fact.Name, fact.Options));
        }

        if (CheckObject(value, fact.Fields, fact.Name) is { } extra)
        {
            throw new ValidationException($"Unexpected field '{extra}' for '{fact.Name}'.");
        }

        foreach (var field in fact.Fields)
        {
            Code(
                value.TryGetProperty(field, out var item) ? item : default,
                $"{fact.Name}.{field}",
                fact.Allowed(field));
        }

        var reader = typeof(RecordReader<>).MakeGenericType(fact.Binding.Type);
        return ((IRecordReader)Activator.CreateInstance(reader)!).Read(fact.Name, value);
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

    private static string Code(JsonElement value, string label, IReadOnlyList<Option>? options)
    {
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new ValidationException($"Expected text for '{label}'.");
        }

        var code = value.GetString()!;
        if (options is { Count: > 0 } && !options.Any(o => o.Code == code))
        {
            throw new ValidationException($"'{label}' is '{code}'. Choose from {string.Join(", ", options.Select(o => o.Code))}.");
        }

        return code;
    }

    private interface IRecordReader
    {
        Decision Read(string name, JsonElement value);
    }

    private sealed class RecordReader<T> : IRecordReader
    {
        public Decision Read(string name, JsonElement value)
        {
            var record = value.Deserialize<T>() ?? throw new ValidationException($"Missing '{name}'.");
            foreach (var field in value.EnumerateObject())
            {
                var actual = typeof(T).GetProperty(field.Name)?.GetValue(record) as string;
                if (actual != field.Value.GetString())
                {
                    throw new ValidationException($"The binding for '{name}.{field.Name}' did not preserve the supplied value.");
                }
            }

            return new Decision<T>(new FactKey<T>(name), record);
        }
    }
}
