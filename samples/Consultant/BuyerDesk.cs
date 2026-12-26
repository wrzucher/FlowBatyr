internal sealed record Question(string Text);

internal sealed record PublishedReply(Guid Id, string Text);

// A session-bound HTTP adapter. The buyer cannot choose a seller command or inspect the work desk.
internal sealed class BuyerDesk(Showroom showroom, Guid session)
{
    internal Task<IResult> AskAsync(string text) =>
        string.IsNullOrWhiteSpace(text)
            ? Task.FromResult(Results.BadRequest("A question is required."))
            : showroom.RequestAsync(new Command(session, "ask", null, text));

    internal Task<IResult> RepliesAsync(Guid? after = null) =>
        showroom.RequestAsync(new Command(session, "replies", after, null));
}
