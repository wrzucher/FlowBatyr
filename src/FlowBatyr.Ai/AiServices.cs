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
        return services;
    }

    /// <summary>Asks for a structured decision. The type description supplies the default instruction.</summary>
    public static IServiceCollection AddAiSpecialist<T>(
        this IServiceCollection services,
        string who,
        string? instruction = null,
        string? model = null,
        ChatOptions? options = null,
        IReadOnlyList<FactKey>? cards = null) =>
        Register(
            services,
            who,
            instruction ?? typeof(T).GetCustomAttribute<DescriptionAttribute>()?.Description,
            model,
            options,
            cards ?? [],
            facts => new StructuredAnswer<T>(facts));

    /// <summary>Asks for a text decision under the given key.</summary>
    public static IServiceCollection AddAiSpecialist(
        this IServiceCollection services,
        string who,
        FactKey<string> fact,
        string? instruction = null,
        string? model = null,
        ChatOptions? options = null,
        IReadOnlyList<FactKey>? cards = null) =>
        Register(services, who, instruction, model, options, cards ?? [], _ => new TextAnswer(fact));

    /// <summary>Renders a projected card of type T as model content.</summary>
    public static IServiceCollection AddAiContent<T>(this IServiceCollection services, Func<T, IEnumerable<AIContent>> contents) =>
        services.AddSingleton<Media>(new Media<T>(contents));

    private static IServiceCollection Register(
        IServiceCollection services,
        string who,
        string? instruction,
        string? model,
        ChatOptions? options,
        IReadOnlyList<FactKey> cards,
        Func<IReadOnlyList<Fact>, IAnswer> answer) =>
        services.AddKeyedTransient<ISpecialist>(who, (provider, _) =>
            Create(provider, cards, instruction, model, options, answer));

    internal static ISpecialist Create(
        IServiceProvider provider,
        IReadOnlyList<FactKey> cards,
        string? instruction,
        string? model,
        ChatOptions? options,
        Func<IReadOnlyList<Fact>, IAnswer> answer,
        FactKey<string>? instructionSource = null,
        string? expectedSource = null) =>
        new AiSpecialist(
            model is null ? provider.GetRequiredService<IChatClient>() : provider.GetRequiredKeyedService<IChatClient>(model),
            new Presentation(cards, provider.GetServices<Media>().ToArray()),
            provider.GetService<IAiJournal>(),
            instruction,
            model,
            options,
            answer,
            instructionSource,
            expectedSource);
}
