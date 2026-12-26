using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>An ordered list of specialist groups with an optional final lead.</summary>
public sealed class CasePlan
{
    private readonly List<IReadOnlyList<string>> groups = [];
    private readonly Dictionary<string, IRoleBinding> bindings = [];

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
        var copy = new CasePlan { Final = Final };
        copy.groups.AddRange(groups);
        foreach (var binding in bindings)
        {
            copy.Bind(binding.Key, binding.Value);
        }

        copy.Validate(turn, services.GetRequiredService<IServiceProviderIsKeyedService>());
        return copy;
    }

    private void Validate(Scope turn, IServiceProviderIsKeyedService registry)
    {
        foreach (var who in groups.SelectMany(group => group))
        {
            CheckRegistration(who, registry);
        }

        if (Final is { } lead)
        {
            CheckRegistration(lead.Who, registry);
            if (lead.Reviewer is { } reviewer)
            {
                CheckRegistration(reviewer, registry);
                if (turn.Accumulates(lead.AnswerKey))
                {
                    throw new InvalidOperationException($"Reviewed answer '{lead.AnswerKey.Name}' cannot accumulate.");
                }
            }
        }
    }

    private void CheckRegistration(string who, IServiceProviderIsKeyedService registry)
    {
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

internal interface IRoleBinding
{
    void Validate(IServiceProviderIsService registry);

    ISpecialist Create(IServiceProvider services);
}
