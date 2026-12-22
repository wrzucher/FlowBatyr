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
    /// <summary>F1. `FlowFile.Read` turns a YAML text into a `CasePlan` that `Flow` runs like a plan written in C#: order, rows, conditions, and returns.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task A_file_runs_rows_in_order_and_stops_after_the_allowed_revision()
    {
        // A sale needs a quote and a check. No trade-in is requested.
        var file = FlowFile.Read("""
            Plan:
              - Decide: [Draft, StockCheck]
                When: { Kind: sale }
                Returns: 1
              - Decide: Trade
                When: { Kind: exchange }
              - Decide: Review
            Specialists: { sales: {}, warehouse: {}, manager: {}, appraiser: {} }
            Facts:
              Kind: { Value: sale, Options: { sale: Purchase, exchange: Trade } }
              Draft: { By: sales, Seen: { manager: "{value}" } }
              StockCheck: { By: warehouse }
              Trade: { By: appraiser }
              Review: { By: manager }
              Correction: { By: manager, Seen: { sales: "{value}" } }
            """);
        var inspections = Signal();
        var checks = 0;
        using var services = Services().With("sales", async desk =>
        {
            await Reached(inspections.Task);
            await desk.GetAsync(new FactKey<string>("Correction"));
            await desk.PutAsync(new FactKey<string>("Draft"), "Offer");
        }).With("warehouse", async desk =>
        {
            await desk.PutAsync(new FactKey<string>("StockCheck"), "Ready");
            inspections.SetResult();
        }).AddPerson("appraiser").With("manager", async desk =>
        {
            Assert.True(++checks <= 2);
            Assert.NotNull(await desk.GetAsync(new FactKey<string>("Draft")));
            await desk.PutAsync(new FactKey<string>("Correction"), $"Fix {checks}");
            await desk.PutAsync(new FactKey<string>("Review"), "Revise");
        }).BuildServiceProvider();
        var turn = services.Open();

        // The manager asks for a second change.
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);

        // The first revision used the whole allowance.
        Assert.Equal(FlowState.ReturnsSpent, result.State);
        Assert.Equal("Draft", Assert.Single(result.StoppedAt).Fact);
        Assert.Equal(2, checks);
        Assert.Null(await turn.GetAsync(new FactKey<string>("Trade")));
    }

    /// <summary>F2. `FlowFile.OpenAsync` describes the facts of the file on a scope and records the values written in the file.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.OpenAsync))]
    public async Task Opening_a_file_places_values_on_their_floors_and_keeps_accumulating_messages()
    {
        // A showroom shares its hours across enquiries.
        var file = FlowFile.Read("""
            Floors: { dealer: Showroom }
            Plan: [{ Decide: Reply }]
            Specialists: { sales: {} }
            Facts:
              Hours: { Value: "Open: 9 to 5", Lives: dealer, Seen: { sales: "{value}" } }
              Note: { From: buyer, Accumulates: yes, Seen: { sales: "{value}" } }
              Reply: { By: sales }
            """, typeof(Showroom));
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();

        // Two notes arrive in one turn.
        await file.OpenAsync(turn);
        var note = new FactKey<string>("Note");
        await turn.Desk(Customer).PutAsync(note, "Pickup");
        await turn.Desk(Customer).PutAsync(note, "Saturday");

        // The hours are shared. Both notes remain on this desk.
        Assert.Equal("Open: 9 to 5", (await services.Open("other").GetAsync(new FactKey<string>("Hours")))!.Value);
        var desk = await turn.Desk("sales").GetAllAsync();
        Assert.Equal(["Pickup", "Saturday"], desk.Where(f => f.Name == "Note").Select(f => f.Value));
    }

    /// <summary>F3. A specialist with an instruction in the file is an AI specialist. One without an instruction is taken from the application's registrations, so code and people take part by name.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task A_registered_clerk_a_model_and_a_person_share_one_plan()
    {
        // The warehouse uses code. The manager decides later.
        var file = FlowFile.Read("""
            Plan: [{ Decide: Availability }, { Decide: Reply }, { Decide: Approval }]
            Specialists: { warehouse: {}, sales: { How: Give a quote, Model: dealer }, manager: {} }
            Facts:
              Availability: { By: warehouse, Seen: { sales: "Stock {value}" } }
              Reply: { By: sales }
              Approval: { By: manager }
            """);
        var model = new Model("Ready today");
        using var services = Services().AddKeyedSingleton<IChatClient>("dealer", model)
            .With("warehouse", d => d.PutAsync(new FactKey<string>("Availability"), "Two"))
            .AddPerson("manager").BuildServiceProvider();
        var turn = services.Open();

        // The registered clerk supplies the model with stock.
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);

        // The model replied and the manager has the next decision.
        Assert.Contains("Stock Two", Assert.Single(model.Calls).Messages.Last().Text);
        Assert.Equal("Ready today", (await turn.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("manager", Assert.Single(result.StoppedAt).Who);
    }

    /// <summary>F4. A specialist sees a fact of a `FlowFile` only when the file gives them words for it. Words inside a chosen option replace the general ones.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task An_option_replaces_general_words_and_unaddressed_cards_stay_hidden()
    {
        // Sales has special wording for a new car. Only service sees the repair cost.
        var file = FlowFile.Read("""
            Plan: [{ Decide: Reply }]
            Specialists: { sales: { How: Offer a car }, service: {} }
            Facts:
              Zone: { Value: West, Seen: { everyone: "Area {value}" } }
              Car:
                Value: new
                Seen: { sales: General }
                Options:
                  new: { When: Factory order, sales: Offer warranty }
                  used: Stock car
              Cost: { Value: Private, Seen: { service: "{value}" } }
              Reply: { By: sales }
            """);
        var journal = new Journal();
        using var services = Services().AddSingleton<IAiJournal>(journal).AddSingleton<IChatClient>(new Model("OK"))
            .BuildServiceProvider();
        var turn = services.Open();

        // Read both the model desk and the complete set of stored values.
        await file.OpenAsync(turn);
        await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);
        var all = await turn.Desk("audit", new FactKey<string>("Cost"), new FactKey<string>("Car")).GetAllAsync();

        // Only the addressed cards reach sales, in file order.
        Assert.Equal(["Area West", "Offer warranty"], Assert.Single(journal).Cards.Select(c => c.Text));
        Assert.Equal("Offer warranty", Assert.Single(file.Projections.Render("sales", all)).Text);
        Assert.DoesNotContain("Private", journal[0].Messages.Last().Text);
        Assert.DoesNotContain("FlowFile.Text", journal[0].Messages.Last().Text);
    }

    /// <summary>F5. A `FlowFile` projection can use the value, its fields, and the words shown to another specialist. A reference to a card that specialist does not have hides the card.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task The_supervisor_reads_the_sales_card_and_loses_it_when_sales_has_no_words()
    {
        // The supervisor quotes the wording shown to sales.
        var file = FlowFile.Read("""
            Plan: [{ Decide: Reply }]
            Specialists: { sales: {}, manager: {} }
            Facts:
              Request:
                From: buyer
                Fields: [Color]
                Seen: { sales: "Offer {Color}", manager: "Check: {sales}" }
              Route:
                From: buyer
                Seen: { manager: "Selected {value}: {sales}" }
                Options:
                  local: { When: Nearby, sales: Pickup }
                  far: Remote
              Reply: { By: sales }
            """);
        using var services = Services().BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);

        // The buyer moves out of the pickup area.
        var desk = turn.Desk(Customer);
        var request = await desk.PutAsync(new FactKey<Dictionary<string, string>>("Request"), new() { ["Color"] = "Blue" });
        var route = new FactKey<string>("Route");
        var local = await desk.PutAsync(route, "local");
        var remote = await desk.PutAsync(route, "far");

        // The remote option has no sales card to quote.
        var cards = file.Projections.Render("manager", [request, local, remote]);
        Assert.Equal(["Check: Offer Blue", "Selected local: Pickup"], cards.Select(c => c.Text));
    }

    /// <summary>F6. The options of a `FlowFile` fact and of its fields limit the model's answer and are listed in its instruction.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task Both_fact_and_field_options_guide_the_model_and_reject_invalid_codes()
    {
        // The warehouse gives codes for availability and paint.
        var file = FlowFile.Read("""
            Plan: [{ Decide: Status }]
            Specialists: { stock: { How: Choose stock } }
            Facts:
              Status: { By: stock, Options: { yes: In stock, no: Sold } }
              Paint:
                By: stock
                Fields: [Color]
                Options of Color: { blue: Ocean finish }
                Seen: { stock: "{Color}" }
            """);
        var model = new Model("""{"Status":"yes","Paint":{"Color":"red"}}""", """{"Status":"no","Paint":{"Color":"blue"}}""");
        using var services = Services().AddSingleton<IChatClient>(model).BuildServiceProvider();
        var turn = services.Open();

        // The first color is outside the catalog.
        await file.OpenAsync(turn);
        await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);

        // Both lists were in the instruction and schema. Only the corrected answer was used.
        var call = model.Calls.First();
        Assert.Contains("In stock", call.Messages[0].Text);
        Assert.Contains("Ocean finish", call.Messages[0].Text);
        var schema = Assert.IsType<ChatResponseFormatJson>(call.Options!.ResponseFormat).Schema!.Value.GetProperty("properties");
        Assert.Equal(2, schema.GetProperty("Status").GetProperty("enum").GetArrayLength());
        Assert.Equal("blue", schema.GetProperty("Paint").GetProperty("properties").GetProperty("Color").GetProperty("enum")[0].GetString());
        Assert.Contains("Paint.Color", model.Calls.Last().Messages.Last().Text);
        Assert.Equal("no", (await turn.GetAsync(new FactKey<string>("Status")))!.Value);
    }

    /// <summary>F7. A `FlowFile` fact can hold several options, and a condition holds when the option is among them, so one specialist can choose what the others gather.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task A_planner_selects_stock_and_finance_without_requesting_delivery()
    {
        // The planner may select more than one service.
        var file = FlowFile.Read("""
            Plan:
              - Decide: Helpers
              - Decide: StockInfo
                When: { Helpers: stock }
              - Decide: Loan
                When: { Helpers: finance }
              - Decide: Shipping
                When: { Helpers: delivery }
            Specialists: { planner: { How: Pick helpers }, warehouse: {}, bank: {}, courier: {} }
            Facts:
              Helpers:
                By: planner
                Several: yes
                Options: { stock: Inventory, finance: Credit, delivery: Shipping }
              StockInfo: { By: warehouse }
              Loan: { By: bank }
              Shipping: { By: courier }
            """);
        var model = new Model("""{"Helpers":["stock","finance"]}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .With("warehouse", d => d.PutAsync(new FactKey<string>("StockInfo"), "Two"))
            .With("bank", d => d.PutAsync(new FactKey<string>("Loan"), "Available"))
            .AddPerson("courier").BuildServiceProvider();
        var turn = services.Open();

        // Ask for inventory and credit only.
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);

        // The second choice counts. The courier never worked.
        Assert.True(result.Settled);
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("StockInfo")));
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("Loan")));
        Assert.Null(await turn.GetAsync(new FactKey<string>("Shipping")));
    }

    /// <summary>F8. One specialist of a `FlowFile` records all its facts in one answer. A fact marked as optional can be left out.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task One_review_can_include_a_note_or_leave_it_out()
    {
        // The supervisor gives a verdict and sometimes a correction.
        var file = FlowFile.Read("""
            Plan: [{ Decide: Decision }]
            Specialists: { manager: { How: Check offer }, sales: {} }
            Facts:
              Decision: { By: manager }
              Note: { By: manager, Optional: yes, Seen: { sales: "{value}" } }
            """);
        var model = new Model("""{"Decision":"revise","Note":"Add tax"}""", """{"Decision":"approve"}""");
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(model).AddSingleton<IAiJournal>(journal)
            .BuildServiceProvider();

        // Review two separate offers.
        foreach (var key in new[] { "first", "second" })
        {
            var turn = services.Open(key);
            await file.OpenAsync(turn);
            await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);
        }

        // Each offer took one model call. Only the first needed a note.
        Assert.Equal([2, 1], journal.Select(call => call.Decisions.Count));
        Assert.Equal("Add tax", (await services.Open().GetAsync(Sales.Note))!.Value);
        Assert.Null(await services.Open("second").GetAsync(Sales.Note));
    }

    /// <summary>F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void The_editor_reports_independent_mistakes_with_their_lines_and_rejects_circular_cards()
    {
        // A draft plan contains independent mistakes on several lines.
        const string draft = """
            Plan:
              - Decide: [Price, Tax]
                Retuns: 1
                When: { Kind: van }
              - Decide: Missing
            Specialists: { sales: {}, manager: {} }
            Facts:
              Price: { By: sales, Seen: { manager: "{value}" } }
              Tax: { By: manager }
              Kind: { From: buyer, Options: { car: Passenger } }
              Memo: { By: missing, Lives: attic }
              Orphan: {}
              Paint: { From: buyer, Seen: { sales: "{Shade}" } }
              Loop: { From: buyer, Seen: { manager: "{sales}", sales: "{manager}" } }
            """;

        // Read the entire file before asking the editor for changes.
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(draft));

        // Each diagnostic points to the word or row to edit.
        void Has(int line, string part) => Assert.Contains(error.Errors, e =>
            e.Line == line && e.Message.Contains(part, StringComparison.OrdinalIgnoreCase));
        Has(2, "separate rows");
        Has(3, "Did you mean 'Returns'");
        Has(4, "van");
        Has(5, "Missing");
        Has(11, "specialist");
        Has(11, "attic");
        Has(12, "source");
        Has(12, "Nobody sees");
        Has(13, "Shade");
        Has(14, "Circular");
        var parallel = Assert.Throws<FlowFileException>(() => FlowFile.Read("""
            Plan: [{ Decide: [Decision, Offer] }]
            Specialists: { reviewer: { How: Check the quote }, sales: {} }
            Facts:
              Decision: { By: reviewer }
              Correction: { By: reviewer, Optional: yes, Seen: { sales: "{value}" } }
              Offer: { By: sales }
            """));
        Assert.Contains(parallel.Errors, e => e.Line == 1 && e.Message.Contains("Correction"));
        var duplicate = Assert.Throws<FlowFileException>(() => FlowFile.Read("Plan: []\nPlan: []"));
        Assert.Contains(duplicate.Errors, e => e.Line == 2);
        Assert.Throws<FlowFileException>(() => FlowFile.Read("Plan:\n\t- Decide: Car"));
        Assert.Throws<FlowFileException>(() => FlowFile.Read("Plan: a: b"));
    }

    /// <summary>F10. The text of a `FlowFile` is an input of every AI decision made from it. Reading that text again with `Fact.BasedOn` renders the desk as the author saw it, after the file has changed.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task The_original_file_in_the_decision_restores_the_words_sales_saw()
    {
        // Two versions describe the same car with different words.
        const string text = """
            Plan: [{ Decide: Reply }]
            Specialists: { sales: { How: Make an offer } }
            Facts:
              Model: { Value: Van, Seen: { sales: "Offer {value}" } }
              Reply: { By: sales }
            """;
        var original = FlowFile.Read(text);
        var edited = FlowFile.Read(text.Replace("Offer {value}", "Recommend {value}"));
        var journal = new Journal();
        using var services = Services().AddSingleton<IChatClient>(new Model("Available"))
            .AddSingleton<IAiJournal>(journal).BuildServiceProvider();
        var turn = services.Open();

        // The editor changes the file after the offer was recorded.
        await original.OpenAsync(turn);
        await services.Runner().RunAsync(original.Plan, turn, ct: TestContext.Current.CancellationToken);
        await turn.Desk("editor").PutAsync(FlowFile.TextFact, edited.Text);
        var offer = await turn.GetAsync(Sales.Reply);

        // The old basis still gives the same cards as the journal.
        Assert.True(await turn.IsOutdatedAsync(offer!));
        Assert.Contains(offer!.BasedOn, f => f.Name == FlowFile.TextFact.Name && Equals(f.Value, text));
        var cards = edited.Projections.Render("sales", offer.BasedOn);
        Assert.Equal("Offer Van", Assert.Single(cards).Text);
        Assert.Equal(Assert.Single(journal).Cards, cards);
    }

    /// <summary>F11. The words of the format can be written in English or in Russian.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task The_Russian_dealership_plan_uses_the_same_runner()
    {
        // The tire shop writes its plan in Russian.
        using var stream = typeof(FileRequirements).Assembly.GetManifestResourceStream("FlowBatyr.Tests.Dealership.ru.yaml");
        using var reader = new StreamReader(stream!);
        var file = FlowFile.Read(await reader.ReadToEndAsync(TestContext.Current.CancellationToken), typeof(Showroom));
        var model = new Model("""{"Season":["winter"]}""", """{"Advice":{"Tires":"winter"}}""");
        using var services = Services().AddKeyedSingleton<IChatClient>("sales", model).BuildServiceProvider();
        var turn = services.Open();

        // Ask for the right tires.
        await file.OpenAsync(turn);
        var result = await services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);

        // The winter condition opened the mechanic's desk.
        Assert.True(result.Settled);
        Assert.Equal(2, model.Calls.Count);
        var advice = await turn.GetAsync(new FactKey<Dictionary<string, string>>("Advice"));
        Assert.Equal("winter", advice!.Value!["Tires"]);
    }

    /// <summary>F12. Two `FlowFile` plans with the same names of specialists and facts run at the same time without affecting each other.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task Concurrent_files_keep_their_own_models_instructions_and_cards()
    {
        // Two branches share a container and use identical desk and fact names.
        const string text = """
            Plan: [{ Decide: Reply }]
            Specialists: { sales: { How: Sell vans, Model: vans } }
            Facts:
              Offer: { Value: Today, Seen: { sales: "Vans {value}" } }
              Reply: { By: sales }
            """;
        var first = FlowFile.Read(text);
        var second = FlowFile.Read(text.Replace("vans", "cars").Replace("Vans", "Cars"));
        var started = Signal();
        var resume = Signal();
        var vans = new Model
        {
            Respond = async _ =>
            {
                started.TrySetResult();
                await resume.Task;
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Van"));
            }
        };
        var cars = new Model("Car");
        using var services = Services().AddKeyedSingleton<IChatClient>("vans", vans)
            .AddKeyedSingleton<IChatClient>("cars", cars).BuildServiceProvider();
        var west = services.Open("west");
        var east = services.Open("east");
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;

        // Hold the first call while the second branch completes its sale.
        await first.OpenAsync(west);
        await second.OpenAsync(east);
        var pending = flow.RunAsync(first.Plan, west, ct: ct);
        await Reached(started.Task);
        var other = flow.RunAsync(second.Plan, east, ct: ct);
        resume.SetResult();
        await Task.WhenAll(pending, other);

        // Both replies and both desks stayed local.
        Assert.Equal("Van", (await west.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("Car", (await east.GetAsync(Sales.Reply))!.Value);
        Assert.Equal("Sell vans", Assert.Single(vans.Calls).Messages[0].Text);
        Assert.Contains("Vans Today", vans.Calls[0].Messages[1].Text);
        Assert.Equal("Sell cars", Assert.Single(cars.Calls).Messages[0].Text);
        Assert.Contains("Cars Today", cars.Calls[0].Messages[1].Text);
    }
}
