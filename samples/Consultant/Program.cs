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
app.MapPost("/buyer/{session:guid}", (Guid session, Question question) =>
    new BuyerDesk(showroom, session).AskAsync(question.Text));
app.MapGet("/buyer/{session:guid}", (Guid session, Guid? after) =>
    new BuyerDesk(showroom, session).RepliesAsync(after));
await app.RunAsync();

static string RegisterProfiles(IServiceCollection services, IConfiguration config)
{
    var codex = config["AI:Provider"] == "Codex";
    var scripted = !codex && string.IsNullOrWhiteSpace(config["AI:Key"]);
    var model = scripted ? "script" : config["AI:Model"] ?? (codex ? "gpt-5.6-luna" : null);
    var revision = scripted ? "script-revision" : config["AI:RevisionModel"];
    if (string.IsNullOrWhiteSpace(model))
    {
        throw new InvalidOperationException("Set AI:Model when using AI:Key.");
    }

    var revisionId = string.IsNullOrWhiteSpace(revision) ? model : revision;
    foreach (var name in new[] { model, revisionId }.Distinct(StringComparer.Ordinal))
    {
        if (codex)
        {
            var executable = config["AI:Executable"] ?? "codex";
            services.AddKeyedSingleton<IChatClient>(name, (_, _) => new CodexClient(executable, name));
        }
        else if (scripted)
        {
            services.AddKeyedSingleton<IChatClient, Script>(name);
        }
        else
        {
            RegisterClient(services, config, name);
        }
    }

    SalesProfiles.Register(services, model, revisionId);
    return scripted ? "Scripted model" : codex ? $"Codex · {model}" : model;
}

static void RegisterClient(IServiceCollection services, IConfiguration config, string name)
{
    if (!Uri.TryCreate(config["AI:Endpoint"], UriKind.Absolute, out var endpoint))
    {
        throw new InvalidOperationException("Set AI:Endpoint when using AI:Key.");
    }

    var credentials = new ApiKeyCredential(config["AI:Key"]!);
    var options = new OpenAIClientOptions { Endpoint = endpoint };
    services.AddKeyedSingleton<IChatClient>(name, (_, _) =>
        new OpenAI.Chat.ChatClient(name, credentials, options).AsIChatClient());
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
