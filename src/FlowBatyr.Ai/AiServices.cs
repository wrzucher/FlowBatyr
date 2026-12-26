using System.ComponentModel;
using System.Reflection;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FlowBatyr.Ai;

/// <summary>Registers model specialists and the runner.</summary>
public static class AiServices
{
    /// <summary>Enables model specialists declared in a flow definition.</summary>
    public static IServiceCollection AddFlowBatyrAi(this IServiceCollection services)
    {
        services.TryAddSingleton<IModelFactory, ModelFactory>();
        return AddRunner(services);
    }

    private static IServiceCollection AddRunner(IServiceCollection services)
    {
        services.TryAddScoped<IAiProfileProvider, RegisteredProfiles>();
        services.TryAddScoped<AiRunner>();
        return services;
    }

    /// <summary>Asks for a structured decision. The type description supplies the default instruction.</summary>
    public static IServiceCollection AddAiSpecialist<T>(
        this IServiceCollection services,
        string who,
        string? instruction = null,
        string? profile = null,
        ChatOptions? options = null,
        IReadOnlyList<FactKey>? cards = null,
        int maxAttempts = 2) =>
        Register(
            services,
            who,
            instruction ?? typeof(T).GetCustomAttribute<DescriptionAttribute>()?.Description,
            profile,
            options,
            cards,
            new StructuredOutput<T>(),
            maxAttempts);

    /// <summary>Asks for a text decision under the given key.</summary>
    public static IServiceCollection AddAiSpecialist(
        this IServiceCollection services,
        string who,
        FactKey<string> fact,
        string? instruction = null,
        string? profile = null,
        ChatOptions? options = null,
        IReadOnlyList<FactKey>? cards = null,
        int maxAttempts = 2) =>
        Register(services, who, instruction, profile, options, cards, new TextAnswer(fact), maxAttempts);

    private static IServiceCollection Register(
        IServiceCollection services,
        string who,
        string? instruction,
        string? profile,
        ChatOptions? options,
        IReadOnlyList<FactKey>? cards,
        IAnswerSource answer,
        int maxAttempts) =>
        AddRunner(services).AddKeyedTransient<ISpecialist>(who, (provider, _) =>
            new AiSpecialist(
                provider.GetRequiredService<AiRunner>(),
                new Presentation(cards),
                instruction,
                profile,
                options,
                answer,
                maxAttempts: maxAttempts));
}
