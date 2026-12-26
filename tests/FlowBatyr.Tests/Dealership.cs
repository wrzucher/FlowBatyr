using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr.Tests;

internal sealed record Showroom(string Key) : IFloor;

internal sealed record Turn(string Key) : IFloor<Showroom>;

[SeenBy(Dealership.Writer)]
internal sealed record Request(string Text);

[SeenBy(Dealership.Writer)]
internal sealed record Remark(string Text);

[SeenBy(Dealership.Reviewer)]
internal sealed record Answer(string Text);

internal sealed record Verdict(bool Approved);

internal sealed class Specialist(Func<Desk, Task> decide) : ISpecialist
{
    public Task DecideAsync(Desk desk) => decide(desk);
}

internal static class Dealership
{
    internal const string Writer = "consultant";
    internal const string Reviewer = "supervisor";
    internal const string Customer = "customer";
    internal static readonly FactKey<Answer> Reply = new(nameof(Answer));

    internal static IServiceCollection Services() => new ServiceCollection()
        .AddFocusBatyr(typeof(Dealership).Assembly)
        .AddFlowBatyr();

    internal static IServiceCollection WithJournal(
        this IServiceCollection services, out TestJournal journal, Action<Call>? recorded = null)
    {
        journal = new TestJournal(recorded);
        return services.AddSingleton<IFlowJournal>(journal);
    }

    internal static IServiceCollection With(this IServiceCollection services, string who, Func<Desk, Task> decide) =>
        services.AddKeyedSingleton<ISpecialist>(who, new Specialist(decide));

    internal static Scope Open(this IServiceProvider services, string turn = "first") =>
        services.GetRequiredService<Scope>().Open(new Showroom("dealer")).Open(new Turn(turn));

    internal static Flow Runner(this IServiceProvider services) => services.GetRequiredService<Flow>();

    internal static CancellationToken TestToken => Xunit.TestContext.Current.CancellationToken;

    internal static Task Reached(Task signal) =>
        signal.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    internal static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
