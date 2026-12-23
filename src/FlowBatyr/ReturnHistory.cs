using FocusBatyr;

namespace FlowBatyr;

internal sealed class ReturnHistory(CasePlan plan, Scope scope)
{
    internal bool Refreshes(CasePlan.Step step, Fact input)
    {
        // An extra remark may come from any of the author's seats. A free refresh must not bypass the limit.
        var producer = plan.Steps.Find(s => s.Who == input.Author && s.Key.Name == input.Name)
            ?? plan.Steps.FindLast(s => s.Who == input.Author);
        return producer is null || producer.Row < step.Row;
    }

    internal async Task<int> SpentAsync(CasePlan.Step step, Fact decision)
    {
        var spent = 0;
        while (await PreviousAsync(step, decision) is { } previous)
        {
            if (HasNewInput(step, decision, previous))
            {
                break;
            }

            spent++;
            decision = previous;
        }

        return spent;
    }

    private bool HasNewInput(CasePlan.Step step, Fact decision, Fact previous)
    {
        foreach (var input in decision.BasedOn)
        {
            if (input.Id == Guid.Empty || !Refreshes(step, input))
            {
                continue;
            }

            if (!previous.BasedOn.Any(old => old.Id == input.Id))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<Fact?> PreviousAsync(CasePlan.Step step, Fact decision)
    {
        // Desk order is not revision order. A newer draft may already cite an older correction.
        Fact? previous = null;
        foreach (var input in decision.BasedOn)
        {
            if (input.Id == Guid.Empty || input.Author == decision.Author || Refreshes(step, input))
            {
                continue;
            }

            if (previous?.BasedOn.Any(old => old.Id == input.Id) == true)
            {
                continue;
            }

            var feedback = await scope.FindAsync(input.Id);
            var draft = feedback?.BasedOn.LastOrDefault(f => f.Name == decision.Name && f.Id != Guid.Empty);
            if (draft is not null && draft.Id != previous?.Id)
            {
                previous = await scope.FindAsync(draft.Id);
            }
        }

        return previous;
    }
}
