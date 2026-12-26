using System.Reflection;
using FocusBatyr;

namespace FlowBatyr.Ai;

/// <summary>Records this property as a fact. A null value is skipped.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PutAttribute : Attribute
{
    private readonly FieldInfo? field;

    /// <summary>Uses the name of the property type.</summary>
    public PutAttribute()
    {
    }

    /// <summary>Uses a static FactKey field. Pass the declaring type and nameof the field.</summary>
    public PutAttribute(Type owner, string field)
    {
        this.field = owner.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new ArgumentException($"No static field '{owner.Name}.{field}'.");
    }

    internal FactKey Target(PropertyInfo property)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (field is null)
        {
            return type;
        }

        if (field.GetValue(null) is FactKey key && (key.Type == type || key.Type == property.PropertyType))
        {
            return key;
        }

        throw new InvalidOperationException($"{field.Name} must be a FactKey for {type.Name}.");
    }
}
