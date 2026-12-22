using FlowBatyr;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var scripted = string.IsNullOrWhiteSpace(config["AI:Key"]);
if (!scripted && (string.IsNullOrWhiteSpace(config["AI:Model"]) || !Uri.TryCreate(config["AI:Endpoint"], UriKind.Absolute, out _)))
    throw new InvalidOperationException("Set AI:Model and AI:Endpoint when using AI:Key.");

builder.Services.AddSingleton<IChatClient>(_ => scripted ? new Script() :
    new OpenAI.Chat.ChatClient(config["AI:Model"], new ApiKeyCredential(config["AI:Key"]!),
        new OpenAIClientOptions { Endpoint = new Uri(config["AI:Endpoint"]!) }).AsIChatClient());
builder.Services.AddFocusBatyr().AddFlowBatyr()
    .AddKeyedSingleton<ISpecialist>("inventory", new Lookup("Stock", question =>
        "Our five-seat Willow wagon is in stock for $24,000." +
        (question.Contains("Friday", StringComparison.OrdinalIgnoreCase) ? " Friday pickup needs confirmation." : "")))
    .AddKeyedSingleton<ISpecialist>("credit", new Lookup("Finance", _ =>
        "Estimated $400 per month for 60 months at 0% APR with no deposit, subject to credit approval."));

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var root = app.Services.GetRequiredService<Scope>();
var flow = app.Services.GetRequiredService<Flow>();
app.Lifetime.ApplicationStopping.Register(root.Cancel);
var gate = new SemaphoreSlim(1);
var desk = await OpenAsync();

// Tabs share one showroom. Serialize commands and snapshots, never the model call.
app.MapGet("/desk", async () =>
{
    await gate.WaitAsync();
    try { return Results.Ok(await desk.ViewAsync(scripted)); }
    finally { gate.Release(); }
});
app.MapPost("/desk", async (Command command) =>
{
    await gate.WaitAsync();
    try
    {
        if (command.Session != desk.Id) return Results.Conflict();
        if (command.Action == "new")
        {
            var next = await OpenAsync();
            desk.Close();
            desk = next;
            return Results.Ok();
        }
        return await desk.ApplyAsync(command) ? Results.Ok() : Results.Conflict();
    }
    catch (FlowFileException error) { return Results.BadRequest(error.Message); }
    finally { gate.Release(); }
});
app.Run();

async Task<Conversation> OpenAsync()
{
    var path = Path.Combine(app.Environment.ContentRootPath, "consultant.yaml");
    var file = FlowFile.Read(await File.ReadAllTextAsync(path));
    var id = Guid.NewGuid();
    var scope = root.Open(new Showroom(id.ToString()));
    await file.OpenAsync(scope);
    return new Conversation(id, scope, file.Plan, flow);
}

sealed record Showroom(string Key) : IFloor;
sealed record Command(Guid Session, string Action, Guid? Version, string? Text);
