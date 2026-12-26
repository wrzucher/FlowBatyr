using FlowBatyr;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;

var builder = WebApplication.CreateBuilder(args.Where(a => a != "--smoke").ToArray());
var provider = RegisterModel(builder.Services, builder.Configuration);
builder.Services.AddFocusBatyr().AddFlowBatyr().AddFlowBatyrAi()
    .AddKeyedSingleton<ISpecialist, Intake>("intake")
    .AddKeyedSingleton<ISpecialist, Inventory>("inventory")
    .AddKeyedSingleton<ISpecialist, Credit>("credit");

if (args.Contains("--smoke", StringComparer.Ordinal))
{
    builder.Services.AddSingleton<IAiJournal, ConsoleJournal>();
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

static string RegisterModel(IServiceCollection services, IConfiguration config)
{
    if (config["AI:Provider"] == "Codex")
    {
        var executable = config["AI:Executable"] ?? "codex";
        var selected = config["AI:Model"] ?? "gpt-5.6-luna";
        services.AddSingleton<IChatClient>(new CodexClient(executable, selected));
        return $"Codex · {selected}";
    }

    if (string.IsNullOrWhiteSpace(config["AI:Key"]))
    {
        services.AddSingleton<IChatClient, Script>();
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
    services.AddSingleton<IChatClient>(_ => new OpenAI.Chat.ChatClient(model, credentials, options).AsIChatClient());
    return model;
}

internal sealed class ConsoleJournal : IAiJournal
{
    public Task StartedAsync(AiCall call)
    {
        Console.WriteLine($"{call.Who} · desk {call.Desk} · attempt {call.Attempt} · {call.Cards.Count} cards");
        return Task.CompletedTask;
    }

    public Task RecordAsync(AiCall call)
    {
        Console.WriteLine($"{call.Who} · {call.State} · {call.Decisions.Count} written");
        return Task.CompletedTask;
    }
}
