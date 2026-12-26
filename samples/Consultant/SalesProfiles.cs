using FlowBatyr;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;

internal sealed class SalesProfiles(Scope turn, AiProfile standard, AiProfile revision) : IAiProfileProvider
{
    public async Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!request.Structured || request.MediaTypes.Count > 0)
        {
            throw new NotSupportedException("The showroom supports structured text requests only.");
        }

        if (request.Profile == "sales" && (await turn.GetAsync<Review>())?.Value is { Approved: false })
        {
            return revision;
        }

        return standard;
    }

    internal static void Register(IServiceCollection services, string model, string revisionId)
    {
        services.AddScoped<IAiProfileProvider>(provider => new SalesProfiles(
            provider.GetRequiredService<Scope>(),
            new AiProfile(provider.GetRequiredKeyedService<IChatClient>(model), model, "Default"),
            new AiProfile(provider.GetRequiredKeyedService<IChatClient>(revisionId), revisionId, "Reviewer requested changes")));
    }
}
