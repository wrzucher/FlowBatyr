using FocusBatyr;

namespace FlowBatyr;

/// <summary>An ordered set of decisions to make on a scope.</summary>
public sealed class CasePlan
{
    internal sealed class Step(FactKey fact, string who, Func<IServiceProvider, ISpecialist>? specialist)
    {
        internal FactKey<object> Key { get; } = new(fact.Name);
        internal string Who => who;
        internal Func<IServiceProvider, ISpecialist>? Specialist => specialist;
        internal int Limit { get; set; }
        internal List<Func<Scope, Task<bool>>> Conditions { get; } = [];

        internal async Task<bool> AppliesAsync(Scope scope)
        {
            foreach (var condition in Conditions)
            {
                if (!await condition(scope)) return false;
            }

            return true;
        }
    }

    internal List<Step> Steps { get; } = [];

    /// <summary>Assigns the fact named after T to a registered specialist.</summary>
    public CasePlan Decide<T>(string who) => Decide(typeof(T), who);

    /// <summary>Assigns a named fact, optionally supplying its specialist with the plan.</summary>
    public CasePlan Decide(FactKey fact, string who, Func<IServiceProvider, ISpecialist>? specialist = null)
    {
        if (Steps.Any(step => step.Key.Name == fact.Name))
            throw new InvalidOperationException($"The plan already decides '{fact.Name}'.");

        Steps.Add(new Step(fact, who, specialist));
        return this;
    }

    /// <summary>Requires a matching value of the fact named after T.</summary>
    public CasePlan When<T>(Func<T, bool> condition) => When(new FactKey<T>(typeof(T).Name), condition);

    /// <summary>Requires a matching non-null value of the named fact.</summary>
    public CasePlan When<T>(FactKey<T> fact, Func<T, bool> condition)
    {
        Steps[^1].Conditions.Add(async scope =>
            await scope.GetAsync(fact) is { Value: { } value } && condition(value));
        return this;
    }

    /// <summary>Allows this many revisions before the next refresh.</summary>
    public CasePlan Returns(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Steps[^1].Limit = count;
        return this;
    }
}
