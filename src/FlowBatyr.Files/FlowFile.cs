using FlowBatyr.Ai;
using FocusBatyr;

namespace FlowBatyr.Files;

/// <summary>A plan, its desk cards and the exact YAML that defines them.</summary>
public sealed class FlowFile
{
    private readonly Definition[] facts;
    private readonly Dictionary<string, Role> roles;
    private readonly Type[] floors;

    /// <summary>The plan can run on any scope opened for this file.</summary>
    public CasePlan Plan { get; } = new();

    /// <summary>Shows only the cards defined by the file, in file order.</summary>
    public Projections Projections
    {
        get;
    }

    /// <summary>The original file text.</summary>
    public string Text
    {
        get;
    }

    /// <summary>The version of the file used by a model decision.</summary>
    public static FactKey<string> TextFact { get; } = new("FlowFile.Text");

    /// <summary>Reads a plan. Pass the floor types named in the file.</summary>
    public static FlowFile Read(string text, params Type[] floors) => new Reader(floors).Read(text);

    internal FlowFile(
        string text,
        Type[] floors,
        Dictionary<string, Role> roles,
        Definition[] facts,
        List<List<FileStep>> rows)
    {
        Text = text;
        this.floors = floors;
        this.roles = roles;
        this.facts = facts;
        Projections = new Projections { FileCards = new FileCards(this) };
        foreach (var row in rows)
        {
            Plan.AtOnce(group =>
            {
                foreach (var step in row)
                {
                    AddStep(group, step);
                }
            });
        }
    }

    private void AddStep(CasePlan group, FileStep step)
    {
        var who = step.Fact.By!;
        var role = roles[who];
        group.Decide(
            new FactKey<object>(step.Fact.Name),
            who,
            role.How is null ? null : services => Specialist(services, who, role));
        foreach (var (fact, code) in step.Conditions)
        {
            group.When(new FactKey<object>(fact.Name), value => Matches(value, code));
        }

        if (step.Required is { } required)
        {
            group.Require(new FactKey<object>(step.Fact.Name), value => Matches(value, required));
        }

        group.Returns(step.Returns);
    }

    private static bool Matches(object value, string code) =>
        value is IEnumerable<string> values ? values.Contains(code) : value is string text && text == code;

    /// <summary>Declares the file's facts on a fresh scope and saves its starting values.</summary>
    public async Task OpenAsync(Scope scope)
    {
        var ai = roles.Where(pair => pair.Value.How is not null).Select(pair => pair.Key).ToArray();
        scope.Declare(TextFact.Name, seenBy: ai);
        foreach (var fact in facts)
        {
            scope.Declare(fact.Name, fact.Floor, fact.Accumulates, roles.Keys.Where(fact.Visible).ToArray());
        }

        var desk = scope.Desk(TextFact.Name, TextFact);
        await desk.PutAsync(TextFact, Text);
        foreach (var fact in facts)
        {
            if (fact.Value is { } value)
            {
                await desk.PutAsync(new FactKey<object>(fact.Name), value);
            }
        }
    }

    private ISpecialist Specialist(IServiceProvider services, string who, Role role)
    {
        var outputs = facts.Where(f => f.By == who).ToArray();
        IAnswer answer = outputs is [{ Fields.Length: 0, Options.Count: 0, Optional: false } only]
            ? new TextAnswer(new FactKey<string>(only.Name))
            : new FileAnswer(outputs);
        return AiServices.Create(
            services,
            Projections,
            FileAnswer.Instruction(role.How!, outputs),
            role.Model,
            null,
            _ => answer);
    }

    private sealed class FileCards(FlowFile file) : IFileCards
    {
        public IEnumerable<PresentedCard> Present(string who, IEnumerable<Fact> inputs)
        {
            var byName = inputs.ToLookup(fact => fact.Name);
            var original = byName[TextFact.Name].LastOrDefault()?.Value as string;
            var pages = original is not null && original != file.Text ? Read(original, file.floors).facts : file.facts;

            foreach (var page in pages)
            {
                foreach (var fact in byName[page.Name])
                {
                    if (fact.Value is { } value && page.Render(who, value) is { } words)
                    {
                        yield return new PresentedCard(fact, new Card(page.Name, words));
                    }
                }
            }
        }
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
