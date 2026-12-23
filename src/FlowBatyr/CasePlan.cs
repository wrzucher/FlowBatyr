using FocusBatyr;

namespace FlowBatyr;

/// <summary>An ordered set of decisions to make on a scope.</summary>
public sealed class CasePlan
{
    internal List<Step> Steps { get; } = [];

    internal List<FactKey> ConditionKeys { get; } = [];

    private IEnumerable<Step> LastRow => Steps.Skip(Steps[^1].Row);

    /// <summary>Groups independent decisions. Each specialist writes at their own desk.</summary>
    public CasePlan AtOnce(Action<CasePlan> steps)
    {
        var first = Steps.Count;
        steps(this);
        foreach (var step in Steps.Skip(first))
        {
            step.Row = first;
        }

        return this;
    }

    /// <summary>Assigns the fact named after T to a registered specialist.</summary>
    public CasePlan Decide<T>(string who) => Decide(typeof(T), who);

    /// <summary>Assigns a named fact, optionally supplying its specialist with the plan.</summary>
    public CasePlan Decide(FactKey fact, string who, Func<IServiceProvider, ISpecialist>? specialist = null)
    {
        CheckBusinessFact(fact);
        if (Steps.Any(step => step.Key.Name == fact.Name))
        {
            throw new InvalidOperationException($"The plan already decides '{fact.Name}'.");
        }

        Steps.Add(new Step(fact, who, specialist) { Row = Steps.Count });
        return this;
    }

    /// <summary>Requires a matching value of the fact named after T.</summary>
    public CasePlan When<T>(Func<T, bool> condition) => When(new FactKey<T>(typeof(T).Name), condition);

    /// <summary>Requires a matching non-null value of the named fact.</summary>
    public CasePlan When<T>(FactKey<T> fact, Func<T, bool> condition)
    {
        CheckBusinessFact(fact);
        ConditionKeys.Add(fact);
        foreach (var step in LastRow)
        {
            step.Conditions.Add(new Condition<T>(fact, condition));
        }

        return this;
    }

    /// <summary>Checks the decision named after T when all work is done.</summary>
    public CasePlan Require<T>(Func<T, bool> condition) => Require(new FactKey<T>(typeof(T).Name), condition);

    /// <summary>Checks a decision in the last row. A null value fails the check.</summary>
    public CasePlan Require<T>(FactKey<T> fact, Func<T, bool> condition)
    {
        var step = LastRow.FirstOrDefault(s => s.Key.Name == fact.Name)
            ?? throw new InvalidOperationException($"The last row does not decide '{fact.Name}'.");
        step.Require(condition);
        return this;
    }

    /// <summary>Gives each step in the last row its own revision limit.</summary>
    public CasePlan Returns(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        foreach (var step in LastRow)
        {
            step.Limit = count;
        }

        return this;
    }

    private static void CheckBusinessFact(FactKey fact)
    {
        if (fact.Name == nameof(FlowRun))
        {
            throw new InvalidOperationException("FlowRun is reserved for the current run.");
        }
    }

    internal sealed class Step(FactKey fact, string who, Func<IServiceProvider, ISpecialist>? specialist)
    {
        internal FactKey<object> Key { get; } = new(fact.Name);

        internal string Who => who;

        internal ISpecialist? CreateSpecialist(IServiceProvider services) => specialist?.Invoke(services);

        internal int Row
        {
            get; set;
        }

        private readonly List<Predicate<object?>> requirements = [];

        internal void Require<T>(Func<T, bool> condition) =>
            requirements.Add(value => value is T typed && condition(typed));

        internal bool HasRequirements => requirements.Count > 0;

        internal bool Accepts(object? value) => requirements.All(accept => accept(value));

        internal int Limit
        {
            get; set;
        }

        internal List<Condition> Conditions { get; } = [];

        internal async Task<bool> AppliesAsync(Scope scope)
        {
            foreach (var condition in Conditions)
            {
                if (!await condition.HoldsAsync(scope))
                {
                    return false;
                }
            }

            return true;
        }
    }

    internal abstract class Condition
    {
        internal abstract Task<bool> HoldsAsync(Scope scope);
    }

    private sealed class Condition<T>(FactKey<T> fact, Func<T, bool> matches) : Condition
    {
        internal override async Task<bool> HoldsAsync(Scope scope)
        {
            var decision = await scope.GetAsync(fact);
            return decision is { Value: { } value } && matches(value);
        }
    }
}
