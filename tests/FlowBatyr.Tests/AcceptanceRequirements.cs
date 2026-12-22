using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class AcceptanceRequirements
{
    /// <summary>R10. `CasePlan.Require` names the value a decision must have for the plan to settle. When nothing is left to do and the value is different, `Flow.RunAsync` returns `Rejected` with that step in `FlowResult.StoppedAt`, even if the rejected answer was written or edited outside the plan.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Require))]
    public async Task The_supervisor_can_reject_a_hand_edited_offer_without_rewriting_it()
    {
        // A person supplies a draft without taking the correction slot.
        using var services = Services().With(Reviewer, async desk =>
        {
            var draft = await desk.GetAsync<Answer>();
            await ReviewAsync(desk, draft!.Value!.Text == "Free delivery" ? "Check delivery" : null);
        }).BuildServiceProvider();
        var turn = services.Open();
        var editor = turn.Desk("editor");
        var plan = Review().Require<Verdict>(v => v.Approved);
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;
        await editor.PutAsync(new Answer("Pickup"));
        Assert.True((await flow.RunAsync(plan, turn, ct: ct)).Settled);

        // The edit needs a fresh review even though the old verdict approved it.
        var edit = await editor.PutAsync(new Answer("Free delivery"));
        var result = await flow.RunAsync(plan, turn, ct: ct);

        // A current refusal blocks sending and leaves the person's draft alone.
        Assert.Equal(FlowState.Rejected, result.State);
        Assert.False(result.Settled);
        var stop = Assert.Single(result.StoppedAt);
        Assert.Equal((nameof(Verdict), Reviewer, FlowStepState.Decided), (stop.Fact, stop.Who, stop.State));
        Assert.Equal(edit.Id, (await turn.GetAsync<Answer>())!.Id);
        Assert.Equal(edit.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
        Assert.False((await turn.GetAsync<Verdict>())!.Value!.Approved);
    }

    /// <summary>R11. A step switched off by `CasePlan.When` is not checked by its `CasePlan.Require`. `ReturnsSpent` and `Waiting` win over `Rejected`.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Require))]
    public async Task Disabled_checks_are_skipped_and_unfinished_work_takes_precedence_over_rejection()
    {
        // The dealer suspended the topic check while a person reviews the offer.
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var desk = turn.Desk("reception");
        await desk.PutAsync(Topic, "closed");
        await desk.PutAsync(new Escalation(false));
        var plan = new CasePlan().Decide(Topic, "reception", _ => new Specialist(_ => Task.CompletedTask))
            .When<Escalation>(e => e.Needed).Require(Topic, value => value == "open");
        var flow = services.Runner();
        var ct = TestContext.Current.CancellationToken;
        Assert.True((await flow.RunAsync(plan, turn, ct: ct)).Settled);

        // Enable the failing check and ask for review without granting any revisions.
        await desk.PutAsync(new Escalation(true));
        Assert.Equal(FlowState.Rejected, (await flow.RunAsync(plan, turn, ct: ct)).State);
        plan.Decide<Answer>(Writer).Decide<Verdict>(Reviewer).Require<Verdict>(v => v.Approved);
        var waiting = await flow.RunAsync(plan, turn, ct: ct);
        await ReviewAsync(turn.Desk(Reviewer), "Include tax");
        var exhausted = await flow.RunAsync(plan, turn, ct: ct);

        // The next action belongs to the reviewer first and then the writer.
        Assert.Equal(FlowState.Waiting, waiting.State);
        Assert.Equal(Reviewer, Assert.Single(waiting.StoppedAt).Who);
        Assert.Equal(FlowState.ReturnsSpent, exhausted.State);
        Assert.Equal(Writer, Assert.Single(exhausted.StoppedAt).Who);
    }

    /// <summary>S12. `AddAiSpecialist&lt;T&gt;` ignores a field that `T` does not have. A missing required field is an invalid answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_extra_note_is_ignored_but_a_missing_offer_price_needs_correction()
    {
        // One model adds a note. Another also misspells the price.
        var model = new Model(
            """{"model":"Van","price":20,"correction_note":null}""",
            """{"model":"Coupe","prcie":30}""",
            """{"model":"Coupe","price":30,"extra":"ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Offer>(Writer).BuildServiceProvider();
        var plan = new CasePlan().Decide<Offer>(Writer);
        var first = services.Open();
        var second = services.Open("second");
        var ct = TestContext.Current.CancellationToken;

        // Ask for both offers.
        await services.Runner().RunAsync(plan, first, ct: ct);
        Assert.Single(model.Calls);
        await services.Runner().RunAsync(plan, second, ct: ct);

        // Only the missing price required another call.
        Assert.Equal(3, model.Calls.Count);
        Assert.Contains("price", model.Calls.Last().Messages.Last().Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new Offer("Van", 20), (await first.GetAsync<Offer>())!.Value);
        Assert.Equal(new Offer("Coupe", 30), (await second.GetAsync<Offer>())!.Value);
    }

    /// <summary>F13. Steps of one row in a `FlowFile` can each have their own conditions, so a specialist chooses which of the others gather at once.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task Only_selected_helpers_start_together_in_one_file_row()
    {
        // The planner asks for stock and finance. Delivery has its own condition.
        var file = FlowFile.Read("""
            Plan:
              - At once:
                  - Decide: Inventory
                    When: { Needs: stock }
                  - Decide: Payment
                    When: { Needs: finance }
                  - Decide: Shipping
                    When: { Needs: delivery }
            Specialists: { warehouse: {}, bank: {}, courier: {} }
            Facts:
              Needs:
                Value: [stock, finance]
                Several: yes
                Options: { stock: Inventory, finance: Credit, delivery: Transport }
              Inventory: { By: warehouse }
              Payment: { By: bank }
              Shipping: { By: courier }
            """);
        var warehouse = Signal();
        var bank = Signal();
        var release = Signal();
        using var services = Services().With("warehouse", async desk =>
        {
            warehouse.SetResult();
            await release.Task;
            await desk.PutAsync(new FactKey<string>("Inventory"), "Two");
        }).With("bank", async desk =>
        {
            bank.SetResult();
            await release.Task;
            await desk.PutAsync(new FactKey<string>("Payment"), "Ready");
        }).AddPerson("courier").BuildServiceProvider();
        var turn = services.Open();

        // Both selected helpers must be at work before either finishes.
        await file.OpenAsync(turn);
        var run = services.Runner().RunAsync(file.Plan, turn, ct: TestContext.Current.CancellationToken);
        await Reached(Task.WhenAll(warehouse.Task, bank.Task));
        release.SetResult();

        // The courier would have left the row waiting.
        Assert.True((await run).Settled);
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("Inventory")));
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("Payment")));
        Assert.Null(await turn.GetAsync(new FactKey<string>("Shipping")));
    }

    /// <summary>F14. A `FlowFile` step can name the option its fact must have for the plan to settle.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task The_file_requires_approval_before_a_review_can_settle()
    {
        // The manager must explicitly approve the offer.
        const string text = """
            Plan:
              - Decide: Decision
                Require: approve
            Specialists: { manager: {} }
            Facts:
              Decision: { By: manager, Options: { approve: Ready, revise: Return } }
            """;
        var file = FlowFile.Read(text);
        using var services = Services().AddPerson("manager").BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);
        var manager = turn.Desk("manager");
        var key = new FactKey<string>("Decision");
        var ct = TestContext.Current.CancellationToken;

        // A recorded refusal is current. Later the manager approves.
        await manager.PutAsync(key, "revise");
        var rejected = await services.Runner().RunAsync(file.Plan, turn, ct: ct);
        await manager.PutAsync(key, "approve");
        var approved = await services.Runner().RunAsync(file.Plan, turn, ct: ct);

        // The file checks the actual named option and diagnoses a misspelling.
        Assert.Equal(FlowState.Rejected, rejected.State);
        Assert.Equal(key.Name, Assert.Single(rejected.StoppedAt).Fact);
        Assert.True(approved.Settled);
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(text.Replace("Require: approve", "Require: approved")));
        Assert.Contains(error.Errors, e => e.Line == 3 && e.Message.Contains("approved"));
    }
}
