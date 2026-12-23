# FlowBatyr

Djay this Flow, Batyr!

## Read this first

**[main-vision.md](main-vision.md)**: why this library exists and what it should become. Written by the product owner, by hand, in Russian. When the code or another document disagrees with it, ask the owner.

## A desk for decisions

A buyer asks about monthly payments. Stock and finance check together. A consultant drafts a reply. A supervisor can send it back once. If the buyer changes the question, the affected desks start again.

[FocusBatyr](https://github.com/wrzucher/FocusBatyr) remembers who decided what and which inputs they saw. FlowBatyr seats a specialist when a decision is missing or outdated. Code, a model and a person can take the same seat.

![The consultant desk after one return](docs/consultant.jpg)

**Try the [consultant](samples/Consultant)** with .NET 10. Run `dotnet run` in `samples/Consultant`. Open the local address printed by the host. No key is needed. Ask the prepared question. Watch for the missing price. Add Friday pickup while someone is working. Change or withdraw the warehouse price below Inventory. Watch the quote and monthly estimate refresh. Select a card to inspect its inputs. Remove the price by hand to see a refusal.

One local conversation is shared across tabs. Sending adds the approved text to that conversation. **New conversation** reloads [consultant.yaml](samples/Consultant/consultant.yaml). For a real model, supply `AI__Endpoint`, `AI__Model` and `AI__Key` through local configuration. The provider must support OpenAI chat and structured replies. It receives the visible cards and instructions.

## Check a draft

Register an `IChatClient` and use a fresh Focus scope for each case. Here the application supplies the draft.

```csharp
services.AddFocusBatyr(typeof(Draft).Assembly).AddFlowBatyr()
    .AddAiSpecialist<Verdict>("supervisor", "Approve only if the draft gives a price.");

var plan = new CasePlan()
    .Decide<Verdict>("supervisor")
    .Require<Verdict>(v => v.Approved);

await turn.Desk("seller").PutAsync(new Draft("The wagon costs $24,000."));
var result = await flow.RunAsync(plan, turn);

[SeenBy("supervisor")]
public sealed record Draft(string Text);
public sealed record Verdict(bool Approved);
```

`When` selects work. `Require` checks the result. A current refusal here gives `Rejected`. A missing human decision gives `Waiting`. Use `AtOnce` for independent work and `Returns(1)` on a draft to allow one revision. A further return gives `ReturnsSpent`.

## The same check in a file

```yaml
Plan:
  - Decide: Verdict
    Require: approve
Specialists:
  supervisor: { How: Approve only if the draft gives a price. }
Facts:
  Draft:
    From: seller
    Seen: { supervisor: "{value}" }
  Verdict:
    By: supervisor
    Options: { approve: Ready, revise: Missing price }
```

```csharp
var file = FlowFile.Read(yaml);
await file.OpenAsync(turn);
await turn.Desk("seller").PutAsync(new FactKey<string>("Draft"), text);
var result = await flow.RunAsync(file.Plan, turn);
```

The file supplies its own model specialists. [Plan files](docs/plan-files.md) also support named code and human seats.

## Let a person decide

In the typed example replace `AddAiSpecialist` with `AddPerson("supervisor")`. Show the draft and keep its ID. On submission, take it again at the reviewer's desk. Ask for another review if the ID changed.

```csharp
var desk = turn.Desk("supervisor");
var draft = await desk.GetAsync<Draft>();
if (draft?.Id != displayedId) return;
await desk.PutAsync(new Verdict(approved));
var result = await flow.RunAsync(plan, turn);
```

## Keep a desk live

Let the application watch the inputs it owns. Here the buyer writes Question and the warehouse writes Price. A fresh desk receives their current values first.

```csharp
var watcher = turn.Desk("watcher", typeof(Question), typeof(Price));
await foreach (var _ in watcher.ChangesAsync(ct))
{
    await flow.RunAsync(plan, turn, progress, ct);
}
```

Watch only outside inputs and expect an extra pass if the run already handled a change. The stream reports a withdrawal only for a card it has already shown.

Each run replaces the previous one on that scope. Compare `step.Run` with the current `FlowRun` fact ID to ignore late progress. The sample also checks `IsOutdatedAsync` when it displays a card.

## Inspect a model call

Register an `IAiJournal` before building the service provider. Each attempt reaches `RecordAsync`, including failures. Inspect `call.Cards`, `call.Messages`, `call.Options.ResponseFormat`, `call.Answer`, `call.Problem` and `call.Decisions`. Protect this data like the conversation itself. A journal failure reaches the caller.

## Limits of the promise

- Run replacement works within one process on a shared Focus scope. The latest marker saved there wins. Specialists must await their work. Cancellation cannot recall a save already in progress. An older save can land last. If its recorded question changed, the answer is outdated. To exclude late saves, cancel and await the previous call before starting the next one.
- Reserve the name `FlowRun` for Flow. Do not declare it on a shared floor or expose it to specialists.
- Return counts survive a new call only when a correction cites the draft it returned. A new call can ask a waiting specialist again.
- Work can continue while inputs keep changing. Specialists must finish and avoid triggering endless outside writes.
- Give dependent steps different authors. Focus ignores an author's own writes.
- Keep the verdict separate from the correction. Only the correction should send the draft back. Focus saves each fact separately.
- Switching a step off leaves its earlier facts in place.
- Flow sends nothing. The application must check that the current approval cites the exact draft ID in `BasedOn` and send that version.

[API](docs/api/index.md) · [Requirements](docs/requirements.md)
