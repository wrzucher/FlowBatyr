# FlowBatyr

Djay this Flow, Batyr!

## Read this first

**[main-vision.md](main-vision.md)**: why this library exists and what it should become. Written by the product owner, by hand, in Russian. When the code or another document disagrees with it, ask the owner.

## Status

FlowBatyr runs ordered decisions at [FocusBatyr](https://github.com/wrzucher/FocusBatyr) desks. Independent specialists can work at once. A live plan refreshes decisions as inputs change. It supports conditions, bounded returns, waiting for a person, progress reports and role-specific cards. See the [current API](docs/api/index.md) and the [full requirements](docs/requirements.md).

## Model specialists

FlowBatyr.Ai uses the application's `IChatClient`. Register the client under the model name, or omit the name to use the default client.

```csharp
services.AddAiSpecialist<Review>("supervisor", model: "sales");
var plan = new CasePlan()
    .Decide<Verdict>("supervisor")
    .Require<Verdict>(verdict => verdict.Approved);

[Description("Check the offer against available stock.")]
public sealed record Review(
    [property: Put] Verdict Verdict,
    [property: Put(typeof(Notes), nameof(Notes.Correction))] string? Correction);

public sealed record Verdict(bool Approved);

public static class Notes
{
    public static readonly FactKey<string> Correction = new();
}
```

The supervisor reads the cards on the Focus desk. A current refusal ends the run with `Rejected` if no more work is due. Before sending an offer, check that the verdict cites that exact version. A null correction leaves the previous note alone. Extra model fields are ignored. Missing required fields cause a correction. Flow checks the whole reply before writing any facts. Focus saves each fact separately.

Register an `IAiJournal` to receive each attempt, including rejected and canceled calls. Journal failures reach the caller. Already saved decisions stay in Focus.

## Plan files

[FlowBatyr.Files](docs/plan-files.md) reads YAML plans with English or Russian keywords. A file can assign work to code, people and models and give each specialist different words for the same fact.
