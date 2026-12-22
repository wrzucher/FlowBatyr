using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr;

/// <summary>Registers the plan runner and its specialists.</summary>
public static class FlowBatyrServiceCollectionExtensions
{
    /// <summary>Registers a runner and shared card definitions.</summary>
    public static IServiceCollection AddFlowBatyr(this IServiceCollection services, Action<Projections>? projections = null)
    {
        var cards = new Projections();
        projections?.Invoke(cards);
        return services.AddSingleton(cards).AddTransient<Flow>();
    }

    /// <summary>Reserves the decision for a person who writes at a separate desk.</summary>
    public static IServiceCollection AddPerson(this IServiceCollection services, string who) =>
        services.AddKeyedSingleton<ISpecialist>(who, new Person());

    private sealed class Person : ISpecialist
    {
        public Task DecideAsync(Desk desk) => Task.CompletedTask;
    }
}
