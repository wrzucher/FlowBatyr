using System.Collections.Immutable;
using FocusBatyr;

namespace FlowBatyr;

/// <summary>The position of one plan within a run. It names the next roles and never waits for them.</summary>
internal sealed class Branch(
    CasePlan plan,
    Scope scope,
    ImmutableList<string> path,
    Seat? parent,
    CancellationToken ct)
{
    private Stage stage = Stage.Groups;
    private Outcome[] arrived = [];
    private int waiting;
    private int group;
    private int attempt = 1;
    private Fact? draft;

    private enum Stage
    {
        Groups,
        Draft,
        Review
    }

    internal CasePlan Plan => plan;

    internal Scope Scope => scope;

    internal ImmutableList<string> Path => path;

    /// <summary>The place in the parent plan that waits for this branch.</summary>
    internal Seat? Parent => parent;

    internal Outcome? Result
    {
        get; private set;
    }

    private bool Canceled => ct.IsCancellationRequested || scope.Token.IsCancellationRequested;

    /// <summary>Moves past the arrived outcomes. An empty list means that the branch has its result.</summary>
    internal IReadOnlyList<Seat> Advance()
    {
        var roles = Next();
        arrived = new Outcome[roles.Count];
        waiting = roles.Count;
        return roles.Select((who, index) => new Seat(this, index, who)).ToArray();
    }

    /// <summary>Keeps one outcome and reports whether the whole group has arrived.</summary>
    internal bool Accept(Seat seat, Outcome outcome)
    {
        arrived[seat.Index] = outcome;
        waiting--;
        return waiting == 0;
    }

    private IReadOnlyList<string> Next()
    {
        if (FindStop() is { } stop)
        {
            return End(stop.State, stoppedAt: stop.StoppedAt);
        }

        if (Canceled)
        {
            return End(FlowState.Canceled);
        }

        return stage switch
        {
            Stage.Groups => NextGroup(),
            Stage.Draft => TakeDraft(plan.Final!, arrived[0]),
            _ => TakeReview(plan.Final!, arrived[0].Call!)
        };
    }

    // Cancellation outranks failure, and a call with a desk explains it best.
    private Outcome? FindStop()
    {
        var stops = arrived.Where(outcome => outcome.State != FlowState.Settled).ToArray();
        return stops.FirstOrDefault(outcome => outcome.State == FlowState.Canceled && outcome.StoppedAt is not null)
            ?? stops.FirstOrDefault(outcome => outcome.State == FlowState.Canceled)
            ?? stops.FirstOrDefault(outcome => outcome.State == FlowState.Failed)
            ?? stops.FirstOrDefault();
    }

    private IReadOnlyList<string> NextGroup()
    {
        if (group < plan.Groups.Count)
        {
            return plan.Groups[group++];
        }

        return plan.Final is { } lead ? AskLead(lead) : End(FlowState.Settled);
    }

    private IReadOnlyList<string> AskLead(CasePlan.LeadCall lead)
    {
        stage = Stage.Draft;
        return [lead.Who];
    }

    private IReadOnlyList<string> TakeDraft(CasePlan.LeadCall lead, Outcome author)
    {
        draft = author.Call is { } call ? lead.Answer(call) : author.Answer;
        if (draft is null)
        {
            return End(FlowState.NoAnswer, stoppedAt: author.Call);
        }

        if (lead.Reviewer is not { } reviewer)
        {
            return End(FlowState.Settled, draft);
        }

        stage = Stage.Review;
        return [reviewer];
    }

    private IReadOnlyList<string> TakeReview(CasePlan.LeadCall lead, Call reviewer)
    {
        var review = reviewer.ReviewOf(draft!);
        if (review is null)
        {
            return End(FlowState.Unverified, stoppedAt: reviewer);
        }

        if (review.Approved)
        {
            return End(FlowState.Settled, draft);
        }

        if (attempt == lead.Attempts)
        {
            return End(FlowState.Rejected, stoppedAt: reviewer);
        }

        attempt++;
        return AskLead(lead);
    }

    private IReadOnlyList<string> End(FlowState state, Fact? answer = null, Call? stoppedAt = null)
    {
        Result = Canceled
            ? new Outcome(FlowState.Canceled, null, stoppedAt?.State == CallState.Canceled ? stoppedAt : null)
            : new Outcome(state, answer, stoppedAt);
        return [];
    }
}

/// <summary>One role that a branch waits for, at its place in the current group.</summary>
internal sealed record Seat(Branch Branch, int Index, string Who);

/// <summary>What came back to a seat. The call is null when a child plan filled the seat.</summary>
internal sealed record Outcome(FlowState State, Fact? Answer, Call? StoppedAt, Call? Call = null)
{
    internal static Outcome Of(Call call) => call.State switch
    {
        CallState.Completed => new Outcome(FlowState.Settled, null, null, call),
        CallState.Failed => new Outcome(FlowState.Failed, null, call, call),
        _ => new Outcome(FlowState.Canceled, null, call.Desk == Guid.Empty ? null : call, call)
    };
}
