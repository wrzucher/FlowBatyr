# FlowBatyr

FlowBatyr calls specialists at [FocusBatyr](https://github.com/wrzucher/FocusBatyr) desks. A specialist can write any number of facts, including none. The host or a plan chooses the next call. A changed fact updates the live desk and leaves earlier decisions intact.

## Run the dealership

Use .NET 10. The [example](samples/Consultant) defaults to a local script and one shared showroom. It needs no credentials. The first draft deliberately omits the price so you can see the review and the revised draft.

```sh
dotnet run --project samples/Consultant -- --smoke
dotnet run --project samples/Consultant
```

Open the local URL printed by the second command. Ask a question, inspect the inputs of the suggested reply, edit the draft and send the approved version. Sending only updates the local buyer's conversation. A new question starts a fresh turn with up to twenty prior message versions. The showroom checks the price version once more at delivery. After a price change, edit the draft for a fresh review or ask a new question. Changing the price never schedules model calls.

### Connect a buyer to the sample

The local demo has one shared showroom. The host gets its session ID from the staff screen at
`GET /desk` and gives the buyer a [BuyerDesk](samples/Consultant/BuyerDesk.cs) for that session.
The HTTP adapter has two operations.

- `POST /buyer/{session}` with `{"text":"Can I collect the wagon on Friday?"}` starts a turn.
- `GET /buyer/{session}` lists published replies as `id` and `text`. Approval alone leaves this list unchanged.
  After the seller sends the reply, each reader can use `?after={lastReplyId}` to read only later replies.
  An unknown cursor or a replaced session returns 409. A reader should save its cursor after successful delivery.

One worker handles requests in queue order while the model runs in the background.
Reading replies never starts a turn. The list lasts until the showroom resets or the process exits.
This example has no authentication. Keep it local. A deployed host must authorize the two roles separately.

### Use a real model

The optional Codex adapter runs one ephemeral CLI process per request in a fresh temporary directory. Install the native Codex CLI, sign in and use a model available to that account. In PowerShell, from the repository root.

```powershell
$env:AI__Provider = 'Codex'
$env:AI__Executable = (Get-Command codex.exe -CommandType Application | Select-Object -First 1).Source
$env:AI__Model = 'gpt-5.6-luna'
dotnet run --project samples/Consultant -- --smoke
```

On other platforms set `AI__Executable` to a native executable or leave it unset for `codex` on PATH. The adapter forwards text and an output schema. It disables shell tools and web search and uses a read-only sandbox. Use fictional input. Each draft, review and correction can consume model quota. The smoke run reports the provider, attempts, versions and a single local delivery. Omit `--smoke` to use the browser with the same provider.

For an OpenAI-compatible structured chat endpoint, leave `AI__Provider` unset and configure `AI__Endpoint`, `AI__Model` and `AI__Key` locally. Keep credentials out of YAML and source control.

## One plan in C# and YAML

```csharp
var reply = new FactKey<string>("Reply");
var plan = new CasePlan()
    .Call("intake")
    .Together("inventory", "credit")
    .Lead("consultant", reply, reviewer: "supervisor", attempts: 2);
```

```yaml
Plan:
  - Call: intake
  - Together: [inventory, credit]
  - Lead: consultant
    Answer: Reply
    Reviewer: supervisor
    Attempts: 2
```

[Plan file guide](docs/plan-files.md) · [Complete file](samples/Consultant/consultant.yaml) · [Typed fields example](tests/FlowBatyr.Tests/Dealership.yaml)

- `Call` opens one desk. The same role may be called again.
- `Together` runs independent calls and waits for every outcome. The desks share a live turn. A group has no synchronized snapshot. Its scoped dependencies must support concurrent use. Put dependent calls in successive groups.
- `Lead` is optional and ends a plan. Use `.Lead("consultant", reply)` to release a single answer without review. A plan with only ordinary calls can settle without an answer.
- With a reviewer, the first draft counts toward `Attempts`. A rejection repeats only the lead and the reviewer. An absent or ambiguous review ends the plan as `Unverified`. A successful review must cite exactly one version of the answer, written by this attempt.

## Read and build

`FlowBatyr.Files` reads YAML into a `FlowDefinition` and reports format errors. It depends on the core library and YamlDotNet. `Flow.Build` in the core validates the definition and prepares a plan, initial values and projections. An editor or application can supply the same DTO directly. See the [two input examples](docs/plan-files.md#building-without-yaml).

For model roles, reference `FlowBatyr.Ai` and call `AddFlowBatyrAi()`. Keep the Flow packages on the same preview version. A role can name a `Profile`. The application chooses the client and model for each request. Plans with only application specialists need no model adapter.

## Ask once or use a specialist

```csharp
var ai = new AiRunner(profiles, journal);
var offer = await ai.AskAsync<Offer>(desk);
```

Put the task on the desk as a projection. The direct call uses current projected cards and returns a validated result. The caller decides whether to write it. Omit the type argument for plain text. A direct call makes one attempt by default. Set `maxAttempts: 2` to allow one correction. A registered specialist writes its decisions and allows one correction by default.

The same [profile provider](docs/ai-profiles.md) handles direct calls, C# specialists and YAML roles. In the [sample](samples/Consultant/SalesProfiles.cs), a rejected draft changes the selection for the next consultant request. The scripted demo prints the selected model and reason. For real calls, the optional `AI__RevisionModel` selects an alternate model on the same service. Omit it to keep the configured model.

## Prepare a turn

Use one service scope per turn. Register programmatic specialists by name. For file values that live on ancestor floors, open the whole path with `await prepared.OpenAsync(root, company, client, turnFloor)`. A file role with `How` uses the registered `IChatClient`. A role with no instruction resolves through keyed dependency injection.

```csharp
services.AddFocusBatyr().AddFlowBatyr().AddFlowBatyrAi()
    .AddKeyedSingleton<ISpecialist, Intake>("intake")
    .AddKeyedSingleton<ISpecialist, Inventory>("inventory")
    .AddKeyedSingleton<ISpecialist, Credit>("credit");
```

```csharp
using var session = provider.CreateScope();
var turn = session.ServiceProvider.GetRequiredService<Scope>();
var flow = session.ServiceProvider.GetRequiredService<Flow>();
var definition = FlowFile.Read(await File.ReadAllTextAsync("consultant.yaml"));
var prepared = Flow.Build(definition);
await prepared.OpenAsync(turn);

// Import prior versions and bind deferred sources before opening a desk.
foreach (var message in history.TakeLast(20)) turn.Import(message);
await turn.Desk("warehouse").PutAsync(new FactKey<string>("Price"), "$24,000");
await turn.Desk("buyer").PutAsync(new FactKey<string>("Message"), "Is a wagon available?");
var result = await flow.RunAsync(turn, prepared.Plan, ct);
if (result.Answer is Fact<string> { Value: { } text } accepted)
{
    Console.WriteLine($"{accepted.Id} {text}");
}
```

A host can plan dynamically using `flow.CallAsync(turn, "inventory", ct)` or `flow.CallAsync(turn, prepared.Plan, "supervisor", ct)`. The second form uses the prepared plan's bindings for a single call. After a manual edit, use `call.ReviewOf(editedDraft)` to verify that exact version. Release only an admitted answer. The internal turn contains earlier drafts and feedback. Keep the buyer's delivery channel separate from that desk.

### Nested plans

```csharp
var plan = office.Plan.WithFlow("consultation", sales, consultation.Plan);
var result = await flow.RunAsync(turn, plan, ct);
```

The engine puts a child plan on the same queue as its parent. A single dispatcher advances the plans and waits for the child to finish before continuing the parent. Each specialist still has one desk. `FlowPath` records the enclosing role names under one run ID. See [calling another flow](docs/plan-files.md#calling-another-flow) for the C# and YAML setup.

## Cards, choices and diagnostics

`Seen` maps a role to its presentation. File templates become named Focus projections. A multimedia display value can [implement `IAiContentSource`](docs/ai-profiles.md) to supply its own content without registering a conversion function. The model receives selected presentations in file order. Facts with `Fields` need a compatible typed key supplied to `Flow.Build`. Scalar decisions use strings, and multiple options use string arrays. Register a C# model role with `AddAiSpecialist<T>` for a structured result. Use `[Put]` for separate typed outputs.

For `[OneOf]`, the complete allowed list comes from the source version of a shown card. If a role may choose only three items from a larger list, supply a fact containing those three. A model may correct one invalid response. A write failure leaves earlier successful writes visible in the call.

`FlowResult` has the run ID, the final state and the admitted answer. `StoppedAt` is the call that ended the run early, with its error and written versions. It needs no journal.

Register an `IFlowJournal` to keep every call. `StartedAsync` arrives before the specialist is invoked and `RecordAsync` as soon as the call ends. The desk ID links both records. The run ID links them to the `FlowResult` and is null for a direct call. Calls in a `Together` group reach the journal concurrently. Use a separate database context per write. If `StartedAsync` fails, Flow skips both the specialist and `RecordAsync`. If `RecordAsync` fails, completed work is reported as failed, cancellation is preserved and previously written facts remain available. A call canceled before a desk opens produces no journal entries.

```csharp
services.AddScoped<IFlowJournal, CallHistory>(); // Your implementation.
```

A trusted `IAiJournal` can record each outgoing request and the resulting answer, usage and writes. It shares desk IDs with `IFlowJournal`. Restrict access to these journals. Card sources and written facts may contain more information than the presentation.

The application owns durable history. File text and initial values are imported inputs. Save their versions separately for audit if needed, using `turn.GetAsync(PreparedFlow.TextFact)` and each initial key after preparation. Focus archives new decisions when an `IFactStore` is registered. It does not persist imported values or fetch history automatically.

## Migrating the prototype

Replace fact-specific steps and conditions with explicit specialist calls. Put conditional routing in the host planner. Earlier versions, withdrawals and changes do not cause an automatic retry. Use a cancellation token or cancel the scope to stop work. A canceled or failed run releases no answer.

[Generated API](docs/api/index.md) · [Tested requirements](docs/requirements.md)
