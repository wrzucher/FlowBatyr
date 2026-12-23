using FlowBatyr;
using FocusBatyr;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var scripted = string.IsNullOrWhiteSpace(config["AI:Key"]);
if (scripted)
{
    builder.Services.AddSingleton<IChatClient, Script>();
}
else
{
    RegisterModel(builder.Services, config);
}

builder.Services.AddFocusBatyr().AddFlowBatyr()
    .AddKeyedSingleton<ISpecialist, Inventory>("inventory")
    .AddKeyedSingleton<ISpecialist, Credit>("credit");

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var root = app.Services.GetRequiredService<Scope>();
var flow = app.Services.GetRequiredService<Flow>();
var path = Path.Combine(app.Environment.ContentRootPath, "consultant.yaml");
var showroom = new Showroom(root, flow, path, scripted);
app.Lifetime.ApplicationStopping.Register(root.Cancel);
app.MapGet("/desk", () => showroom.RequestAsync(null));
app.MapPost("/desk", (Command command) => showroom.RequestAsync(command));

var desk = await showroom.OpenAsync();
var worker = showroom.ServeAsync(desk);
try
{
    await app.RunAsync();
}
finally
{
    showroom.Close();
    await worker;
}

static void RegisterModel(IServiceCollection services, IConfiguration config)
{
    var model = config["AI:Model"];
    if (string.IsNullOrWhiteSpace(model) ||
        !Uri.TryCreate(config["AI:Endpoint"], UriKind.Absolute, out var endpoint))
    {
        throw new InvalidOperationException("Set AI:Model and AI:Endpoint when using AI:Key.");
    }

    var credentials = new ApiKeyCredential(config["AI:Key"]!);
    var options = new OpenAIClientOptions { Endpoint = endpoint };
    services.AddSingleton<IChatClient>(_ => new OpenAI.Chat.ChatClient(model, credentials, options).AsIChatClient());
}
