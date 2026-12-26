using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>A validated plan with the imports and projections needed to open a turn.</summary>
public sealed class PreparedFlow
{
    private static readonly FactKey<string> Feedback = new(nameof(Review));
    internal static readonly FactKey<Review> ReviewKey = new(nameof(Review));
    private readonly Definition[] facts;
    private readonly Role[] roles;
    private readonly Command? lead;

    /// <summary>The plan can run on any turn prepared for this definition.</summary>
    public CasePlan Plan { get; } = new();

    /// <summary>The original source or the serialized definition when created or changed in code.</summary>
    public string Text
    {
        get;
    }

    /// <summary>The version of the definition used by a model decision.</summary>
    public static FactKey<string> TextFact { get; } = new("Flow.Definition");

    internal PreparedFlow(FlowDefinition definition, Role[] roles, Definition[] facts, IReadOnlyList<Command> commands)
    {
        Text = definition.SourceText();
        this.roles = roles;
        this.facts = facts;
        lead = commands.SingleOrDefault(c => c.Answer is not null);
        foreach (var role in roles.Where(r => r.How is not null))
        {
            Plan.Bind(role.Name, new ModelRole(this, role));
        }

        foreach (var command in commands)
        {
            if (command.Answer is { } answer)
            {
                answer.Binding.Lead(Plan, command);
            }
            else if (command.Roles.Length == 1)
            {
                Plan.Call(command.Roles[0]);
            }
            else
            {
                Plan.Together(command.Roles);
            }
        }
    }

    /// <summary>Prepares imports and projections on an opened turn before its first desk.</summary>
    public Task OpenAsync(Scope scope) => OpenAsync(scope, []);

    /// <summary>Opens a path in one run and imports initial values on the corresponding floors.</summary>
    public Task<Scope> OpenAsync(Scope root, params IFloor[] path)
    {
        var homes = new List<Home>();
        var scope = root;
        foreach (var floor in path)
        {
            scope = scope.Open(floor);
            homes.Add(new Home(floor.GetType(), scope));
        }

        Prepare(scope, homes);
        return Task.FromResult(scope);
    }

    private sealed record Home(Type Floor, Scope Scope);

    private void Prepare(Scope scope, List<Home> homes)
    {
        scope.Declare(TextFact.Name, seenBy: roles.Select(r => r.Name).ToArray());
        var file = Version(TextFact.Name, Text, []);
        scope.Import(file);
        foreach (var role in roles)
        {
            scope.Project(role.Name, TextFact, TextFact, (_, _) => Task.CompletedTask);
        }

        foreach (var fact in facts)
        {
            var audience = roles.Select(role => role.Name).Where(fact.Visible).ToArray();
            scope.Declare(fact.Name, fact.Floor, fact.Accumulates, audience);
            if (fact.Initial is not null)
            {
                ImportInitial(scope, homes, fact, file.Ref);
            }

            foreach (var who in audience)
            {
                fact.Binding.Project(scope, who, fact, Text);
            }
        }

        if (lead?.Reviewer is not null)
        {
            ShowFeedback(scope, lead.Roles[0]);
        }
    }

    private static void ImportInitial(Scope scope, List<Home> homes, Definition fact, FactRef file)
    {
        var target = homes.SingleOrDefault(h => h.Floor == fact.Floor)?.Scope ?? scope;
        if (target != scope)
        {
            target.Declare(fact.Name, fact.Floor, fact.Accumulates);
        }

        if (fact.Several)
        {
            target.Import(Version(fact.Name, fact.Initial!.ToArray(), [file]));
        }
        else
        {
            target.Import(Version(fact.Name, fact.Initial![0], [file]));
        }
    }

    private static Fact<T> Version<T>(string name, T value, IReadOnlyList<FactRef> inputs) =>
        Fact<T>.Restore(new FactRef(Guid.NewGuid(), name), value, TextFact.Name, DateTimeOffset.UtcNow, inputs);

    private static void ShowFeedback(Scope scope, string who)
    {
        scope.Declare(ReviewKey.Name, seenBy: [who]);
        scope.Project(who, Feedback, TextFact, async (_, view) =>
        {
            if (await view.ReadAsync(ReviewKey) is { Value: { Approved: false } review })
            {
                view.Show(string.IsNullOrWhiteSpace(review.Comment) ? "Revise the previous reply." : review.Comment);
            }
        });
    }

    private sealed class ModelRole(PreparedFlow flow, Role role) : IRoleBinding
    {
        public void Validate(IServiceProviderIsService registry)
        {
            if (!registry.IsService(typeof(IModelFactory)))
            {
                throw new InvalidOperationException($"Register AddFlowBatyrAi() to use model role '{role.Name}'.");
            }
        }

        public ISpecialist Create(IServiceProvider services) =>
            flow.Specialist(services, role, services.GetRequiredService<IModelFactory>());
    }

    private ISpecialist Specialist(IServiceProvider services, Role role, IModelFactory factory)
    {
        var outputs = facts.Where(f => f.By == role.Name).ToArray();
        var cards = facts.Where(f => f.Visible(role.Name)).Select(f => f.CardKey).ToList();
        if (lead?.Reviewer is not null && lead.Roles[0] == role.Name)
        {
            cards.Add(Feedback);
        }

        return factory.Create(services, role, outputs, cards, lead?.Reviewer == role.Name, Text);
    }
}

internal interface IModelFactory
{
    ISpecialist Create(
        IServiceProvider services,
        Role role,
        Definition[] outputs,
        IReadOnlyList<FactKey<string>> cards,
        bool reviewer,
        string source);
}
