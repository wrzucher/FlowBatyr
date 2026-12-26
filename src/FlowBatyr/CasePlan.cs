using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>An ordered list of specialist groups with an optional final lead.</summary>
public sealed class CasePlan
{
    private readonly List<IReadOnlyList<string>> groups = [];
    private readonly Dictionary<string, IRoleBinding> bindings = [];
    private readonly Dictionary<string, ChildFlow> flows = [];

    internal IReadOnlyList<IReadOnlyList<string>> Groups => groups;

    internal LeadCall? Final
    {
        get; private set;
    }

    /// <summary>Calls a single specialist after all previous groups have finished.</summary>
    public CasePlan Call(string who) => Together(who);

    /// <summary>Runs specialists at separate desks on the same live turn.</summary>
    public CasePlan Together(params string[] specialists)
    {
        CheckOpen();
        ArgumentNullException.ThrowIfNull(specialists);
        ArgumentOutOfRangeException.ThrowIfZero(specialists.Length);
        var members = new HashSet<string>(StringComparer.Ordinal);
        foreach (var who in specialists)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(who);
            if (!members.Add(who))
            {
                throw new ArgumentException($"Role '{who}' occurs twice in one group.", nameof(specialists));
            }
        }

        groups.Add([.. specialists]);
        return this;
    }

    /// <summary>Ends the plan with a single author who must supply an answer.</summary>
    public CasePlan Lead<T>(string who, FactKey<T> answer) => Finish(who, answer, null, 1);

    /// <summary>Ends the plan with a reviewed answer. Attempts include the first draft.</summary>
    public CasePlan Lead<T>(string who, FactKey<T> answer, string reviewer, int attempts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attempts);
        if (who == reviewer)
        {
            throw new ArgumentException("A lead cannot review its own draft.", nameof(reviewer));
        }

        return Finish(who, answer, reviewer, attempts);
    }

    /// <summary>Returns a copy of this plan for one turn. The named role runs the child plan at the child scope.</summary>
    /// <remarks>Open and prepare the child scope below the turn before its first desk.</remarks>
    public CasePlan WithFlow(string who, Scope childScope, CasePlan childPlan)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(who);
        ArgumentNullException.ThrowIfNull(childScope);
        ArgumentNullException.ThrowIfNull(childPlan);
        if (bindings.ContainsKey(who) || flows.ContainsKey(who))
        {
            throw new InvalidOperationException($"Role '{who}' is already bound to a model or a flow.");
        }

        var copy = Copy();
        copy.flows.Add(who, new ChildFlow(childScope, childPlan.Copy()));
        return copy;
    }

    internal ChildFlow? FlowOf(string who) => flows.GetValueOrDefault(who);

    internal void RequireSpecialist(string who)
    {
        if (flows.ContainsKey(who))
        {
            throw new InvalidOperationException($"Role '{who}' is a flow. Run its plan with RunAsync.");
        }
    }

    internal CasePlan Bind(string who, IRoleBinding binding)
    {
        bindings.Add(who, binding);
        return this;
    }

    internal ISpecialist Resolve(IServiceProvider services, string who) =>
        bindings.TryGetValue(who, out var binding)
            ? binding.Create(services)
            : services.GetRequiredKeyedService<ISpecialist>(who);

    internal CasePlan Prepare(Scope turn, IServiceProvider services)
    {
        var copy = Copy();
        var registry = services.GetRequiredService<IServiceProviderIsKeyedService>();
        var scopes = new HashSet<Scope> { turn };
        var pending = new Stack<ChildFlow>();
        pending.Push(new ChildFlow(turn, copy));
        while (pending.TryPop(out var current))
        {
            current.Plan.Validate(current.Scope, registry);
            foreach (var binding in current.Plan.flows)
            {
                if (!scopes.Add(binding.Value.Scope))
                {
                    throw new InvalidOperationException($"Flow '{binding.Key}' needs its own scope.");
                }

                pending.Push(binding.Value);
            }
        }

        return copy;
    }

    private CasePlan Copy()
    {
        var copy = new CasePlan { Final = Final };
        copy.groups.AddRange(groups);
        foreach (var binding in bindings)
        {
            copy.Bind(binding.Key, binding.Value);
        }

        foreach (var flow in flows)
        {
            copy.flows.Add(flow.Key, flow.Value);
        }

        return copy;
    }

    private void Validate(Scope turn, IServiceProviderIsKeyedService registry)
    {
        CheckFlows();
        foreach (var who in groups.SelectMany(group => group))
        {
            CheckRole(who, registry);
        }

        if (Final is { } lead)
        {
            CheckLead(lead, turn, registry);
        }
    }

    private void CheckFlows()
    {
        foreach (var who in flows.Keys)
        {
            if (who == Final?.Reviewer)
            {
                throw new InvalidOperationException($"Reviewer '{who}' must be a specialist, not a flow.");
            }

            if (who != Final?.Who && !groups.Any(group => group.Contains(who)))
            {
                throw new InvalidOperationException($"Flow '{who}' is not called by its plan.");
            }
        }
    }

    private void CheckLead(LeadCall lead, Scope turn, IServiceProviderIsKeyedService registry)
    {
        CheckRole(lead.Who, registry);
        if (FlowOf(lead.Who) is { } child && !lead.Accepts(child.Plan.Final))
        {
            var type = lead.AnswerKey.Type.Name;
            throw new InvalidOperationException(
                $"Flow '{lead.Who}' must end with a lead that answers '{lead.AnswerKey.Name}' as {type}.");
        }

        if (lead.Reviewer is { } reviewer)
        {
            CheckRole(reviewer, registry);
            if (turn.Accumulates(lead.AnswerKey))
            {
                throw new InvalidOperationException($"Reviewed answer '{lead.AnswerKey.Name}' cannot accumulate.");
            }
        }
    }

    private void CheckRole(string who, IServiceProviderIsKeyedService registry)
    {
        if (flows.ContainsKey(who))
        {
            return;
        }

        if (bindings.TryGetValue(who, out var binding))
        {
            binding.Validate(registry);
        }
        else if (!registry.IsKeyedService(typeof(ISpecialist), who))
        {
            throw new InvalidOperationException($"Specialist '{who}' is not registered.");
        }
    }

    private CasePlan Finish<T>(string who, FactKey<T> answer, string? reviewer, int attempts)
    {
        CheckOpen();
        ArgumentException.ThrowIfNullOrWhiteSpace(who);
        ArgumentNullException.ThrowIfNull(answer);
        Final = new LeadCall<T>(who, answer, reviewer, attempts);
        return this;
    }

    private void CheckOpen()
    {
        if (Final is not null)
        {
            throw new InvalidOperationException("The lead must be the final instruction.");
        }
    }

    internal abstract record LeadCall(string Who, FactKey AnswerKey, string? Reviewer, int Attempts)
    {
        internal abstract Fact? Answer(Call call);

        internal bool Accepts(LeadCall? child) =>
            child is { AnswerKey: var key } && key.Name == AnswerKey.Name && key.Type == AnswerKey.Type;
    }

    private sealed record LeadCall<T>(string Author, FactKey<T> Key, string? CheckBy, int Limit)
        : LeadCall(Author, Key, CheckBy, Limit)
    {
        internal override Fact? Answer(Call call) =>
            call.Written.Where(fact => fact.Name == Key.Name).ToArray() is [Fact<T> { Value: not null } answer]
                ? answer
                : null;
    }
}

internal sealed record ChildFlow(Scope Scope, CasePlan Plan);

internal interface IRoleBinding
{
    void Validate(IServiceProviderIsService registry);

    ISpecialist Create(IServiceProvider services);
}
