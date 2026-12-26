using FocusBatyr;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

internal static class AiDisplays
{
    internal static readonly FactKey<Request> Input = new(nameof(Request));
    internal static readonly FactKey<string> Inquiry = new();
    internal static readonly FactKey<string> Options = new();
    internal static readonly FactKey<VoiceNote> Voice = new();
    internal static readonly FactKey<string> Rule = new();
    internal static readonly FactKey<string> History = new();

    [SeenBy(Writer), Accumulates]
    internal static readonly FactKey<string> Entries = new();

    internal static Scope OpenForAi(this IServiceProvider services)
    {
        var turn = services.Open();
        turn.Declare(Rule.Name, seenBy: [Writer]);
        turn.Import(Stored(Rule, "view"));
        turn.Project(Writer, Inquiry, Rule, async (_, view) =>
        {
            if ((await view.ReadAsync(Input))?.Value is { } value)
            {
                view.Show(value.Text);
            }
        });
        turn.Project(Writer, Options, Rule, async (_, view) =>
        {
            if ((await view.ReadAsync(new FactKey<Catalog>(nameof(Catalog))))?.Value is { } catalog)
            {
                view.Show(string.Join(", ", catalog.Cars.Select(car => car.Code)));
            }
        });
        return turn;
    }

    internal static Fact<T> Stored<T>(FactKey<T> key, T value) =>
        Fact<T>.Restore(new FactRef(Guid.NewGuid(), key.Name), value, Customer, DateTimeOffset.UtcNow, []);
}
