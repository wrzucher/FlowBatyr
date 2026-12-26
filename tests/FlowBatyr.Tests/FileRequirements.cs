using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class FileRequirements
{
    /// <summary>F1. `Flow.Build` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task The_lead_and_reviewer_repeat_without_reopening_the_stockroom()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan:
              - Call: intake
              - Together: [inventory, finance]
              - Lead: sales
                Answer: Reply
                Reviewer: manager
                Attempts: 2
            Specialists: { intake: {}, inventory: {}, finance: {}, sales: {}, manager: {} }
            Facts:
              Reply: { By: sales, Seen: { manager: "{value}" } }
            """));
        var inventory = Signal();
        var finance = Signal();
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .With("intake", _ => Task.CompletedTask)
            .With("inventory", _ => Meet(inventory, finance))
            .With("finance", _ => Meet(finance, inventory))
            .With("sales", d => d.PutAsync(Sales.Reply, "Offer"))
            .With("manager", Reject)
            .BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.Equal(FlowState.Rejected, result.State);
        Assert.Null(result.Answer);
        Assert.Equal("intake", calls[0].Who);
        Assert.Equal(["finance", "inventory"], calls.Skip(1).Take(2).Select(c => c.Who).Order());
        Assert.Equal(["sales", "manager", "sales", "manager"], calls.Skip(3).Select(c => c.Who));
    }

    private static Task Meet(TaskCompletionSource ready, TaskCompletionSource other)
    {
        ready.SetResult();
        return Reached(other.Task);
    }

    private static async Task Reject(Desk desk)
    {
        await desk.GetAsync(Sales.Reply);
        await desk.PutAsync(new Review(false, "Include tax."));
    }

    /// <summary>F2. `PreparedFlow.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens.</summary>
    [FactAttribute]
    [Requirement<PreparedFlow>(nameof(PreparedFlow.OpenAsync))]
    public async Task Opening_a_file_places_values_on_their_floors_and_keeps_accumulating_messages()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read(ShowroomHours), typeof(Showroom));
        using var services = Services().AddFlowBatyrAi().BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();
        var note = new FactKey<string>("Note");

        // Act
        var turn = await file.OpenAsync(root, new Showroom("dealer"), new Turn("first"));
        await turn.Desk(Customer).PutAsync(note, "Pickup");
        await turn.Desk(Customer).PutAsync(note, "Saturday");

        // Assert
        Assert.Equal("Open: 9 to 5", (await services.Open("other").GetAsync(new FactKey<string>("Hours")))!.Value);
        Assert.Equal(["Pickup", "Saturday"], (await turn.GetAllAsync(note)).Select(f => f.Value));
    }

    private const string ShowroomHours = """
        Floors: { dealer: Showroom }
        Plan: [{ Lead: sales, Answer: Reply }]
        Specialists: { sales: {} }
        Facts:
          Hours: { Value: "Open: 9 to 5", Lives: dealer, Seen: { sales: "{value}" } }
          Note: { From: buyer, Accumulates: true, Seen: { sales: "{value}" } }
          Reply: { By: sales }
        """;

    /// <summary>F3. `AddFlowBatyrAi` supplies roles with `How` using the profile named in the definition. Other roles use the application's named specialists, including specialists that write nothing.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task A_registered_clerk_a_model_and_a_person_share_one_plan()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: warehouse }, { Call: sales }, { Call: manager }]
            Specialists: { warehouse: {}, sales: { How: Give a quote, Profile: dealer }, manager: {} }
            Facts:
              Availability: { By: warehouse, Seen: { sales: "Stock {value}" } }
              Reply: { By: sales }
            """));
        var model = new Model("""{"Reply":"Ready today"}""");
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddKeyedSingleton<IChatClient>("dealer", model)
            .With("warehouse", d => d.PutAsync(new FactKey<string>("Availability"), "Two"))
            .With("manager", _ => Task.CompletedTask)
            .BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        var calls = journal.For(result);
        Assert.Contains("Stock Two", Assert.Single(model.Calls).Messages.Last().Text);
        Assert.Equal("Ready today", (await turn.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("manager", calls.Last().Who);
        Assert.Empty(calls.Last().Written);
        Assert.True(result.Settled);
    }

    /// <summary>F4. `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task An_option_replaces_general_words_and_unaddressed_cards_stay_hidden()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Lead: sales, Answer: Reply }]
            Specialists: { sales: { How: Offer a car }, service: {} }
            Facts:
              Zone: { Value: West, Seen: { everyone: "Area {value}" } }
              Car:
                Value: new
                Seen: { sales: General }
                Options:
                  new: { Hint: Factory order, Seen: { sales: Offer warranty } }
                  used: { Hint: Stock car }
              Cost: { Value: Private, Seen: { service: "{value}" } }
              Reply: { By: sales }
            """));
        var journal = new Journal();
        using var services = Services().AddFlowBatyrAi().AddSingleton<IAiJournal>(journal).AddSingleton<IChatClient>(new Model("""{"Reply":"OK"}"""))
            .BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        await services.Runner().RunAsync(turn, file.Plan, TestToken);
        var all = await turn.Desk("sales").PeekCardsAsync();

        // Assert
        Assert.Equal(["Area West", "Offer warranty"], Assert.Single(journal).Cards.Select(c => Assert.IsType<Card<string>>(c).Value));
        Assert.Equal(["Car", "Zone"], all.Select(c => c.Name));
        Assert.DoesNotContain("Private", journal[0].Messages.Last().Text);
        Assert.DoesNotContain(PreparedFlow.TextFact.Name, journal[0].Messages.Last().Text);
    }

    /// <summary>F5. A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task The_supervisor_reads_the_sales_card_and_loses_it_when_sales_has_no_words()
    {
        // Arrange
        var request = new FactKey<Paint>("PaintRequest");
        var definition = FlowFile.Read("""
            Plan: [{ Call: sales }]
            Specialists: { sales: {}, manager: {} }
            Facts:
              PaintRequest:
                From: buyer
                Fields: { Color: {} }
                Seen: { sales: "Offer {Color}", manager: "Check: {sales}" }
              Route:
                From: buyer
                Seen: { manager: "Selected {value}: {sales}" }
                Options:
                  local: { Hint: Nearby, Seen: { sales: Pickup } }
                  far: { Hint: Remote }
            """);
        var file = Flow.Build(definition, [request]);
        using var services = Services().AddFlowBatyrAi().BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);

        // Act
        var desk = turn.Desk(Customer);
        await desk.PutAsync(request, new Paint("Blue"));
        var route = new FactKey<string>("Route");
        await desk.PutAsync(route, "local");
        var supervisor = turn.Desk("manager");
        var shown = await supervisor.PeekCardsAsync();
        await desk.PutAsync(route, "far");

        // Assert
        Assert.Equal(["Check: Offer Blue", "Selected local: Pickup"], shown.Select(c => Assert.IsType<Card<string>>(c).Value));
        Assert.Empty(await supervisor.PeekCardsAsync(route));
    }

    private sealed record Paint(string Color);

    /// <summary>F6. Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task Both_fact_and_field_options_guide_the_model_and_reject_invalid_codes()
    {
        // Arrange
        var definition = FlowFile.Read("""
            Plan: [{ Call: stock }]
            Specialists: { stock: { How: Choose stock } }
            Facts:
              Status: { By: stock, Options: { "yes": { Hint: In stock }, "no": { Hint: Sold } } }
              Paint:
                By: stock
                Fields:
                  Color:
                    Options: { blue: { Hint: Ocean finish } }
                Seen: { stock: "{Color}" }
            """);
        var file = Flow.Build(definition, [new FactKey<Paint>("Paint")]);
        var model = new Model("""{"Status":"yes","Paint":{"Color":"red"}}""", """{"Status":"no","Paint":{"Color":"blue"}}""");
        using var services = Services().WithJournal(out var journal).AddFlowBatyrAi()
            .AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.Equal(2, Assert.Single(journal.For(result)).Written.Count);
        var call = model.Calls.First();
        Assert.Contains("In stock", call.Messages[0].Text);
        Assert.Contains("Ocean finish", call.Messages[0].Text);
        var schema = Assert.IsType<ChatResponseFormatJson>(call.Options!.ResponseFormat).Schema!.Value.GetProperty("properties");
        Assert.Equal(2, schema.GetProperty("Status").GetProperty("enum").GetArrayLength());
        Assert.Equal("blue", schema.GetProperty("Paint").GetProperty("properties").GetProperty("Color").GetProperty("enum")[0].GetString());
        Assert.Contains("Paint.Color", model.Calls.Last().Messages.Last().Text);
        Assert.Equal("blue", (await turn.GetAsync(new FactKey<Paint>("Paint")))?.Value?.Color);
        Assert.Equal("no", (await turn.GetAsync(new FactKey<string>("Status")))!.Value);
    }

    /// <summary>F7. `Several` accepts a list of allowed codes and presents the selected options in order without duplicates.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task Selected_options_are_presented_once_each_in_selection_order()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: planner }]
            Specialists: { planner: { How: Pick helpers }, sales: {} }
            Facts:
              Helpers:
                By: planner
                Several: true
                Options:
                  stock: { Hint: Inventory, Seen: { sales: Check availability } }
                  finance: { Hint: Credit, Seen: { sales: Show terms } }
                  delivery: { Hint: Shipping }
            """));
        var model = new Model("""{"Helpers":["stock","finance","stock"]}""");
        using var services = Services().AddFlowBatyrAi().AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // Act
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);
        var card = await turn.Desk("sales").GetCardAsync(new FactKey<string>("Helpers"));

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(["stock", "finance"], (await turn.GetAsync(new FactKey<string[]>("Helpers")))!.Value!);
        Assert.Equal("Check availability\nShow terms", card?.Value);
    }

    /// <summary>F8. A model can supply several typed decisions in one answer, omitting optional decisions.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task One_review_can_include_a_note_or_leave_it_out()
    {
        // Arrange
        var file = Flow.Build(FlowFile.Read("""
            Plan: [{ Call: manager }]
            Specialists: { manager: { How: Check offer }, sales: {} }
            Facts:
              Decision: { By: manager }
              Note: { By: manager, Optional: true, Seen: { sales: "{value}" } }
            """));
        var model = new Model(
            """{"Decision":"revise","Ntoe":"Add tax"}""",
            """{"Decision":"revise","Note":"Add tax"}""",
            """{"Decision":"approve"}""",
            """{"Decision":"approve","Note":null,"extra":null}""");
        var journal = new Journal();
        using var services = Services().AddFlowBatyrAi().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .BuildServiceProvider();

        var notes = new List<string?>();

        // Act
        foreach (var key in new[] { "first", "second", "third" })
        {
            using var run = services.CreateScope();
            var turn = run.ServiceProvider.Open(key);
            await file.OpenAsync(turn);
            await run.ServiceProvider.Runner().RunAsync(turn, file.Plan, TestToken);
            notes.Add((await turn.GetAsync(Sales.Note))?.Value);
        }

        // Assert
        Assert.Contains("Note", journal[0].Problem!);
        Assert.Equal([0, 2, 1, 1], journal.Select(call => call.Decisions.Count));
        Assert.Equal(["Add tax", null, null], notes);
    }

    /// <summary>F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void The_editor_reports_independent_mistakes_with_their_lines_and_rejects_circular_cards()
    {
        // Arrange
        var draft = InvalidPlan;

        // Act
        var error = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(draft)));

        // Assert
        void Has(int line, string part) => Assert.Contains(error.Errors, e =>
            e.Line == line && e.Message.Contains(part, StringComparison.OrdinalIgnoreCase));
        Has(2, "separate groups");
        Has(10, "van");
        Has(5, "Missing");
        Has(11, "specialist");
        Has(11, "attic");
        Has(12, "source");
        Assert.DoesNotContain(error.Errors, e => (e.Line == 11 || e.Line == 12) && e.Message.Contains("Nobody"));
        Has(13, "Nobody sees");
        Has(14, "Shade");
        Has(15, "Circular");
    }

    /// <summary>F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public void A_worker_cannot_read_an_extra_output_of_its_peer()
    {
        // Arrange
        const string plan = """
            Plan: [{ Together: [reviewer, sales] }]
            Specialists: { reviewer: { How: Check the quote }, sales: {} }
            Facts:
              Decision: { By: reviewer }
              Correction: { By: reviewer, Optional: true, Seen: { sales: "{value}" } }
              Offer: { By: sales }
            """;

        // Act
        var parallel = Assert.Throws<FlowDefinitionException>(() => Flow.Build(FlowFile.Read(plan)));

        // Assert
        Assert.Contains(parallel.Errors, e => e.Line == 1 && e.Message.Contains("Correction"));
    }

    /// <summary>F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void Duplicate_names_point_to_the_second_line()
    {
        // Arrange
        const string text = "Plan: []\nPlan: []";

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(text));

        // Assert
        Assert.Contains(error.Errors, problem => problem.Line == 2);
    }

    /// <summary>F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void Tabs_are_invalid_indentation()
    {
        // Arrange
        const string text = "Plan:\n\t- Call: sales";

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(text));

        // Assert
        var problem = Assert.Single(error.Errors);
        Assert.Equal(2, problem.Line);
        Assert.Contains("tab", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void A_colon_in_plain_text_needs_quotes()
    {
        // Arrange
        const string text = "Plan: a: b";

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(text));

        // Assert
        Assert.Contains(error.Errors, problem => problem.Line == 1);
    }

    private const string InvalidPlan = """
        Plan:
          - Together: [sales, manager]
          - Call: sales
          - Call: manager
          - Call: Missing
        Specialists: { sales: {}, manager: {} }
        Facts:
          Price: { By: sales, Seen: { manager: "{value}" } }
          Tax: { By: manager }
          Kind: { Value: van, Options: { car: { Hint: Passenger } } }
          Memo: { By: missing, Lives: attic }
          Orphan: {}
          Unused: { From: supplier }
          Paint: { From: buyer, Seen: { sales: "{Shade}" } }
          Loop: { From: buyer, Seen: { manager: "{sales}", sales: "{manager}" } }
        """;

    /// <summary>F10. Each file-based model decision cites the exact version of `PreparedFlow.Text` even if no cards were shown. Editing another copy cannot replace the original decision's references.</summary>
    [FactAttribute]
    [Requirement<PreparedFlow>(nameof(PreparedFlow.Text))]
    public async Task A_model_decision_keeps_the_original_file_reference_even_without_cards()
    {
        // Arrange
        var original = Flow.Build(FlowFile.Read("""
            Plan: [{ Lead: sales, Answer: Reply }]
            Specialists: { sales: { How: Make an offer } }
            Facts: { Reply: { By: sales } }
            """));
        var edited = Flow.Build(FlowFile.Read(original.Text.Replace("offer", "appointment")));
        using var services = Services().AddFlowBatyrAi().AddSingleton<IChatClient>(new Model("""{"Reply":"Available"}"""))
            .BuildServiceProvider();
        var turn = services.Open();

        // Act
        await original.OpenAsync(turn);
        var result = await services.Runner().RunAsync(turn, original.Plan, TestToken);
        await turn.Desk("editor").PutAsync(PreparedFlow.TextFact, edited.Text);

        // Assert
        var offer = Assert.IsType<Fact<string>>(result.Answer);
        var file = Assert.Single(offer.BasedOn);
        Assert.Equal(PreparedFlow.TextFact.Name, file.Name);
        Assert.Equal(original.Text, Assert.IsType<Fact<string>>(await turn.FindAsync(file.Id)).Value);
        Assert.True(await turn.IsOutdatedAsync(offer));
    }

    /// <summary>F11. English YAML keys describe named specialists, facts and typed fields with their own options.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task The_dealership_plan_uses_typed_tire_options_and_an_explicit_reviewer()
    {
        // Arrange
        using var stream = typeof(FileRequirements).Assembly.GetManifestResourceStream("FlowBatyr.Tests.Dealership.yaml");
        using var reader = new StreamReader(stream!);
        var key = new FactKey<Advice>("Advice");
        var file = Flow.Build(FlowFile.Read(await reader.ReadToEndAsync(TestToken)), [key], typeof(Showroom));
        var model = new Model(
            """{"Season":["winter"]}""",
            """{"Advice":{"Tires":"winter"}}""",
            """{"approved":true,"comment":null}""");
        using var services = Services().AddFlowBatyrAi().AddKeyedSingleton<IChatClient>("sales", model)
            .With("inventory", _ => Task.CompletedTask)
            .With("delivery", _ => Task.CompletedTask)
            .BuildServiceProvider();
        var root = services.GetRequiredService<Scope>();

        // Act
        var turn = await file.OpenAsync(root, new Showroom("dealer"), new Turn("first"));
        var result = await services.Runner().RunAsync(turn, file.Plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        Assert.Equal(3, model.Calls.Count);
        Assert.Contains("Winter tires needed", model.Calls[1].Messages.Last().Text);
        Assert.Contains("Check winter", model.Calls[2].Messages.Last().Text);
        Assert.Equal("winter", Assert.IsType<Fact<Advice>>(result.Answer).Value?.Tires);
    }

    private sealed record Advice(string Tires);

    /// <summary>F12. Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.Build))]
    public async Task Concurrent_files_keep_their_own_models_instructions_and_cards()
    {
        // Arrange
        var first = Flow.Build(FlowFile.Read(BranchOffer));
        var second = Flow.Build(FlowFile.Read(BranchOffer.Replace("vans", "cars").Replace("Vans", "Cars")));
        var started = Signal();
        var resume = Signal();
        var vans = DelayedOffer(started, resume);
        var cars = new Model("""{"Reply":"Car"}""");
        using var services = Services().AddFlowBatyrAi().AddKeyedSingleton<IChatClient>("vans", vans)
            .AddKeyedSingleton<IChatClient>("cars", cars).BuildServiceProvider();
        using var firstRun = services.CreateScope();
        using var secondRun = services.CreateScope();
        var west = firstRun.ServiceProvider.Open();
        var east = secondRun.ServiceProvider.Open();

        // Act
        await first.OpenAsync(west);
        await second.OpenAsync(east);
        await RunConcurrently(firstRun, first, secondRun, second, started.Task, resume);

        // Assert
        Assert.Equal("Van", (await west.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("Car", (await east.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("Sell vans", Assert.Single(vans.Calls).Messages[0].Text);
        Assert.Contains("Vans Today", vans.Calls[0].Messages[1].Text);
        Assert.Equal("Sell cars", Assert.Single(cars.Calls).Messages[0].Text);
        Assert.Contains("Cars Today", cars.Calls[0].Messages[1].Text);
    }

    private static async Task RunConcurrently(
        IServiceScope firstRun,
        PreparedFlow first,
        IServiceScope secondRun,
        PreparedFlow second,
        Task started,
        TaskCompletionSource resume)
    {
        var west = firstRun.ServiceProvider;
        var east = secondRun.ServiceProvider;
        var pending = west.Runner().RunAsync(west.Open(), first.Plan, TestToken);
        await Reached(started);
        var other = east.Runner().RunAsync(east.Open(), second.Plan, TestToken);
        resume.SetResult();
        await Task.WhenAll(pending, other);
    }

    private static Model DelayedOffer(TaskCompletionSource started, TaskCompletionSource resume) =>
        new()
        {
            Respond = async _ =>
            {
                started.TrySetResult();
                await resume.Task;
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, """{"Reply":"Van"}"""));
            }
        };

    private const string BranchOffer = """
        Plan: [{ Lead: sales, Answer: Reply }]
        Specialists: { sales: { How: Sell vans, Profile: vans } }
        Facts:
          Offer: { Value: Today, Seen: { sales: "Vans {value}" } }
          Reply: { By: sales }
        """;
}
