using FocusBatyr;

namespace FlowBatyr;

internal sealed class Run(Flow flow, Scope turn, CasePlan plan, CancellationToken ct)
{
    private readonly Guid id = Guid.NewGuid();

    private bool Canceled => ct.IsCancellationRequested || turn.Token.IsCancellationRequested;

    internal async Task<FlowResult> ExecuteAsync()
    {
        foreach (var group in plan.Groups)
        {
            if (Canceled)
            {
                return Finish(FlowState.Canceled);
            }

            var calls = await GroupAsync(group);
            var stopped = calls.FirstOrDefault(call => call.State == CallState.Canceled && call.Desk != Guid.Empty)
                ?? calls.FirstOrDefault(call => call.State == CallState.Failed);
            if (stopped is not null)
            {
                return Stop(stopped);
            }
        }

        return plan.Final is { } lead ? await LeadAsync(lead) : Finish(FlowState.Settled);
    }

    private async Task<Call[]> GroupAsync(IReadOnlyList<string> group)
    {
        if (group.Count == 1)
        {
            return [await InvokeAsync(group[0])];
        }

        // A synchronous specialist cannot keep its peers from starting.
        return await Task.WhenAll(group.Select(who => Task.Run(() => InvokeAsync(who))));
    }

    private async Task<FlowResult> LeadAsync(CasePlan.LeadCall lead)
    {
        var result = await AttemptAsync(lead);
        for (var attempt = 1; attempt < lead.Attempts && result.State == FlowState.Rejected; attempt++)
        {
            result = await AttemptAsync(lead);
        }

        return result;
    }

    private async Task<FlowResult> AttemptAsync(CasePlan.LeadCall lead)
    {
        if (Canceled)
        {
            return Finish(FlowState.Canceled);
        }

        var author = await InvokeAsync(lead.Who);
        if (author.State != CallState.Completed)
        {
            return Stop(author);
        }

        if (Canceled)
        {
            return Finish(FlowState.Canceled);
        }

        var draft = lead.Answer(author);
        if (draft is null)
        {
            return Finish(FlowState.NoAnswer, stoppedAt: author);
        }

        return lead.Reviewer is { } reviewer
            ? await ReviewAsync(reviewer, draft)
            : Finish(FlowState.Settled, draft);
    }

    private async Task<FlowResult> ReviewAsync(string who, Fact draft)
    {
        var reviewer = await InvokeAsync(who);
        if (reviewer.State != CallState.Completed)
        {
            return Stop(reviewer);
        }

        return reviewer.ReviewOf(draft) switch
        {
            null => Finish(FlowState.Unverified, stoppedAt: reviewer),
            { Approved: true } => Finish(FlowState.Settled, draft),
            _ => Finish(FlowState.Rejected, stoppedAt: reviewer)
        };
    }

    private Task<Call> InvokeAsync(string who) => flow.InvokeAsync(turn, plan, who, id, ct);

    private FlowResult Stop(Call call) =>
        Finish(
            call.State == CallState.Canceled ? FlowState.Canceled : FlowState.Failed,
            stoppedAt: call.Desk == Guid.Empty ? null : call);

    private FlowResult Finish(FlowState state, Fact? answer = null, Call? stoppedAt = null) =>
        Canceled
            ? new FlowResult(id, FlowState.Canceled, null, stoppedAt?.State == CallState.Canceled ? stoppedAt : null)
            : new FlowResult(id, state, answer, stoppedAt);
}
