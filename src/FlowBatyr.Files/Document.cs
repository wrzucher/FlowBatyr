namespace FlowBatyr.Files;

internal sealed class Document
{
    public Entries<string> Floors { get; init; } = new();

    public Entries<Role> Specialists { get; init; } = new();

    public Entries<Fact> Facts { get; init; } = new();

    public List<Command> Plan { get; init; } = [];

    internal FlowDefinition Definition() => new()
    {
        Floors = Floors.Items.Select(e => new FloorDefinition(e.Name, e.Value, e.Line)).ToArray(),
        Specialists = Specialists.Items.Select(e => new SpecialistDefinition(e.Name, e.Value.How, e.Value.Profile, e.Line)).ToArray(),
        Facts = Facts.Items.Select(e => e.Value.Definition(e.Name, e.Line)).ToArray(),
        Plan = Plan.Select(c => c.Value).ToArray()
    };

    internal sealed class Role
    {
        public string? How
        {
            get; init;
        }

        public string? Profile
        {
            get; init;
        }
    }

    internal sealed class Fact
    {
        public string? By
        {
            get; init;
        }

        public string? From
        {
            get; init;
        }

        public string? Lives
        {
            get; init;
        }

        public InitialValue? Value
        {
            get; init;
        }

        public bool Accumulates
        {
            get; init;
        }

        public bool Several
        {
            get; init;
        }

        public bool Optional
        {
            get; init;
        }

        public Entries<Field> Fields { get; init; } = new();

        public Entries<Option> Options { get; init; } = new();

        public Entries<string> Seen { get; init; } = new();

        internal FactDefinition Definition(string name, int line) => new(name, line)
        {
            By = By,
            From = From,
            Lives = Lives,
            Value = Value?.Items,
            Accumulates = Accumulates,
            Several = Several,
            Optional = Optional,
            Fields = Fields.Items.Select(f => f.Name).ToArray(),
            FieldOptions = Fields.Items.Where(f => f.Value.Options != null)
                .Select(f => new FieldOptions(f.Name, Choices(f.Value.Options!), f.Line)).ToArray(),
            Options = Choices(Options),
            Seen = Cards(Seen)
        };
    }

    internal sealed class Field
    {
        public Entries<Option>? Options
        {
            get; init;
        }
    }

    internal sealed class Option
    {
        public string Hint { get; init; } = "";

        public Entries<string> Seen { get; init; } = new();
    }

    private static CardDefinition[] Cards(Entries<string> seen) =>
        seen.Items.Select(e => new CardDefinition(e.Name, e.Value, e.Line)).ToArray();

    private static OptionDefinition[] Choices(Entries<Option> options) =>
        options.Items.Select(e => new OptionDefinition(e.Name, e.Value.Hint, e.Line)
        {
            Seen = Cards(e.Value.Seen)
        }).ToArray();
}
