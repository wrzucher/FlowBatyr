using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.AiDisplays;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class ProfileRequirements
{
    private const string OfferJson = """{"model":"Van","price":20}""";
    private const string ReplyJson = """{"Reply":"Available"}""";
    private static readonly FactKey<string> RoutingTier = new();

    /// <summary>R3. Before each attempt the profile provider selects the client and model. The journal records the selection before sending and keeps the actual response model separately.</summary>
    [FactAttribute]
    [Requirement<IAiJournal>(nameof(IAiJournal.StartedAsync))]
    public async Task The_request_records_the_selected_model_before_the_service_returns_its_model_id()
    {
        // Arrange
        var journal = new Journal();
        var model = new Model
        {
            Respond = _ =>
            {
                var started = Assert.Single(journal.Requests);
                Assert.Equal("sales", started.Profile);
                Assert.Equal("fleet", started.Model);
                Assert.Equal("Commercial vehicles", started.ProfileReason);
                Assert.Null(started.ResponseModel);
                Assert.Empty(journal);
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, OfferJson))
                {
                    ModelId = "fleet-west"
                });
            }
        };
        var selector = new Selector((_, _) => Task.FromResult(new AiProfile(model, "fleet", "Commercial vehicles")));
        using var services = Services().AddSingleton<IAiJournal>(journal)
            .AddSingleton<IAiProfileProvider>(selector)
            .AddAiSpecialist<Offer>(Writer, profile: "sales").BuildServiceProvider();

        // Act
        var call = await services.Runner().CallAsync(services.Open(), Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        var completed = Assert.Single(journal);
        Assert.NotEqual(Guid.Empty, completed.RequestId);
        Assert.Equal(Assert.Single(journal.Requests).RequestId, completed.RequestId);
        Assert.Equal("fleet", Assert.Single(model.Calls).Options!.ModelId);
        Assert.Equal("fleet", completed.Model);
        Assert.Equal("fleet-west", completed.ResponseModel);
    }

    /// <summary>R4. An invalid structured answer can be corrected once when enabled. A correction resolves the profile again and keeps the original cards and response schema.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task A_correction_changes_clients_without_changing_the_original_inquiry()
    {
        // Arrange
        var journal = new Journal();
        var second = new Model(OfferJson);
        using var services = Services().AddSingleton<IAiJournal>(journal)
            .AddScoped<IAiProfileProvider>(provider => SalesSelector(provider.Open(), second))
            .AddAiSpecialist<Offer>(Writer, profile: "sales", cards: [Inquiry], maxAttempts: 2)
            .BuildServiceProvider();
        using var run = services.CreateScope();
        var turn = run.ServiceProvider.OpenForAi();
        var message = await turn.Desk(Customer).PutAsync(new Request("Van"));
        await turn.Desk("office").PutAsync(RoutingTier, "Private-standard");

        // Act
        var call = await run.ServiceProvider.Runner().CallAsync(turn, Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Completed, call.State);
        Assert.Equal("priority", Assert.Single(second.Calls).Options!.ModelId);
        Assert.Equal(["basic", "priority"], journal.Select(entry => entry.Model));
        Assert.Equal([1, 2], journal.Select(entry => entry.Attempt));
        Assert.Equal(journal.Requests.Select(r => r.RequestId), journal.Select(r => r.RequestId));
        Assert.NotEqual(journal[0].RequestId, journal[1].RequestId);
        Assert.Empty(journal[0].Decisions);
        Assert.Contains(journal[0].Problem!, journal[1].Messages.Last().Text);
        VerifyOriginalInquiry(call, journal, message);
    }

    private static Selector SalesSelector(Scope turn, Model second)
    {
        var first = new Model
        {
            Respond = async _ =>
            {
                await turn.Desk("office").PutAsync(RoutingTier, "Private-premium");
                await turn.Desk(Customer).PutAsync(new Request("Roadster"));
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, "{}"));
            }
        };
        return new Selector(async (request, _) =>
        {
            var tier = (await turn.GetAsync(RoutingTier))!.Value;
            Assert.Equal("sales", request.Profile);
            Assert.Equal(tier == "Private-standard" ? 1 : 2, request.Attempt);
            return tier == "Private-standard" ? new AiProfile(first, "basic") : new AiProfile(second, "priority");
        });
    }

    private static void VerifyOriginalInquiry(Call call, Journal journal, Fact<Request> message)
    {
        var original = Assert.IsType<ChatResponseFormatJson>(journal[0].Options.ResponseFormat);
        var correction = Assert.IsType<ChatResponseFormatJson>(journal[1].Options.ResponseFormat);
        Assert.Equal(original.Schema!.Value.GetRawText(), correction.Schema!.Value.GetRawText());
        foreach (var attempt in journal)
        {
            var card = Assert.IsType<Card<string>>(Assert.Single(attempt.Cards));
            Assert.Equal("Van", card.Value);
            Assert.Equal(message.Ref, Assert.Single(card.Sources).Ref);
            Assert.Contains(attempt.Messages, item => item.Text.Contains("Van"));
            Assert.DoesNotContain(attempt.Messages, item => item.Text.Contains("Roadster") || item.Text.Contains("Private-"));
        }

        Assert.Contains(message.Ref, call.Taken);
        Assert.DoesNotContain(call.Taken, input => input.Name == RoutingTier.Name);
        Assert.Equal(call.Taken, Assert.Single(call.Written).BasedOn);
        Assert.Equal(Assert.Single(call.Written).Ref, Assert.Single(journal[1].Decisions).Ref);
    }

    /// <summary>R4. An invalid structured answer can be corrected once when enabled. A correction resolves the profile again and keeps the original cards and response schema.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task A_network_failure_never_starts_a_correction()
    {
        // Arrange
        var outage = new HttpRequestException("Connection interrupted.");
        var model = new Model { Respond = _ => throw outage };
        var selector = new Selector((_, _) => Task.FromResult(new AiProfile(model)));
        using var services = Services().AddSingleton<IAiProfileProvider>(selector)
            .AddAiSpecialist<Offer>(Writer, maxAttempts: 2).BuildServiceProvider();

        // Act
        var call = await services.Runner().CallAsync(services.Open(), Writer, TestToken);

        // Assert
        Assert.Equal(CallState.Failed, call.State);
        Assert.Same(outage, call.Error);
        Assert.Single(selector.Requests);
        Assert.Single(model.Calls);
        Assert.Empty(call.Written);
    }

    /// <summary>R5. Registered specialists and roles built from definitions use the same provider. Application data used only for profile selection stays out of the prompt and the recorded answer inputs.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task A_registered_consultant_and_a_file_role_use_the_same_private_routing_data()
    {
        // Arrange
        var prepared = SalesFlow();
        var model = new Model(OfferJson, ReplyJson);
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddScoped<IAiProfileProvider>(provider => PrivateSelector(provider.Open(), model))
            .AddAiSpecialist<Offer>(Writer, profile: "sales").BuildServiceProvider();
        using var run = services.CreateScope();
        var turn = run.ServiceProvider.Open();
        await prepared.OpenAsync(turn);
        var tier = await turn.Desk("office").PutAsync(RoutingTier, "Private-retail");

        // Act
        var result = await run.ServiceProvider.Runner().RunAsync(turn, prepared.Plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.True(result.Settled);
        var selector = Assert.IsType<Selector>(run.ServiceProvider.GetRequiredService<IAiProfileProvider>());
        Assert.Equal([Writer, "clerk"], selector.Requests.Select(request => request.Who));
        Assert.All(selector.Requests, request => Assert.Equal("sales", request.Profile));
        Assert.Equal(2, model.Calls.Count);
        Assert.DoesNotContain(model.Calls.SelectMany(c => c.Messages), message => message.Text.Contains("Private-retail"));
        Assert.Equal([Writer, "clerk"], calls.Select(c => c.Who));
        Assert.DoesNotContain(tier.Ref, calls.SelectMany(c => c.Taken));
        Assert.All(calls, call => Assert.DoesNotContain(tier.Ref, Assert.Single(call.Written).BasedOn));
    }

    private static Selector PrivateSelector(Scope turn, Model model) =>
        new(async (_, _) =>
        {
            var tier = await turn.GetAsync(RoutingTier);
            Assert.Equal("Private-retail", tier?.Value);
            return new AiProfile(model, "retail");
        });

    private static PreparedFlow SalesFlow() => Flow.Build(FlowFile.Read("""
        Plan: [{ Call: consultant }, { Lead: clerk, Answer: Reply }]
        Specialists: { consultant: {}, clerk: { How: Confirm the offer, Profile: sales } }
        Facts: { Reply: { By: clerk } }
        """));

    /// <summary>R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task The_same_role_at_the_same_address_uses_each_turns_own_client()
    {
        // Arrange
        using var services = Services().AddScoped<IAiProfileProvider>(_ => new Branch())
            .AddAiSpecialist<Offer>(Writer, profile: "sales").BuildServiceProvider(validateScopes: true);
        using var west = services.CreateScope();
        using var east = services.CreateScope();
        var westBranch = Assert.IsType<Branch>(west.ServiceProvider.GetRequiredService<IAiProfileProvider>());
        var eastBranch = Assert.IsType<Branch>(east.ServiceProvider.GetRequiredService<IAiProfileProvider>());

        // Act
        var first = CallConsultant(west.ServiceProvider);
        var second = CallConsultant(east.ServiceProvider);
        await Reached(Task.WhenAll(westBranch.Started.Task, eastBranch.Started.Task));
        eastBranch.Release.SetResult(new AiProfile(new Model("""{"model":"Truck","price":40}""")));
        var eastCall = await second.WaitAsync(TimeSpan.FromSeconds(10), TestToken);
        westBranch.Release.SetResult(new AiProfile(new Model(OfferJson)));
        var westCall = await first.WaitAsync(TimeSpan.FromSeconds(10), TestToken);

        // Assert
        Assert.Equal("Van", Assert.IsType<Fact<Offer>>(Assert.Single(westCall.Written)).Value?.Model);
        Assert.Equal("Truck", Assert.IsType<Fact<Offer>>(Assert.Single(eastCall.Written)).Value?.Model);
    }

    private static Task<Call> CallConsultant(IServiceProvider services) =>
        services.Runner().CallAsync(services.Open(), Writer, TestToken);

    private sealed class Branch : IAiProfileProvider
    {
        internal TaskCompletionSource Started { get; } = Signal();

        internal TaskCompletionSource<AiProfile> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal CancellationToken Token
        {
            get; private set;
        }

        public Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
        {
            Token = ct;
            Started.TrySetResult();
            return Release.Task.WaitAsync(ct);
        }
    }

    /// <summary>R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task Canceling_profile_selection_never_sends_to_the_selected_or_backup_client()
    {
        // Arrange
        var model = new Model(OfferJson);
        var branch = new Branch();
        using var services = WithBackupClients(branch, model);
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestToken);

        // Act
        var pending = services.Runner().CallAsync(services.Open(), Writer, caller.Token);
        await Reached(branch.Started.Task);
        caller.Cancel();
        Assert.True(branch.Token.IsCancellationRequested);
        branch.Release.SetResult(new AiProfile(model));
        var call = await pending.WaitAsync(TimeSpan.FromSeconds(10), TestToken);

        // Assert
        Assert.Equal(CallState.Canceled, call.State);
        Assert.Empty(model.Calls);
        Assert.Empty(call.Written);
    }

    /// <summary>R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task A_failed_selection_cannot_fall_back_to_a_configured_client()
    {
        // Arrange
        var model = new Model(OfferJson);
        var error = new InvalidOperationException("Sales profile unavailable.");
        var provider = new Selector((_, _) => throw error);
        using var services = WithBackupClients(provider, model);

        // Act
        var call = await CallConsultant(services);

        // Assert
        Assert.Equal(CallState.Failed, call.State);
        Assert.Same(error, call.Error);
        Assert.Single(provider.Requests);
        Assert.Empty(model.Calls);
        Assert.Empty(call.Written);
    }

    private static ServiceProvider WithBackupClients(IAiProfileProvider provider, Model backup) =>
        Services().AddSingleton<IChatClient>(backup).AddKeyedSingleton<IChatClient>("sales", backup)
            .AddSingleton(provider)
            .AddAiSpecialist<Offer>(Writer, profile: "sales", maxAttempts: 2).BuildServiceProvider();

    /// <summary>R8. Without an application profile provider the default profile uses the configured chat client. A named profile uses the corresponding keyed client.</summary>
    [FactAttribute]
    [Requirement<IAiProfileProvider>(nameof(IAiProfileProvider.ResolveAsync))]
    public async Task The_registered_consultant_uses_the_default_client_and_the_file_requests_the_sales_client()
    {
        // Arrange
        var prepared = SalesFlow();
        var general = new Model(OfferJson);
        var sales = new Model(ReplyJson);
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi().AddSingleton<IChatClient>(general)
            .AddKeyedSingleton<IChatClient>("sales", sales)
            .AddAiSpecialist<Offer>(Writer).BuildServiceProvider();
        var turn = services.Open();
        await prepared.OpenAsync(turn);

        // Act
        var result = await services.Runner().RunAsync(turn, prepared.Plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Single(general.Calls);
        Assert.Single(sales.Calls);
        Assert.Equal("Van", Assert.IsType<Fact<Offer>>(Assert.Single(journal.For(result)[0].Written)).Value?.Model);
        Assert.Equal("Available", Assert.IsType<Fact<string>>(result.Answer).Value);
    }

    private sealed class Selector(Func<AiRequest, CancellationToken, Task<AiProfile>> select) : IAiProfileProvider
    {
        internal List<AiRequest> Requests { get; } = [];

        public Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return select(request, ct);
        }
    }
}
