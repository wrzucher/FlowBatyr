using System.ComponentModel;
using System.Reflection;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr.Ai;

/// <summary>Registers model specialists and media on their desks.</summary>
public static class AiServices
{
    /// <summary>Asks for a structured decision. The type description supplies the default instruction.</summary>
    public static IServiceCollection AddAiSpecialist<T>(
        this IServiceCollection services,
        string who,
        string? instruction = null,
        string? model = null,
        ChatOptions? options = null) =>
        Register(
            services,
            who,
            instruction ?? typeof(T).GetCustomAttribute<DescriptionAttribute>()?.Description,
            model,
            options,
            facts => new StructuredAnswer<T>(facts));

    /// <summary>Asks for a text decision under the given key.</summary>
    public static IServiceCollection AddAiSpecialist(
        this IServiceCollection services,
        string who,
        FactKey<string> fact,
        string? instruction = null,
        string? model = null,
        ChatOptions? options = null) =>
        Register(services, who, instruction, model, options, _ => new TextAnswer(fact));

    /// <summary>Adds media to a visible card of type T.</summary>
    public static IServiceCollection AddAiContent<T>(this IServiceCollection services, Func<T, IEnumerable<AIContent>> contents) =>
        services.AddSingleton(new Media(value => value is T typed ? contents(typed) : []));

    private static IServiceCollection Register(
        IServiceCollection services,
        string who,
        string? instruction,
        string? model,
        ChatOptions? options,
        Func<IReadOnlyList<Fact>, IAnswer> answer) =>
        services.AddKeyedTransient<ISpecialist>(who, (provider, _) =>
            Create(provider, provider.GetRequiredService<Projections>(), instruction, model, options, answer));

    internal static ISpecialist Create(
        IServiceProvider provider,
        Projections projections,
        string? instruction,
        string? model,
        ChatOptions? options,
        Func<IReadOnlyList<Fact>, IAnswer> answer) =>
        new AiSpecialist(
            model is null ? provider.GetRequiredService<IChatClient>() : provider.GetRequiredKeyedService<IChatClient>(model),
            projections,
            provider.GetServices<Media>().ToArray(),
            provider.GetService<IAiJournal>(),
            instruction,
            model,
            options,
            answer);
}

internal sealed record Media(Func<object, IEnumerable<AIContent>> Render);
