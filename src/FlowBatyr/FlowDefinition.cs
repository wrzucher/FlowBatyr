using System.Text.Json;

namespace FlowBatyr;

/// <summary>A portable description of a flow. Build it before opening a turn.</summary>
public sealed record FlowDefinition
{
    /// <summary>Floor aliases resolved against the application types supplied to Build.</summary>
    public IReadOnlyList<FloorDefinition> Floors { get; init; } = [];

    /// <summary>Named roles available to the plan.</summary>
    public IReadOnlyList<SpecialistDefinition> Specialists { get; init; } = [];

    /// <summary>Sources and decisions in card display order.</summary>
    public IReadOnlyList<FactDefinition> Facts { get; init; } = [];

    /// <summary>Calls in execution order, optionally ending with a lead.</summary>
    public IReadOnlyList<PlanCommand> Plan { get; init; } = [];

    private Source? Original
    {
        get; init;
    }

    internal FlowDefinition WithSource(string text) =>
        this with
        {
            Original = new Source(text, JsonSerializer.Serialize(this))
        };

    // A copy edited in code must never cite the original document as its active rules.
    internal string SourceText()
    {
        var current = JsonSerializer.Serialize(this);
        return current == Original?.Content ? Original.Text : current;
    }

    private sealed record Source(string Text, string Content);
}

/// <summary>A local name for a floor type supplied by the application.</summary>
public sealed record FloorDefinition(string Name, string TypeName, int Line = 0);

/// <summary>A role supplied by the application or described in the definition.</summary>
public sealed record SpecialistDefinition(string Name, string? How = null, string? Profile = null, int Line = 0);

/// <summary>A fact source, its possible values and its audience.</summary>
public sealed record FactDefinition(string Name, int Line = 0)
{
    /// <summary>Specialist responsible for this decision.</summary>
    public string? By
    {
        get; init;
    }

    /// <summary>Application source that supplies the value.</summary>
    public string? From
    {
        get; init;
    }

    /// <summary>Initial constant, with one element for a scalar.</summary>
    public IReadOnlyList<string>? Value
    {
        get; init;
    }

    /// <summary>Floor alias for facts shared across child scopes.</summary>
    public string? Lives
    {
        get; init;
    }

    /// <summary>Keep every version available to the desk.</summary>
    public bool Accumulates
    {
        get; init;
    }

    /// <summary>Allow the specialist to omit this decision.</summary>
    public bool Optional
    {
        get; init;
    }

    /// <summary>Accept a list of option codes.</summary>
    public bool Several
    {
        get; init;
    }

    /// <summary>Public property names of a typed record.</summary>
    public IReadOnlyList<string> Fields { get; init; } = [];

    /// <summary>Card templates by audience.</summary>
    public IReadOnlyList<CardDefinition> Seen { get; init; } = [];

    /// <summary>Permitted values for this fact.</summary>
    public IReadOnlyList<OptionDefinition> Options { get; init; } = [];

    /// <summary>Constraints on individual record fields.</summary>
    public IReadOnlyList<FieldOptions> FieldOptions { get; init; } = [];
}

/// <summary>Text shown to a named specialist or to everyone.</summary>
public sealed record CardDefinition(string Who, string Text, int Line = 0);

/// <summary>A value with a description and optional cards.</summary>
public sealed record OptionDefinition(string Code, string Hint, int Line = 0)
{
    /// <summary>Card templates by audience.</summary>
    public IReadOnlyList<CardDefinition> Seen { get; init; } = [];
}

/// <summary>Allowed values for one field of a record.</summary>
public sealed record FieldOptions(string Field, IReadOnlyList<OptionDefinition> Options, int Line = 0);

/// <summary>One call, parallel group or final lead in a plan.</summary>
public sealed record PlanCommand
{
    /// <summary>One specialist to call.</summary>
    public string? Call
    {
        get; init;
    }

    /// <summary>Independent specialists to run in parallel.</summary>
    public IReadOnlyList<string>? Together
    {
        get; init;
    }

    /// <summary>Author of the final answer.</summary>
    public string? Lead
    {
        get; init;
    }

    /// <summary>Required fact to return on success.</summary>
    public string? Answer
    {
        get; init;
    }

    /// <summary>Optional reviewer of the current draft.</summary>
    public string? Reviewer
    {
        get; init;
    }

    /// <summary>Maximum drafts including the first, required with a reviewer.</summary>
    public int? Attempts
    {
        get; init;
    }

    /// <summary>One-based source line, or zero if unavailable.</summary>
    public int Line
    {
        get; init;
    }
}
