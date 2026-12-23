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

internal sealed record Decision(string Name, object Value);

internal interface IAnswer
{
    ChatResponseFormat Format
    {
        get;
    }

    IReadOnlyList<Decision> Read(string text);
}

internal sealed class TextAnswer(FactKey<string> fact) : IAnswer
{
    public ChatResponseFormat Format => ChatResponseFormat.Text;

    public IReadOnlyList<Decision> Read(string text) => string.IsNullOrWhiteSpace(text)
        ? throw new ValidationException($"The reply for {fact.Name} cannot be empty.")
        : [new(fact.Name, text)];
}

internal sealed class StructuredAnswer<T> : IAnswer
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
    private readonly List<(PropertyInfo Property, string Name)> parts = [];

    internal StructuredAnswer(IReadOnlyList<Fact> facts)
    {
        choices = new Choices(facts);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetCustomAttribute<PutAttribute>() is { } put)
            {
                parts.Add((property, put.Name(property)));
            }
        }

        var schema = Json.GetJsonSchemaAsNode(typeof(T), new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Describe
        });
        Format = ChatResponseFormat.ForJsonSchema(JsonSerializer.SerializeToElement(schema), "decision");
    }

    private JsonNode Describe(JsonSchemaExporterContext context, JsonNode node)
    {
        // Ask for the exact shape but tolerate extra fields in a provider's reply.
        if (node is JsonObject schema && schema.ContainsKey("properties"))
        {
            schema["additionalProperties"] = false;
        }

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

    public IReadOnlyList<Decision> Read(string text)
    {
        var value = JsonSerializer.Deserialize<T>(text, Json) ?? throw new ValidationException("The answer is null.");
        choices.Check(value);
        Validator.ValidateObject(value, new ValidationContext(value), validateAllProperties: true);
        if (parts.Count == 0)
        {
            return [new(typeof(T).Name, value)];
        }

        var decisions = new List<Decision>();
        foreach (var (property, name) in parts)
        {
            if (property.GetValue(value) is { } part)
            {
                decisions.Add(new(name, part));
            }
        }

        return decisions;
    }
}
