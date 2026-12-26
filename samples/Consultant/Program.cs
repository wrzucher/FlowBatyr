using FlowBatyr;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;

var builder = WebApplication.CreateBuilder(args.Where(a => a != "--smoke").ToArray());
var provider = RegisterProfiles(builder.Services, builder.Configuration);
builder.Services.AddFocusBatyr().AddFlowBatyr().AddFlowBatyrAi()
    .AddKeyedSingleton<ISpecialist, Intake>("intake")
    .AddKeyedSingleton<ISpecialist, Inventory>("inventory")
    .AddKeyedSingleton<ISpecialist, Credit>("credit");

if (args.Contains("--smoke", StringComparer.Ordinal))
{
    builder.Services.AddSingleton<IFlowJournal, ConsoleJournal>().AddSingleton<IAiJournal, ConsoleJournal>();
}

var app = builder.Build();
var path = Path.Combine(app.Environment.ContentRootPath, "consultant.yaml");
await using var showroom = new Showroom(app.Services.GetRequiredService<IServiceScopeFactory>(), path, provider);
if (args.Contains("--smoke", StringComparer.Ordinal))
{
    await showroom.DemonstrateAsync();
    return;
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/desk", () => showroom.RequestAsync(null));
app.MapPost("/desk", (Command command) => showroom.RequestAsync(command));
await app.RunAsync();

static string RegisterProfiles(IServiceCollection services, IConfiguration config)
{
    if (config["AI:Provider"] == "Codex")
    {
        var executable = config["AI:Executable"] ?? "codex";
        var selected = config["AI:Model"] ?? "gpt-5.6-luna";
        SalesProfiles.Register(services, selected, config["AI:RevisionModel"], name => new CodexClient(executable, name));
        return $"Codex · {selected}";
    }

    if (string.IsNullOrWhiteSpace(config["AI:Key"]))
    {
        SalesProfiles.Register(services, "script", "script-revision", _ => new Script());
        return "Scripted model";
    }

    var model = config["AI:Model"];
    if (string.IsNullOrWhiteSpace(model) ||
        !Uri.TryCreate(config["AI:Endpoint"], UriKind.Absolute, out var endpoint))
    {
        throw new InvalidOperationException("Set AI:Model and AI:Endpoint when using AI:Key.");
    }

    var credentials = new ApiKeyCredential(config["AI:Key"]!);
    var options = new OpenAIClientOptions { Endpoint = endpoint };
    SalesProfiles.Register(
        services,
        model,
        config["AI:RevisionModel"],
        name => new OpenAI.Chat.ChatClient(name, credentials, options).AsIChatClient());
    return model;
}

internal sealed class ConsoleJournal : IFlowJournal, IAiJournal
{
    public Task StartedAsync(CallStart start)
    {
        Console.WriteLine($"{start.Who} · desk {start.Desk} · run {start.RunId}");
        return Task.CompletedTask;
    }

    public Task RecordAsync(Call call)
    {
        Console.WriteLine($"{call.Who} · desk {call.Desk} · {call.State} · {call.Written.Count} written");
        return Task.CompletedTask;
    }

    public Task StartedAsync(AiCall call)
    {
        Console.WriteLine($"{call.Who} · desk {call.Desk} · attempt {call.Attempt} · {call.Cards.Count} cards");
        Console.WriteLine($"Selected {call.Model} ({call.ProfileReason})");
        return Task.CompletedTask;
    }

    public Task RecordAsync(AiCall call)
    {
        Console.WriteLine($"{call.Who} · {call.State} · {call.Decisions.Count} written");
        return Task.CompletedTask;
    }
}
