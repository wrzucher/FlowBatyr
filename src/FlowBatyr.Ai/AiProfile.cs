using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr.Ai;

/// <summary>Chooses a ready client and model for one request using application policy.</summary>
public interface IAiProfileProvider
{
    /// <summary>Called immediately before each attempt, including a correction.</summary>
    Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct);
}

/// <summary>The selected client owns its default model when ModelId is absent. Reason is for the journal only.</summary>
public sealed record AiProfile(IChatClient Client, string? ModelId = null, string? Reason = null);

/// <summary>Role, optional profile name and requirements derived from the rendered request.</summary>
public sealed record AiRequest(
    string Who,
    string? Profile,
    int Attempt,
    bool Structured,
    IReadOnlyList<string> MediaTypes)
{
    internal static AiRequest Create(
        string who,
        string? profile,
        int attempt,
        IReadOnlyList<ChatMessage> messages,
        ChatOptions settings)
    {
        var media = messages.SelectMany(message => message.Contents)
            .Select(MediaType)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new AiRequest(who, profile, attempt, settings.ResponseFormat is ChatResponseFormatJson, media);
    }

    private static string? MediaType(AIContent content) => content switch
    {
        DataContent data => data.MediaType,
        UriContent link => link.MediaType,
        HostedFileContent file => file.MediaType ?? "application/octet-stream",
        _ => null
    };
}

internal sealed class RegisteredProfiles(IServiceProvider services) : IAiProfileProvider
{
    public Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var client = request.Profile is { } name
            ? services.GetRequiredKeyedService<IChatClient>(name)
            : services.GetRequiredService<IChatClient>();
        return Task.FromResult(new AiProfile(client));
    }
}
