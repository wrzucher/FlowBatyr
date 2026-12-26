# Running a plan file

[Runnable example](../samples/Consultant/consultant.yaml) · [Russian fixture](../tests/FlowBatyr.Tests/Dealership.ru.yaml)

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

Register the named warehouse and finance specialists. Call `services.AddFlowBatyrAi()` and register a default chat client for the two roles with `How`. Use `Profile` beside `How` to request a named [profile](ai-profiles.md). The earlier `Model` spelling remains an alias for `Profile`. Supplying both is a duplicate key.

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

## Preparing facts

Choose one source per fact. `By` names a specialist, `From` names an application source and `Value` supplies a constant. `Accumulates` keeps successive writes as distinct versions. Import existing versions on their home floors before the first desk opens. The host chooses which previous messages and summaries to import.

A file can list aliases in `Floors`, for example `Floors: { dealer: Showroom }`. For a constant with `Lives: dealer`, pass the corresponding floor types to `Flow.Build` and open the path from the root.

```csharp
var prepared = Flow.Build(FlowFile.Read(text), typeof(Showroom), typeof(Turn));
var turn = await prepared.OpenAsync(root, new Showroom("shop"), new Turn("first"));
```

## Typed decisions

A model can supply several facts in one response. Mark an output `Optional: yes` to accept a missing or null value. `Several: yes` returns an array of option codes. A required array must have at least one entry.

For `Fields: [Color, Finish]`, bind a C# key by name when building the definition. Match public property names exactly. Model output fields must be strings. Use `Options of Color: { blue: Ocean blue, red: Brick red }` to limit a field.

```csharp
var key = new FactKey<Paint>("PaintChoice");
var prepared = Flow.Build(FlowFile.Read(text), [key]);

public sealed record Paint(string Color, string Finish);
```

## Reading the cards

Cards follow file order. Use `{value}` for a scalar, `{Color}` for a field and `{sales}` for the words sales sees on that same fact. If sales has no applicable card, a card quoting it is hidden too. Circular references are errors.

An option can supply specific wording. For example, `stock: { When: Check availability, sales: "Confirm stock before quoting." }` describes that option and its display. `When` is an option hint. The plan has no conditional steps.

The journal records the model request, including displayed cards and their exact versions. To inspect a previous request, read the recorded messages from the application's `IAiJournal` implementation. Restrict access to source facts and internal notes.

## Fixing a file

Use spaces for indentation. Quote text containing a colon followed by a space or use a YAML block starting with `|`. English and Russian format words can be mixed. Names and option codes are case-sensitive.

Each entry in `FlowFileException.Errors` gives a one-based line number and a message. Fix format errors first. A draft can load with missing specialists or invalid templates. `Flow.Build` reports these problems together in `FlowDefinitionException.Errors`. Each error identifies the affected declaration, card or command. Line zero means no source location is available. The audience `everyone` is reserved for shared cards.
