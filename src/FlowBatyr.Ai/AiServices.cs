using System.ComponentModel;
using System.Reflection;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FlowBatyr.Ai;

/// <summary>Registers model specialists and media on their desks.</summary>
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
        services.TryAddScoped(provider => new AiRunner(
            provider.GetRequiredService<IAiProfileProvider>(),
            provider.GetService<IAiJournal>(),
            provider.GetServices<Media>().ToArray()));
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
            facts => new StructuredAnswer<T>(facts),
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
        Register(services, who, instruction, profile, options, cards, _ => new TextAnswer(fact), maxAttempts);

    /// <summary>Renders a projected card of type T as model content.</summary>
    public static IServiceCollection AddAiContent<T>(this IServiceCollection services, Func<T, IEnumerable<AIContent>> contents) =>
        services.AddSingleton<Media>(new Media<T>(contents));

    private static IServiceCollection Register(
        IServiceCollection services,
        string who,
        string? instruction,
        string? profile,
        ChatOptions? options,
        IReadOnlyList<FactKey>? cards,
        Func<IReadOnlyList<Fact>, IAnswer> answer,
        int maxAttempts) =>
        AddRunner(services).AddKeyedTransient<ISpecialist>(who, (provider, _) =>
            Create(provider, cards, instruction, profile, options, answer, maxAttempts: maxAttempts));

    internal static ISpecialist Create(
        IServiceProvider provider,
        IReadOnlyList<FactKey>? cards,
        string? instruction,
        string? profile,
        ChatOptions? options,
        Func<IReadOnlyList<Fact>, IAnswer> answer,
        FactKey<string>? instructionSource = null,
        string? expectedSource = null,
        int maxAttempts = 2) =>
        new AiSpecialist(
            provider.GetRequiredService<AiRunner>(),
            new Presentation(cards, provider.GetServices<Media>().ToArray()),
            instruction,
            profile,
            options,
            answer,
            instructionSource,
            expectedSource,
            maxAttempts);
}
