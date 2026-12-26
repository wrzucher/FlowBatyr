using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace FlowBatyr.Files;

internal abstract class YamlInput : IYamlConvertible
{
    public abstract void Read(IParser parser, Type expectedType, ObjectDeserializer read);

    public void Write(IEmitter emitter, ObjectSerializer nestedObjectSerializer) => throw new NotSupportedException();
}

internal sealed record Entry<T>(string Name, T Value, int Line);

// Names and their positions belong to the keys. Keep declaration order for desk cards.
internal sealed class Entries<T> : YamlInput
{
    internal List<Entry<T>> Items { get; } = [];

    public override void Read(IParser parser, Type expectedType, ObjectDeserializer read)
    {
        parser.Consume<MappingStart>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (!parser.TryConsume<MappingEnd>(out _))
        {
            var key = parser.Consume<Scalar>();
            if (!names.Add(key.Value))
            {
                throw new YamlException(key.Start, key.End, $"Duplicate name '{key.Value}'.");
            }

            var value = read(typeof(T)) ?? throw new YamlException(key.Start, key.End, $"Missing value for '{key.Value}'.");
            Items.Add(new Entry<T>(key.Value, (T)value, (int)key.Start.Line));
        }
    }
}

internal sealed class Command : YamlInput
{
    internal PlanCommand Value { get; private set; } = new();

    public override void Read(IParser parser, Type expectedType, ObjectDeserializer read)
    {
        var start = parser.Current!.Start;
        var command = read(typeof(PlanCommand)) as PlanCommand
            ?? throw new YamlException(start, start, "Expected a plan command.");
        Value = command with
        {
            Line = (int)start.Line
        };
    }
}

internal sealed class InitialValue : YamlInput
{
    internal string[] Items { get; private set; } = [];

    public override void Read(IParser parser, Type expectedType, ObjectDeserializer read)
    {
        var start = parser.Current!.Start;
        Items = parser.Accept<SequenceStart>(out _)
            ? (string[])read(typeof(string[]))!
            : [(string)read(typeof(string))!];
        if (Items.Any(item => item is null))
        {
            throw new YamlException(start, start, "Expected a value or a list of values.");
        }
    }
}
