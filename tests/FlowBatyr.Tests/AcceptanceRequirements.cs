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
        // Arrange
        using var services = Services().With(Reviewer, async desk =>
        {
            var draft = await desk.GetAsync<Answer>();
            await ReviewAsync(desk, draft!.Value!.Text == "Free delivery" ? "Check delivery" : null);
        }).BuildServiceProvider();
        var turn = services.Open();
        var editor = turn.Desk("editor");
        var plan = Review().Require<Verdict>(v => v.Approved);
        await editor.PutAsync(new Answer("Pickup"));
        Assert.True((await services.Runner().RunAsync(plan, turn, ct: TestToken)).Settled);

        // Act
        // A hand edit has no link to the correction, so only the reviewer should return.
        var edit = await editor.PutAsync(new Answer("Free delivery"));
        var result = await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.Rejected, result.State);
        Assert.False(result.Settled);
        var stop = Assert.Single(result.StoppedAt);
        Assert.Equal(nameof(Verdict), stop.Fact);
        Assert.Equal(Reviewer, stop.Who);
        Assert.Equal(FlowStepState.Decided, stop.State);
        Assert.Equal(edit.Id, (await turn.GetAsync<Answer>())!.Id);
        Assert.Equal(edit.Id, Assert.Single((await turn.GetAsync<Verdict>())!.BasedOn).Id);
        Assert.False((await turn.GetAsync<Verdict>())!.Value!.Approved);
    }

    /// <summary>R11. A step switched off by `CasePlan.When` is not checked by its `CasePlan.Require`. `ReturnsSpent` and `Waiting` win over `Rejected`.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.Require))]
    public async Task Disabled_checks_are_skipped_and_unfinished_work_takes_precedence_over_rejection()
    {
        // Arrange
        using var services = Services().AddPerson(Reviewer).BuildServiceProvider();
        var turn = services.Open();
        var desk = turn.Desk("reception");
        await desk.PutAsync(Topic, "closed");
        await desk.PutAsync(new Escalation(false));
        var plan = new CasePlan().Decide(Topic, "reception", _ => new Specialist(_ => Task.CompletedTask))
            .When<Escalation>(e => e.Needed).Require(Topic, value => value == "open");
        var flow = services.Runner();
        Assert.True((await flow.RunAsync(plan, turn, ct: TestToken)).Settled);

        // Act
        await desk.PutAsync(new Escalation(true));
        Assert.Equal(FlowState.Rejected, (await flow.RunAsync(plan, turn, ct: TestToken)).State);
        plan.Decide<Answer>(Writer).Decide<Verdict>(Reviewer).Require<Verdict>(v => v.Approved);
        var waiting = await flow.RunAsync(plan, turn, ct: TestToken);
        await ReviewAsync(turn.Desk(Reviewer), "Include tax");
        var exhausted = await flow.RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.Waiting, waiting.State);
        Assert.Equal(Reviewer, Assert.Single(waiting.StoppedAt).Who);
        Assert.Equal(FlowState.ReturnsSpent, exhausted.State);
        Assert.Equal(Writer, Assert.Single(exhausted.StoppedAt).Who);
    }

    /// <summary>S12. `AddAiSpecialist&lt;T&gt;` ignores a field that `T` does not have. A missing required field is an invalid answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_extra_field_does_not_cost_a_second_attempt()
    {
        // Arrange
        var model = new Model("""{"model":"Van","price":20,"correction_note":null}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Offer>(Writer).BuildServiceProvider();
        var plan = new CasePlan().Decide<Offer>(Writer);
        var turn = services.Open();

        // Act
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Single(model.Calls);
        Assert.Equal(new Offer("Van", 20), (await turn.GetAsync<Offer>())!.Value);
    }

    /// <summary>S12. `AddAiSpecialist&lt;T&gt;` ignores a field that `T` does not have. A missing required field is an invalid answer.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task A_misspelled_price_still_needs_correction()
    {
        // Arrange
        var model = new Model(
            """{"model":"Coupe","prcie":30}""",
            """{"model":"Coupe","price":30,"extra":"ready"}""");
        using var services = Services().AddSingleton<IChatClient>(model)
            .AddAiSpecialist<Offer>(Writer).BuildServiceProvider();
        var plan = new CasePlan().Decide<Offer>(Writer);
        var turn = services.Open();

        // Act
        await services.Runner().RunAsync(plan, turn, ct: TestToken);

        // Assert
        Assert.Equal(2, model.Calls.Count);
        Assert.Contains("price", model.Calls.Last().Messages.Last().Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new Offer("Coupe", 30), (await turn.GetAsync<Offer>())!.Value);
    }

    /// <summary>F13. Steps of one row in a `FlowFile` can each have their own conditions, so a specialist chooses which of the others gather at once.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task Only_selected_helpers_start_together_in_one_file_row()
    {
        // Arrange
        var file = FlowFile.Read(SelectedHelpers);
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

        // Act
        await file.OpenAsync(turn);
        var run = services.Runner().RunAsync(file.Plan, turn, ct: TestToken);
        await Reached(Task.WhenAll(warehouse.Task, bank.Task));
        release.SetResult();

        // Assert
        Assert.True((await run).Settled);
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("Inventory")));
        Assert.NotNull(await turn.GetAsync(new FactKey<string>("Payment")));
        Assert.Null(await turn.GetAsync(new FactKey<string>("Shipping")));
    }

    private const string SelectedHelpers = """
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
        """;

    /// <summary>F14. A `FlowFile` step can name the option its fact must have for the plan to settle.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public async Task The_file_requires_approval_before_a_review_can_settle()
    {
        // Arrange
        var file = FlowFile.Read(ApprovalPlan);
        using var services = Services().AddPerson("manager").BuildServiceProvider();
        var turn = services.Open();
        await file.OpenAsync(turn);
        var manager = turn.Desk("manager");
        var key = new FactKey<string>("Decision");

        // Act
        await manager.PutAsync(key, "revise");
        var rejected = await services.Runner().RunAsync(file.Plan, turn, ct: TestToken);
        await manager.PutAsync(key, "approve");
        var approved = await services.Runner().RunAsync(file.Plan, turn, ct: TestToken);

        // Assert
        Assert.Equal(FlowState.Rejected, rejected.State);
        Assert.Equal(key.Name, Assert.Single(rejected.StoppedAt).Fact);
        Assert.True(approved.Settled);
    }

    /// <summary>F14. A `FlowFile` step can name the option its fact must have for the plan to settle.</summary>
    [FactAttribute]
    [Requirement<FlowFile>(nameof(FlowFile.Read))]
    public void An_unknown_required_option_points_to_the_step()
    {
        // Arrange
        var typo = ApprovalPlan.Replace("Require: approve", "Require: approved");

        // Act
        var error = Assert.Throws<FlowFileException>(() => FlowFile.Read(typo));

        // Assert
        Assert.Contains(error.Errors, e => e.Line == 3 && e.Message.Contains("approved"));
    }

    private const string ApprovalPlan = """
        Plan:
          - Decide: Decision
            Require: approve
        Specialists: { manager: {} }
        Facts:
          Decision: { By: manager, Options: { approve: Ready, revise: Return } }
        """;
}
