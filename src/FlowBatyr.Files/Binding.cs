using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using FlowBatyr.Ai;
using FocusBatyr;

namespace FlowBatyr.Files;

internal abstract class Binding
{
    internal static Binding Create(Type type, string name)
    {
        if (type == typeof(string))
        {
            return new Binding<string>(name);
        }

        if (type == typeof(string[]))
        {
            return new Binding<string[]>(name);
        }

        return (Binding)Activator.CreateInstance(typeof(Binding<>).MakeGenericType(type), name)!;
    }

    internal abstract void Lead(CasePlan plan, Command command);

    internal abstract Decision Read(JsonElement value);

    internal abstract void Project(Scope scope, string who, Definition fact, string text);
}

internal sealed class Binding<T>(string name) : Binding
{
    private readonly FactKey<T> key = new(name);

    internal override void Lead(CasePlan plan, Command command)
    {
        if (command.Reviewer is { } reviewer)
        {
            plan.Lead(command.Roles[0], key, reviewer, command.Attempts);
        }
        else
        {
            plan.Lead(command.Roles[0], key);
        }
    }

    internal override Decision Read(JsonElement value)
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

        return new Decision<T>(key, record);
    }

    internal override void Project(Scope scope, string who, Definition fact, string text) =>
        scope.Project(who, fact.CardKey, FlowFile.TextFact, async (source, view) =>
        {
            if (source != text)
            {
                throw new FocusException("The active file has changed. Open it in a fresh turn.");
            }

            if (fact.Accumulates)
            {
                foreach (var item in await view.ReadAllAsync(key))
                {
                    if (item.Value is { } value && fact.Render(who, value) is { } words)
                    {
                        view.Show(words, item.Ref);
                    }
                }
            }
            else if (await view.ReadAsync(key) is { Value: { } single } && fact.Render(who, single) is { } words)
            {
                view.Show(words);
            }
        });
}
