# Running a plan file

[Runnable example](../samples/Consultant/consultant.yaml) · [Typed fields example](../tests/FlowBatyr.Tests/Dealership.yaml)

The plan lists the specialists to call. Facts describe the material on each desk. The host supplies the model clients, programmatic specialists and one fresh Focus scope per turn.

```yaml
Plan:
  - Together: [warehouse, finance]
  - Lead: sales
    Answer: Reply
    Reviewer: manager
    Attempts: 2

Specialists:
  warehouse: {}
  finance: {}
  sales: { How: Answer the buyer using the available facts. }
  manager: { How: Check the draft against the inventory and terms. }

Facts:
  Question:
    From: buyer
    Seen: { everyone: "Buyer asked: {value}" }
  Inventory:
    By: warehouse
    Seen: { sales: "In stock: {value}", manager: "Verify against {sales}" }
  Payment:
    By: finance
    Seen: { sales: "Terms: {value}", manager: "{sales}" }
  Reply:
    By: sales
    Seen: { manager: "Review: {value}", sales: "Previous draft: {value}" }
```

Register the named warehouse and finance specialists. Call `services.AddFlowBatyrAi()` and register a default chat client for the two roles with `How`. Use `Profile` beside `How` to request a named [profile](ai-profiles.md).

```csharp
var definition = FlowFile.Read(text);
var prepared = Flow.Build(definition);
await prepared.OpenAsync(turn);
await turn.Desk("buyer").PutAsync(new FactKey<string>("Question"), question);
var result = await flow.RunAsync(turn, prepared.Plan, ct);
```

## Building without YAML

The core takes the same DTO from any source. Here is a smaller plan that uses one programmatic specialist. The host registers `sales` by name. Only the YAML example needs `FlowBatyr.Files`.

```csharp
var definition = new FlowDefinition
{
    Specialists = [new("sales")],
    Facts =
    [
        new("Price") { Value = ["100"], Seen = [new("sales", "Price {value}")] },
        new("Reply") { By = "sales" }
    ],
    Plan = [new() { Lead = "sales", Answer = "Reply" }]
};
var prepared = Flow.Build(definition);
```

This document builds the same plan and price card.

```yaml
Specialists: { sales: {} }
Facts:
  Price: { Value: 100, Seen: { sales: "Price {value}" } }
  Reply: { By: sales }
Plan: [{ Lead: sales, Answer: Reply }]
```

Build once and call `prepared.OpenAsync(turn)` on each fresh turn. Opening imports the definition as `Flow.Definition`, accessible via `PreparedFlow.TextFact`. For an unchanged file this is the original text. A new or edited DTO uses its serialized content. The source version identifies the rules behind a decision.

## Choosing work

- `Call: warehouse` invokes one specialist. `Together: [warehouse, finance]` starts independent calls and waits for both. Put roles that need each other's decisions in successive groups.
- A final `Lead` names the author and the required answer. Remove both `Reviewer` and `Attempts` to accept the lead's answer directly. A plan can end without a lead when it needs no single answer.
- A reviewer must see the answer through `Seen`. A model reviewer returns a typed `Review` with `approved` and `comment`. A rejection gives the lead feedback. The limit includes the first draft. Make the draft visible to its author for revision. The application releases only `result.Answer`.
- For dynamic routing, let the host choose calls with `flow.CallAsync(turn, prepared.Plan, who, ct)`. A changed fact never calls another specialist on its own.

## Calling another flow

Use ordinary role names in the parent file. Here the host binds both names to plans for this turn. A role with `How` already has a model binding.

```yaml
Specialists: { memory: {}, consultation: {} }
Facts: { Response: { By: consultation } }
Plan:
  - Call: memory
  - Lead: consultation
    Answer: Response
```

Prepare each file on a separate floor before opening any desk. Each floor owns its definition and projections. The example assumes that `turn` is an open `Turn` floor and the three definitions are already built.

```csharp
var notes = turn.Open(new Work("notes"));
var sales = turn.Open(new Work("sales"));
await office.OpenAsync(turn);
await memory.OpenAsync(notes);
await consultation.OpenAsync(sales);

var plan = office.Plan
    .WithFlow("memory", notes, memory.Plan)
    .WithFlow("consultation", sales, consultation.Plan);

var result = await flow.RunAsync(turn, plan, ct);

sealed record Work(string Key) : IFloor<Turn>;
```

`WithFlow` returns a plan copy bound to these specific scopes. Build that copy for each turn. Give each binding its own descendant scope of the same turn. The engine rejects reused scopes. Focus does not expose the parent of a scope, so the host must ensure all floors belong to the turn. A programmatic plan can bind names in exactly the same way. The [three-file test](../tests/FlowBatyr.Tests/NestedFileRequirements.cs) shows the complete definitions.

- In the memory file, `Brief: { By: summarize, Lives: turn }` writes a shared version. In the consultation file, `Brief: { From: memory, Seen: { seller: "{value}" } }` displays that version. A `From` label describes a source. It neither invokes a plan nor requires an input. A specialist can explicitly read a key with a deferred loader.
- The dispatcher queues a child at `Call`, `Together` or `Lead`. The parent resumes after success. A parallel group waits for all its branches, including when one fails. The journal uses one `RunId` and identifies each real desk by its `FlowPath` and desk ID. Direct `CallAsync` and reviewers accept specialists only.
- An enclosing lead returns the exact answer admitted by its child. Both leads must agree on the key and type. Keep drafts on the child floor and review them there for privacy. A parent reviewer needs access to the draft, so sharing that draft exposes it before approval. Always deliver only the admitted `result.Answer`. A stopped child blocks subsequent groups and releases no answer.
- When a parent reviewer requests another attempt, the child starts again at its first group on its prepared scope. Feedback cards belong to the reviewing plan. For automatic feedback to the author, put that reviewer in the child plan. To pass an outer comment into another plan, publish a separate fact that the intended author can see.

## Preparing facts

Choose one source per fact. `By` names a specialist, `From` names an application source and `Value` supplies a constant. `Accumulates` keeps successive writes as distinct versions. Import existing versions on their home floors before the first desk opens. The host chooses which previous messages and summaries to import.

A file can list aliases in `Floors`, for example `Floors: { dealer: Showroom }`. For a constant with `Lives: dealer`, pass the corresponding floor types to `Flow.Build` and open the path from the root.

```csharp
var prepared = Flow.Build(FlowFile.Read(text), typeof(Showroom), typeof(Turn));
var turn = await prepared.OpenAsync(root, new Showroom("shop"), new Turn("first"));
```

## Typed decisions

A model can supply several facts in one response. Mark an output `Optional: true` to accept a missing or null value. `Several: true` returns an array of option codes. A required array must have at least one entry.

Declare each field once. An empty mapping accepts any string. The following fragment restricts `Color` to two codes and leaves `Finish` open.

```yaml
Facts:
  PaintChoice:
    By: sales
    Fields:
      Color:
        Options:
          blue: { Hint: Ocean blue }
          red: { Hint: Brick red }
      Finish: {}
```

Bind a C# key by name at build time. Match public property names exactly. Model output fields must be strings.

```csharp
var key = new FactKey<Paint>("PaintChoice");
var prepared = Flow.Build(FlowFile.Read(text), [key]);

public sealed record Paint(string Color, string Finish);
```

## Reading the cards

Cards follow file order. Use `{value}` for a scalar, `{Color}` for a field and `{sales}` for the words sales sees on that same fact. If sales has no applicable card, a card quoting it is hidden too. Circular references are errors.

On a whole fact, an option can also supply a card. `Hint` guides the specialist selecting the code. `Seen` controls the wording for each reader. Field options accept only a hint.

```yaml
Facts:
  Route:
    By: intake
    Options:
      stock:
        Hint: Check availability
        Seen: { sales: "Confirm stock before quoting." }
      finance:
        Hint: Discuss credit
        Seen: { sales: "Explain payment terms." }
```

The journal records the model request, including displayed cards and their exact versions. To inspect a previous request, read the recorded messages from the application's `IAiJournal` implementation. Restrict access to source facts and internal notes.

## Fixing a file

Use spaces for indentation. Quote text containing a colon followed by a space or use a YAML block starting with `|`. Use English keys with the spelling and case shown above. Names, option codes and text may use any language.

`FlowFile.Read` reports the first format error with a one-based line number in `FlowFileException.Errors`. Fix that error and read the file again. A draft can load with missing specialists or invalid templates. `Flow.Build` reports these problems together in `FlowDefinitionException.Errors`. Each error identifies the affected declaration, card or command. Line zero means no source location is available. The audience `everyone` is reserved for shared cards.
