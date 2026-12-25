using FocusBatyr;

namespace FlowBatyr;

internal sealed class Run(Flow flow, Scope turn, CasePlan plan, CancellationToken ct)
{
    private readonly List<Call> calls = [];

    private bool Canceled => ct.IsCancellationRequested || turn.Token.IsCancellationRequested;

    internal async Task<FlowResult> ExecuteAsync()
    {
        foreach (var group in plan.Groups)
        {
            if (Canceled)
            {
                return Finish(FlowState.Canceled);
            }

            var results = await GroupAsync(group);
            calls.AddRange(results);
            if (results.Any(call => call.State != CallState.Completed))
            {
                return Finish(results.Any(call => call.State == CallState.Canceled)
                    ? FlowState.Canceled
                    : FlowState.Failed);
            }
        }

        return plan.Final is { } lead ? await LeadAsync(lead) : Finish(FlowState.Settled);
    }

    private async Task<Call[]> GroupAsync(IReadOnlyList<string> group)
    {
        if (group.Count == 1)
        {
            return [await flow.CallAsync(turn, plan, group[0], ct)];
        }

        // A synchronous specialist cannot keep its peers from starting.
        return await Task.WhenAll(group.Select(who => Task.Run(() => flow.CallAsync(turn, plan, who, ct))));
    }

    private async Task<FlowResult> LeadAsync(CasePlan.LeadCall lead)
    {
        for (var attempt = 0; attempt < lead.Attempts && !Canceled; attempt++)
        {
            var author = await InvokeAsync(lead.Who);
            if (author.State != CallState.Completed || Canceled)
            {
                return Stop(author);
            }

            var draft = lead.Answer(author);
            if (draft is null)
            {
                return Finish(FlowState.NoAnswer);
            }

            if (lead.Reviewer is null)
            {
                return Finish(FlowState.Settled, draft);
            }

            var reviewer = await InvokeAsync(lead.Reviewer);
            if (reviewer.State != CallState.Completed)
            {
                return Stop(reviewer);
            }

            var review = reviewer.ReviewOf(draft);
            if (review is null)
            {
                return Finish(FlowState.Unverified);
            }

            if (review.Approved)
            {
                return Finish(FlowState.Settled, draft);
            }
        }

        return Finish(FlowState.Rejected);
    }

    private async Task<Call> InvokeAsync(string who)
    {
        var call = await flow.CallAsync(turn, plan, who, ct);
        calls.Add(call);
        return call;
    }

    private FlowResult Stop(Call call) =>
        Finish(call.State == CallState.Canceled ? FlowState.Canceled : FlowState.Failed);

    private FlowResult Finish(FlowState state, Fact? answer = null) =>
        Canceled
            ? new FlowResult(FlowState.Canceled, calls.AsReadOnly(), null)
            : new FlowResult(state, calls.AsReadOnly(), answer);
}
