using FlowBatyr.Ai;
using FocusBatyr;

namespace FlowBatyr.Files;

/// <summary>A plan, its desk cards and the exact YAML that defines them.</summary>
public sealed class FlowFile
{
    private static readonly FactKey<string> Feedback = new(nameof(Review));
    private static readonly FactKey<Review> ReviewKey = new(nameof(Review));
    private readonly Definition[] facts;
    private readonly Role[] roles;
    private readonly Command? lead;

    /// <summary>The plan can run on any turn prepared for this file.</summary>
    public CasePlan Plan { get; } = new();

    /// <summary>The original file text.</summary>
    public string Text
    {
        get;
    }

    /// <summary>The version of the file used by a model decision.</summary>
    public static FactKey<string> TextFact { get; } = new("FlowFile.Text");

    /// <summary>Reads a plan with text or option facts and the specified floor types.</summary>
    public static FlowFile Read(string text, params Type[] floors) => new Reader(floors, []).Read(text);

    /// <summary>Reads a plan with typed keys for records declared using Fields.</summary>
    public static FlowFile Read(string text, IReadOnlyList<FactKey> bindings, params Type[] floors) =>
        new Reader(floors, bindings).Read(text);

    internal FlowFile(string text, Role[] roles, Definition[] facts, IReadOnlyList<Command> commands)
    {
        Text = text;
        this.roles = roles;
        this.facts = facts;
        lead = commands.SingleOrDefault(c => c.Answer is not null);
        foreach (var role in roles.Where(r => r.How is not null))
        {
            Plan.Bind(role.Name, services => Specialist(services, role));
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

    /// <summary>Opens a path in one run and imports file values on the corresponding floors.</summary>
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

    private ISpecialist Specialist(IServiceProvider services, Role role)
    {
        var outputs = facts.Where(f => f.By == role.Name).ToArray();
        var cards = facts.Where(f => f.Visible(role.Name)).Select(f => f.CardKey).ToList();
        if (lead?.Reviewer is not null && lead.Roles[0] == role.Name)
        {
            cards.Add(Feedback);
        }

        return AiServices.Create(
            services,
            cards,
            FileAnswer.Instruction(role.How!, outputs),
            role.Model,
            null,
            inputs => lead?.Reviewer == role.Name
                ? new StructuredAnswer<Review>(inputs, ReviewKey)
                : new FileAnswer(outputs),
            TextFact,
            Text);
    }
}

/// <summary>A problem on a one-based line in the file.</summary>
public sealed record FlowFileError(int Line, string Message);

/// <summary>The file could not be turned into a plan.</summary>
public sealed class FlowFileException : Exception
{
    internal FlowFileException(IReadOnlyList<FlowFileError> errors)
        : base(string.Join(Environment.NewLine, errors.Select(e => $"Line {e.Line}: {e.Message}"))) => Errors = errors;

    /// <summary>All problems found while reading the file.</summary>
    public IReadOnlyList<FlowFileError> Errors
    {
        get;
    }
}
