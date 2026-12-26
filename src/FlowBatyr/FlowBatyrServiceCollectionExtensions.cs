using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FlowBatyr;

/// <summary>Registers the runner for use alongside Focus.</summary>
public static class FlowBatyrServiceCollectionExtensions
{
    /// <summary>Registers a runner that resolves keyed specialists in the calling service scope.</summary>
    public static IServiceCollection AddFlowBatyr(this IServiceCollection services)
    {
        services.TryAddScoped<Flow>();
        return services;
    }
}
