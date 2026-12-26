using ControlBatyr.Requirements;
using FlowBatyr.Ai;
using FlowBatyr.Files;
using FocusBatyr;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static FlowBatyr.Tests.Dealership;

namespace FlowBatyr.Tests;

public sealed class NestedFileRequirements
{
    private static readonly FactKey<string> Brief = new("Brief");
    private static readonly FactKey<string> Response = new("Response");

    private const string Office = """
        Specialists: { memory: {}, consultation: {} }
        Facts: { Response: { By: consultation } }
        Plan:
          - Call: memory
          - Lead: consultation
            Answer: Response
        """;

    private const string Memory = """
        Floors: { turn: Turn }
        Specialists: { summarize: {} }
        Facts: { Brief: { By: summarize, Lives: turn } }
        Plan: [{ Call: summarize }]
        """;

    private const string Consultation = """
        Specialists: { seller: { How: Propose a car for this buyer. } }
        Facts:
          Brief: { From: memory, Seen: { seller: "Buyer needs {value}" } }
          Response: { By: seller }
        Plan: [{ Lead: seller, Answer: Response }]
        """;

    /// <summary>P11. `CasePlan.WithFlow` returns a copy in which a named role runs a child plan at its own scope. The original plan stays unchanged, and later edits of either plan do not reach the copy. A role already bound to a model or a flow is rejected.</summary>
    [FactAttribute]
    [Requirement<CasePlan>(nameof(CasePlan.WithFlow))]
    public async Task Three_files_share_one_brief_and_keep_the_admitted_answer_local()
    {
        // Arrange
        var model = new Model("""{"Response":"Try a wagon"}""");
        using var services = Services().AddFlowBatyrAi().AddSingleton<IChatClient>(model)
            .With("summarize", desk => desk.PutAsync(Brief, "five seats")).BuildServiceProvider();
        var turn = services.Open();
        var plan = await PrepareAsync(turn);

        // Act
        var result = await services.Runner().RunAsync(turn, plan, TestToken);

        // Assert
        Assert.True(result.Settled);
        var call = Assert.Single(model.Calls);
        Assert.Contains("Buyer needs five seats", call.Messages.Last().Text);
        var brief = Assert.IsType<Fact<string>>(await turn.GetAsync(Brief));
        var answer = Assert.IsType<Fact<string>>(result.Answer);
        Assert.Same(await turn.Open(new OfficeFloor("sales")).GetAsync(Response), answer);
        Assert.Contains(brief.Ref, answer.BasedOn);
        Assert.Null(await turn.GetAsync(Response));
    }

    /// <summary>P17. Before any desk opens, `Flow.RunAsync` checks the roles of the whole tree. It rejects reused child scopes, unused bindings, flows used as reviewers and child leads with a different answer key or type.</summary>
    [FactAttribute]
    [Requirement<Flow>(nameof(Flow.RunAsync))]
    public async Task An_unconfigured_model_in_a_child_prevents_even_the_first_sibling_call()
    {
        // Arrange
        using var services = Services().WithJournal(out var journal)
            .With("summarize", desk => desk.PutAsync(Brief, "five seats")).BuildServiceProvider();
        var turn = services.Open();
        var plan = await PrepareAsync(turn);

        // Act
        var error = await Record.ExceptionAsync(() => services.Runner().RunAsync(turn, plan, TestToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("seller", error.Message);
        Assert.Empty(journal.Starts);
        Assert.Null(await turn.GetAsync(Brief));
    }

    private static async Task<CasePlan> PrepareAsync(Scope turn)
    {
        var memoryScope = turn.Open(new OfficeFloor("memory"));
        var salesScope = turn.Open(new OfficeFloor("sales"));
        var office = Flow.Build(FlowFile.Read(Office));
        var memory = Flow.Build(FlowFile.Read(Memory), typeof(Turn));
        var consultation = Flow.Build(FlowFile.Read(Consultation));
        await office.OpenAsync(turn);
        await memory.OpenAsync(memoryScope);
        await consultation.OpenAsync(salesScope);
        return office.Plan
            .WithFlow("memory", memoryScope, memory.Plan)
            .WithFlow("consultation", salesScope, consultation.Plan);
    }

    private sealed record OfficeFloor(string Key) : IFloor<Turn>;
}
