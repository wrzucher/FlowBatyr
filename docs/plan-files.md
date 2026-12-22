# Running a plan file

A file describes one plan and the cards on each desk. The application supplies the model clients, people, code specialists and Focus scope.

```yaml
Plan:
  - Decide: Needs
  - At once:
      - Decide: Inventory
        When: { Needs: stock }
      - Decide: Payment
        When: { Needs: finance }
  - Decide: Reply
    Returns: 1
  - Decide: Approval
    Require: approve

Specialists:
  planner: { How: Choose the information the buyer needs. }
  warehouse: {}
  finance: {}
  sales: { How: Answer the buyer using the available facts. }
  manager: { How: Check the reply. Give a correction if it needs work. }

Facts:
  Question:
    From: buyer
    Seen: { everyone: "Buyer asked: {value}" }
  Needs:
    By: planner
    Several: yes
    Options:
      stock: Check availability
      finance: Check payment terms
  Inventory:
    By: warehouse
    Seen: { sales: "In stock: {value}", manager: "Verify against {sales}" }
  Payment:
    By: finance
    Seen: { sales: "Terms: {value}" }
  Reply:
    By: sales
    Seen: { manager: "Review: {value}" }
  Approval:
    By: manager
    Options: { approve: Ready to send, revise: Needs a correction }
  Correction:
    By: manager
    Optional: yes
    Seen: { sales: "Please revise: {value}" }
```

Register the warehouse and finance specialists by name. Register a default chat client for the three roles with `How`. To select a named client, add `Model` beside `How`.

```csharp
var file = FlowFile.Read(text);
await file.OpenAsync(turn);
await turn.Desk("buyer").PutAsync(new FactKey<string>("Question"), question);
var result = await flow.RunAsync(file.Plan, turn);
```

Open a fresh turn once. Use the same plan for later runs on that turn. A file can list floor aliases in `Floors`, for example `Floors: { dealer: Showroom }`. Pass `typeof(Showroom)` to `Read` and use `Lives: dealer` on a fact to store it there.

## Choosing work

- Each step names a required fact. A model writes all facts assigned to it in one answer. On approval the manager can omit Correction or set it to null. An unknown key alongside an omitted optional fact may be a typo. Flow asks for that fact by name or an explicit null.
- `Decide: [Inventory, Payment]` starts both specialists together. Each must be able to work without reading the other's decisions. The short form shares its conditions. Use the expanded `At once` form above for different conditions, return limits or required outcomes.
- `When` controls whether a step runs. `Require` checks the decision when the plan has no more work. A disabled step is exempt. Waiting and exhausted returns take precedence over rejection. A current refusal appears in `StoppedAt` with state `Decided`, and the result is `Rejected`. Flow never changes a hand-written draft just to pass this check.
- Each `When` entry tests one option. All entries must hold. A `Several` fact holds a list of codes. A test passes if the list contains the requested code. `Accumulates` keeps successive writes as separate facts.
- Use `Fields: [Color, Finish]` for a structured result. `Options of Color: { blue: Ocean blue, red: Brick red }` limits the Color field. File decisions use strings, arrays of strings or dictionaries of string fields.

## Reading the cards

Facts appear in file order. The file shows a card only where it gives words. Use `{value}` for the fact, `{Color}` for a field and `{sales}` for the words sales sees on that same fact. If sales has no card, a card quoting it is hidden too. Circular references are errors.

An option can supply different words. For example, `stock: { When: Check availability, sales: "Confirm stock before quoting." }` overrides the general sales card when stock is chosen.

Use `file.Projections.Render(who, decision.BasedOn)` for a past model decision. The recorded file text supplies the original wording. Pass the same floor types when reading the file.

## Fixing a file

Use spaces for indentation. Quote text that contains a colon followed by a space, or use a YAML block starting with `|`. Option codes such as `no` remain text. English and Russian format words can be mixed. Names and option codes are case-sensitive.

Each entry in `FlowFileException.Errors` gives a line number starting at one and a message. Fix YAML syntax errors first. Once the file parses, the reader reports multiple problems together. The application checks service registrations when it runs the plan.
