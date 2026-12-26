using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal abstract class Decision
{
    internal abstract Task<Fact> SaveAsync(Desk desk);
}

internal sealed class Decision<T>(FactKey<T> key, T value) : Decision
{
    internal override async Task<Fact> SaveAsync(Desk desk) => await desk.PutAsync(key, value);
}

internal interface IReply<T>
{
    ChatResponseFormat? Format
    {
        get;
    }

    T Read(string text);

    Task SaveAsync(Desk desk, T value, List<Fact> written) => Task.CompletedTask;
}

internal interface IAnswerSource
{
    IAnswer Prepare(IReadOnlyList<Fact> facts);
}

internal sealed class StructuredOutput<T>(FactKey<T>? key = null) : IAnswerSource
{
    public IAnswer Prepare(IReadOnlyList<Fact> facts) => new StructuredAnswer<T>(facts, key);
}

internal interface IAnswer : IReply<IReadOnlyList<Decision>>, IAnswerSource
{
    IAnswer IAnswerSource.Prepare(IReadOnlyList<Fact> facts) => this;

    async Task IReply<IReadOnlyList<Decision>>.SaveAsync(Desk desk, IReadOnlyList<Decision> value, List<Fact> written)
    {
        foreach (var decision in value)
        {
            written.Add(await decision.SaveAsync(desk));
        }
    }
}

internal sealed class PlainTextReply : IReply<string>
{
    public ChatResponseFormat? Format => null;

    public string Read(string text) => string.IsNullOrWhiteSpace(text)
        ? throw new ValidationException("The reply cannot be empty.")
        : text;
}

internal sealed class TextAnswer(FactKey<string> fact) : IAnswer
{
    public ChatResponseFormat Format { get; } = new StructuredReply<Reply>([]).Format;

    public IReadOnlyList<Decision> Read(string text)
    {
        var reply = JsonSerializer.Deserialize<Reply>(text, JsonSerializerOptions.Web);
        if (string.IsNullOrWhiteSpace(reply?.Text))
        {
            throw new ValidationException($"The reply for {fact.Name} cannot be empty.");
        }

        return [new Decision<string>(fact, reply.Text)];
    }

    private sealed record Reply(string Text);
}

internal sealed class StructuredReply<T> : IReply<T>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        NumberHandling = JsonNumberHandling.Strict,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private readonly Choices choices;

    internal StructuredReply(IReadOnlyList<Fact> facts)
    {
        choices = new Choices(facts);
        var schema = Json.GetJsonSchemaAsNode(typeof(T), new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Describe
        });
        Format = ChatResponseFormat.ForJsonSchema(JsonSerializer.SerializeToElement(schema), "decision");
    }

    private static void ApplyObjectSchema(JsonNode node)
    {
        if (node is not JsonObject schema || schema["properties"] is not JsonObject fields)
        {
            return;
        }

        // Strict providers require all fields, including nullable ones.
        schema["additionalProperties"] = false;
        var required = new JsonArray();
        foreach (var field in fields)
        {
            required.Add(field.Key);
        }

        schema["required"] = required;
    }

    private JsonNode Describe(JsonSchemaExporterContext context, JsonNode node)
    {
        ApplyObjectSchema(node);
        if (context.PropertyInfo?.AttributeProvider is not PropertyInfo property)
        {
            return node;
        }

        var words = property.GetCustomAttribute<DescriptionAttribute>()
            ?? (context.PropertyInfo.AssociatedParameter?.AttributeProvider as ParameterInfo)
                ?.GetCustomAttribute<DescriptionAttribute>();
        if (words is not null)
        {
            node["description"] = words.Description;
        }

        if (choices.For(property) is { } allowed)
        {
            var values = new JsonArray();
            foreach (var value in allowed.Distinct())
            {
                values.Add(value);
            }

            if (node["type"] is JsonArray types && types.Any(t => t?.ToString() == "null"))
            {
                values.Add(null);
            }

            node["enum"] = values;
        }

        return node;
    }

    public ChatResponseFormat Format
    {
        get;
    }

    public T Read(string text)
    {
        var value = JsonSerializer.Deserialize<T>(text, Json) ?? throw new ValidationException("The answer is null.");
        choices.Check(value);
        return value;
    }
}

internal sealed class StructuredAnswer<T> : IAnswer
{
    private readonly StructuredReply<T> reply;
    private readonly FactKey<T> output;
    private readonly List<IPart> parts = [];

    internal StructuredAnswer(IReadOnlyList<Fact> facts, FactKey<T>? key = null)
    {
        output = key ?? new FactKey<T>(typeof(T).Name);
        reply = new StructuredReply<T>(facts);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetCustomAttribute<PutAttribute>() is { } put)
            {
                var target = put.Target(property);
                var part = typeof(Part<>).MakeGenericType(typeof(T), target.Type);
                parts.Add((IPart)Activator.CreateInstance(part, property, target.Name)!);
            }
        }
    }

    public ChatResponseFormat Format => reply.Format;

    public IReadOnlyList<Decision> Read(string text)
    {
        var value = reply.Read(text);
        if (parts.Count == 0)
        {
            return [new Decision<T>(output, value)];
        }

        return parts.Select(part => part.Read(value)).OfType<Decision>().ToArray();
    }

    private interface IPart
    {
        Decision? Read(T answer);
    }

    private sealed class Part<TPart>(PropertyInfo property, string name) : IPart
    {
        private readonly FactKey<TPart> key = new(name);

        public Decision? Read(T answer) =>
            property.GetValue(answer) is TPart value ? new Decision<TPart>(key, value) : null;
    }
}
