using FocusBatyr;

namespace FlowBatyr;

internal sealed class ReturnHistory(CasePlan plan, Scope scope)
{
    internal bool Refreshes(CasePlan.Step step, Fact input)
    {
        // A reviewer can write both the planned verdict and an additional remark.
        var producer = plan.Steps.FindIndex(s => s.Who == input.Author && s.Key.Name == input.Name);
        if (producer < 0) producer = plan.Steps.FindIndex(s => s.Who == input.Author);
        return producer < plan.Steps.IndexOf(step);
    }

    internal async Task<int> SpentAsync(CasePlan.Step step, Fact decision)
    {
        var spent = 0;
        while (await PreviousAsync(step, decision) is { } previous)
        {
            if (decision.BasedOn.Any(input => input.Id != Guid.Empty && Refreshes(step, input)
                && !previous.BasedOn.Any(old => old.Id == input.Id)))
                break;

            spent++;
            decision = previous;
        }

        return spent;
    }

    private async Task<Fact?> PreviousAsync(CasePlan.Step step, Fact decision)
    {
        // Desk order is not revision order. A newer draft may already cite an older correction.
        Fact? previous = null;
        foreach (var input in decision.BasedOn)
        {
            if (input.Id == Guid.Empty || input.Author == decision.Author || Refreshes(step, input)) continue;
            if (previous?.BasedOn.Any(old => old.Id == input.Id) == true) continue;

            var feedback = await scope.FindAsync(input.Id);
            var draft = feedback?.BasedOn.LastOrDefault(f => f.Name == decision.Name && f.Id != Guid.Empty);
            if (draft is not null && draft.Id != previous?.Id)
                previous = await scope.FindAsync(draft.Id);
        }

        return previous;
    }
}
