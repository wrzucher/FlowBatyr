using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FocusBatyr;

namespace FlowBatyr.Ai;

// Focus validates each write. A split answer needs the same checks before its first write.
internal sealed class Choices(IReadOnlyList<Fact> facts)
{
    private readonly Dictionary<Limit, string[]> lists = [];

    internal string[]? For(PropertyInfo property)
    {
        var limit = property.CustomAttributes.FirstOrDefault(a => a.AttributeType.IsGenericType &&
            a.AttributeType.GetGenericTypeDefinition() == typeof(OneOfAttribute<>));
        if (limit is null)
        {
            return null;
        }

        if (property.PropertyType != typeof(string) || !Readable(property))
        {
            throw new InvalidOperationException($"{property.Name} must be a readable string.");
        }

        var source = limit.AttributeType.GetGenericArguments()[0];
        var collection = (string?)limit.ConstructorArguments[0].Value;
        var key = new Limit(source, collection);
        if (lists.TryGetValue(key, out var known))
        {
            return known;
        }

        return lists[key] = ReadChoices(property, source, collection);
    }

    private string[] ReadChoices(PropertyInfo property, Type source, string? collection)
    {
        var version = facts.LastOrDefault(f => f.Name == source.Name);
        var reader = (IListReader)Activator.CreateInstance(typeof(ListReader<>).MakeGenericType(source))!;
        var fields = source.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => Readable(p) && p.PropertyType != typeof(string) &&
                typeof(IEnumerable).IsAssignableFrom(p.PropertyType) && (collection is null || p.Name == collection))
            .ToArray();
        if (fields is not [var field] || reader.Items(version, field) is not { } items)
        {
            throw new InvalidOperationException($"{source.Name} must supply one collection for {property.Name}.");
        }

        var allowed = items.Cast<object?>().Select(Key).ToArray();
        if (allowed.Length == 0)
        {
            throw new InvalidOperationException($"{source.Name}.{field.Name} is empty.");
        }

        return allowed;
    }

    private sealed record Limit(Type Source, string? Collection);

    private interface IListReader
    {
        IEnumerable? Items(Fact? fact, PropertyInfo field);
    }

    private sealed class ListReader<T> : IListReader
    {
        public IEnumerable? Items(Fact? fact, PropertyInfo field) =>
            fact is Fact<T> { Value: { } value } ? field.GetValue(value) as IEnumerable : null;
    }

    private static string JsonName(PropertyInfo property) =>
        property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);

    private static bool Readable(PropertyInfo property) => property.CanRead && property.GetIndexParameters().Length == 0;

    private static string Key(object? item)
    {
        if (item is string text)
        {
            return text;
        }

        var keys = item?.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.IsDefined(typeof(KeyAttribute), false)).ToArray();
        if (keys is [var key] && key.PropertyType == typeof(string) && Readable(key) && key.GetValue(item) is string id)
        {
            return id;
        }

        throw new InvalidOperationException("Each option must be a string or have one string [Key].");
    }

    internal void Check(object value) => Visit(value, new HashSet<object>(ReferenceEqualityComparer.Instance));

    private void Visit(object value, HashSet<object> seen)
    {
        if (value is string || !seen.Add(value))
        {
            return;
        }

        if (value is IEnumerable items)
        {
            foreach (var item in items)
            {
                if (item is not null)
                {
                    Visit(item, seen);
                }
            }
        }

        var type = value.GetType();
        var assembly = type.Assembly.GetName().Name!;
        if (type.Assembly == typeof(object).Assembly || assembly.StartsWith("System.", StringComparison.Ordinal)
            || assembly.StartsWith("Microsoft.", StringComparison.Ordinal))
        {
            return;
        }

        Validator.ValidateObject(value, new ValidationContext(value), validateAllProperties: true);
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (For(property) is { } allowed)
            {
                if (property.GetValue(value) is string selected && !allowed.Contains(selected, StringComparer.Ordinal))
                {
                    throw new ValidationException($"{JsonName(property)} is '{selected}'. Allowed values: {string.Join(", ", allowed)}.");
                }
            }
            else if (property.GetMethod?.IsPublic == true && Readable(property) && property.GetValue(value) is { } child)
            {
                Visit(child, seen);
            }
        }
    }
}
