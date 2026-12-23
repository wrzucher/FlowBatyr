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

internal sealed record Escalation(bool Needed);

internal sealed class Specialist(Func<Desk, Task> decide) : ISpecialist
{
    public Task DecideAsync(Desk desk) => decide(desk);
}

internal sealed class Reports : List<FlowStep>, IProgress<FlowStep>
{
    public void Report(FlowStep value) => Add(value);
}

internal static class Dealership
{
    internal const string Writer = "consultant";
    internal const string Reviewer = "supervisor";
    internal const string Customer = "customer";
    [SeenBy(Writer, "mechanic")]
    internal static readonly FactKey<string> WarrantyNote = new();
    internal static readonly FactKey<string> Topic = new();
    [Accumulates]
    internal static readonly FactKey<string> Messages = new();

    internal static IServiceCollection Services(IFactStore? store = null, Action<Projections>? projections = null)
    {
        var services = new ServiceCollection();
        if (store is not null)
        {
            services.AddSingleton(store);
        }

        return services
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .AddFlowBatyr(projections)
            .With(Writer, DraftAsync);
    }

    internal static IServiceCollection With(this IServiceCollection services, string who, Func<Desk, Task> decide) =>
        services.AddKeyedSingleton<ISpecialist>(who, new Specialist(decide));

    internal static Scope Open(this IServiceProvider services, string turn = "first") =>
        services.GetRequiredService<Scope>().Open(new Showroom("dealer")).Open(new Turn(turn));

    internal static Flow Runner(this IServiceProvider services) => services.GetRequiredService<Flow>();

    internal static CasePlan Review(int returns = 1) =>
        new CasePlan().Decide<Answer>(Writer).Returns(returns).Decide<Verdict>(Reviewer);

    internal static async Task DraftAsync(Desk desk)
    {
        var request = await desk.GetAsync<Request>();
        var remark = await desk.GetAsync<Remark>();
        await desk.PutAsync(new Answer($"{request?.Value?.Text} {remark?.Value?.Text}".Trim()));
    }

    internal static async Task ReviewAsync(Desk desk, string? correction = null)
    {
        await desk.GetAsync<Answer>();
        if (correction is not null)
        {
            await desk.PutAsync(new Remark(correction));
        }

        await desk.PutAsync(new Verdict(correction is null));
    }

    internal static CancellationToken TestToken => Xunit.TestContext.Current.CancellationToken;

    internal static Task Reached(Task signal) =>
        signal.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    internal static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
