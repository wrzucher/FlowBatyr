# Flow reference

[Library API](index.md) · [Overview](flow.md)

## Operations

<a id="type-flowbatyr-flow"></a>

### Flow

[Source](../../src/FlowBatyr/Flow.cs)

Calls specialists at individual desks and executes explicit plans.

<a id="type-flowbatyr-flow-ctor"></a>

#### Flow

Calls specialists at individual desks and executes explicit plans.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceProvider |
| progress | IProgress&lt;[Call](#type-flowbatyr-call)&gt;? |

<a id="type-flowbatyr-flow-build-b21f86e6"></a>

#### Build

Builds a plan from a definition with text or option facts.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| definition | [FlowDefinition](shared.md#type-flowbatyr-flowdefinition) |
| floors | Type[] |

**Returns:** PreparedFlow

**Requirements**

- F25. `Flow.Build` accepts a definition created in code. Application specialists can use initial values and projections without model services. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F28. The shared card audience `everyone` is reserved. A specialist cannot claim that name. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F13. `Fields` needs a compatible typed key when the plan is built. An absent or incompatible binding reports the fact name and line. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F14. `Flow.Build` rejects mixed commands, invalid review settings and a lead before the end of the plan. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F18. A model specialist refuses to use a different file's instruction even if there are no cards to display. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F19. Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F21. `Flow.Build` reports a role template inside a field option at its source line instead of silently dropping it. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F22. The model adapter rejects a model record if deserialization loses a supplied field. No part of that answer is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F1. `Flow.Build` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F3. `AddFlowBatyrAi` supplies roles with `How` using the profile named in the definition. Other roles use the application's named specialists, including specialists that write nothing. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F4. `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F5. A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F6. Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F7. `Several` accepts a list of allowed codes and presents the selected options in order without duplicates. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F8. A model can supply several typed decisions in one answer, omitting optional decisions. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F11. English YAML keys describe named specialists, facts and typed fields with their own options. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F12. Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-flow-build-ac7d0056"></a>

#### Build

Builds a plan with typed keys for facts that declare fields.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| definition | [FlowDefinition](shared.md#type-flowbatyr-flowdefinition) |
| bindings | IReadOnlyList&lt;FactKey&gt; |
| floors | Type[] |

**Returns:** PreparedFlow

**Requirements**

- F25. `Flow.Build` accepts a definition created in code. Application specialists can use initial values and projections without model services. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F28. The shared card audience `everyone` is reserved. A specialist cannot claim that name. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F13. `Fields` needs a compatible typed key when the plan is built. An absent or incompatible binding reports the fact name and line. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F14. `Flow.Build` rejects mixed commands, invalid review settings and a lead before the end of the plan. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F18. A model specialist refuses to use a different file's instruction even if there are no cards to display. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F19. Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F20. A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F21. `Flow.Build` reports a role template inside a field option at its source line instead of silently dropping it. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F22. The model adapter rejects a model record if deserialization loses a supplied field. No part of that answer is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F1. `Flow.Build` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F3. `AddFlowBatyrAi` supplies roles with `How` using the profile named in the definition. Other roles use the application's named specialists, including specialists that write nothing. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F4. `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F5. A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F6. Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F7. `Several` accepts a list of allowed codes and presents the selected options in order without duplicates. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F8. A model can supply several typed decisions in one answer, omitting optional decisions. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F11. English YAML keys describe named specialists, facts and typed fields with their own options. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F12. Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-flow-callasync-ee4cec5e"></a>

#### CallAsync

Calls a keyed specialist once without running a plan.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| turn | Scope |
| who | string |
| ct | CancellationToken |

**Returns:** Task&lt;[Call](#type-flowbatyr-call)&gt;

**Requirements**

- S1. `AddAiSpecialist` with a text key sends the instruction and selected cards, requests a JSON object with a nonempty `text` field and writes that text. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S2. `AddAiSpecialist<T>` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S3. With `[Put]` on properties of `T`, `AddAiSpecialist<T>` records each marked non-null property as its own fact and does not record `T`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S4. `AddAiSpecialist<T>` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S5. `AddAiSpecialist<T>` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S6. A second invalid answer fails the call with `AiAnswerException` and records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S7. `AddAiSpecialist<T>` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S8. `AddAiSpecialist` uses the `IChatClient` registered under the profile name by default. An absent name fails the call, and no other model is called. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S9. `AddAiContent<T>` renders media from the typed display value of a selected card. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S10. Cancellation of the desk reaches the model call, and a late answer records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S11. An AI specialist never renders raw source fields or attaches media from a hidden card. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S12. `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S13. A nullable value marked with `[Put]` can target a matching nullable fact key. A null value skips the write. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S14. Invalid annotations on a nested answer prevent all split writes until the model corrects the answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S15. A request with no displayed cards includes a short user message without reading other visible inputs. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- C1. Each `Flow.CallAsync` opens a new desk and records its distinct inputs and all successful writes, including withdrawals.
- C4. A missing specialist produces a failed direct call with the resolution error.
- C7. An unrelated cancellation exception is a failed call when the desk is still active.
- C9. An optional call observer receives successful, failed and canceled calls with the same desk identities as the caller.
- C11. A direct call canceled before starting returns a canceled result with an empty desk ID and leaves imports open.
- C10. After a call finishes, a retained desk cannot write more facts.
- P5. Calling a named specialist with a plan invokes only that role, without executing the plan. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- V1. An AI specialist opens the selected cards in order and takes only projected rows, including each displayed entry of a series.
- V2. A selected raw fact with no projection fails the call before any request, without taking the fact.
- V4. An AI specialist opens a deferred projection before sending the prompt and leaves unrelated loaders untouched.
- R10. Without explicit keys, direct calls and registered specialists use current projections. Deferred inputs open only for named cards.

<a id="type-flowbatyr-flow-callasync-4a51ee0b"></a>

#### CallAsync

Calls just one specialist using the given plan's bindings.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| turn | Scope |
| plan | CasePlan |
| who | string |
| ct | CancellationToken |

**Returns:** Task&lt;[Call](#type-flowbatyr-call)&gt;

**Requirements**

- S1. `AddAiSpecialist` with a text key sends the instruction and selected cards, requests a JSON object with a nonempty `text` field and writes that text. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S2. `AddAiSpecialist<T>` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S3. With `[Put]` on properties of `T`, `AddAiSpecialist<T>` records each marked non-null property as its own fact and does not record `T`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S4. `AddAiSpecialist<T>` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S5. `AddAiSpecialist<T>` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S6. A second invalid answer fails the call with `AiAnswerException` and records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S7. `AddAiSpecialist<T>` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S8. `AddAiSpecialist` uses the `IChatClient` registered under the profile name by default. An absent name fails the call, and no other model is called. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S9. `AddAiContent<T>` renders media from the typed display value of a selected card. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S10. Cancellation of the desk reaches the model call, and a late answer records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S11. An AI specialist never renders raw source fields or attaches media from a hidden card. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S12. `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S13. A nullable value marked with `[Put]` can target a matching nullable fact key. A null value skips the write. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S14. Invalid annotations on a nested answer prevent all split writes until the model corrects the answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S15. A request with no displayed cards includes a short user message without reading other visible inputs. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- C1. Each `Flow.CallAsync` opens a new desk and records its distinct inputs and all successful writes, including withdrawals.
- C4. A missing specialist produces a failed direct call with the resolution error.
- C7. An unrelated cancellation exception is a failed call when the desk is still active.
- C9. An optional call observer receives successful, failed and canceled calls with the same desk identities as the caller.
- C11. A direct call canceled before starting returns a canceled result with an empty desk ID and leaves imports open.
- C10. After a call finishes, a retained desk cannot write more facts.
- P5. Calling a named specialist with a plan invokes only that role, without executing the plan. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- V1. An AI specialist opens the selected cards in order and takes only projected rows, including each displayed entry of a series.
- V2. A selected raw fact with no projection fails the call before any request, without taking the fact.
- V4. An AI specialist opens a deferred projection before sending the prompt and leaves unrelated loaders untouched.
- R10. Without explicit keys, direct calls and registered specialists use current projections. Deferred inputs open only for named cards.

<a id="type-flowbatyr-flow-runasync"></a>

#### RunAsync

Runs the groups in order and evaluates the final answer, if requested.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| turn | Scope |
| plan | CasePlan |
| ct | CancellationToken |

**Returns:** Task&lt;[FlowResult](#type-flowbatyr-flowresult)&gt;

**Requirements**

- C2. A specialist may write nothing. A completed `Call` still has its own identity and appears in the journal.
- C3. Failure after a write preserves its version and original exception in the call and stops later groups.
- C5. Explicit cancellation reaches the desk and preserves earlier writes without admitting an answer.
- C6. Canceling a desk or its scope stops its plan even if the specialist returns normally.
- C8. A run canceled before it begins opens no desks and returns no answer.
- F27. Before starting a plan, `Flow.RunAsync` checks that model roles have an adapter registered with `AddFlowBatyrAi`. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- P6. The runner checks every role, including the reviewer, before starting any paid work and without creating specialists.
- P7. A reviewed answer cannot accumulate. Invalid plans fail before calling the author.
- P8. Editing the plan during a call cannot change the running sequence.
- L8. Cancellation between drafting and review prevents review and release.
- L1. A lead supplies the one non-null version written under its typed answer key, alongside any unrelated outputs. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L2. A missing, withdrawn, repeated or incorrectly typed answer is rejected even when an earlier answer exists. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L3. Approval must cite exactly the current draft. A rejection may request a new draft within the attempt limit. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L4. Exhausted attempts keep every draft and review in the journal and release no answer. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L5. Missing, null, repeated or unlinked reviews stop the plan without a retry. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L6. A review of a replacement or of two different drafts cannot approve the original answer. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- L7. A failed or canceled reviewer cannot release an answer even after writing approval. — [Source](../../tests/FlowBatyr.Tests/LeadRequirements.cs)
- P1. A plan calls each listed specialist in order, including repeats, without inferring extra calls from changed inputs. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P3. Failure in a group retains completed peers and prevents the next group from starting. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

## Models

<a id="type-flowbatyr-call"></a>

### Call

[Source](../../src/FlowBatyr/FlowResult.cs)

An invocation with its exact observations, committed versions and optional exception.

#### Data

| Name | Type |
| --- | --- |
| Desk | Guid |
| Who | string |
| State | [CallState](shared.md#type-flowbatyr-callstate) |
| Taken | IReadOnlyList&lt;[FactRef](#type-focusbatyr-factref)&gt; |
| Written | IReadOnlyList&lt;Fact&gt; |
| Error | Exception? |

<a id="type-flowbatyr-call-reviewof"></a>

#### ReviewOf

Returns the single review of this exact draft from a successful call, or null.

[Source](../../src/FlowBatyr/FlowResult.cs)

**Parameters**

| Name | Type |
| --- | --- |
| draft | Fact |

**Returns:** [Review](#type-flowbatyr-review)?

**Requirements**

- L9. `Call.ReviewOf` returns the verdict for a manual draft only when its exact version was reviewed successfully.

<a id="type-flowbatyr-flowresult"></a>

### FlowResult

[Source](../../src/FlowBatyr/FlowResult.cs)

The calls in plan order and the admitted answer, if any.

#### Data

| Name | Type |
| --- | --- |
| State | [FlowState](#type-flowbatyr-flowstate) |
| Calls | IReadOnlyList&lt;[Call](#type-flowbatyr-call)&gt; |
| Answer | Fact? |

#### Computed properties

| Name | Type | Description |
| --- | --- | --- |
| Settled | bool | Whether the plan completed successfully, with or without a lead. |

<a id="type-flowbatyr-flowstate"></a>

### FlowState

The reason the plan ended.

| Value | Description |
| --- | --- |
| Settled = 0 | All calls succeeded and the lead, if present, met the answer requirements. |
| Failed = 1 | A call failed. |
| Canceled = 2 | Execution was canceled. |
| NoAnswer = 3 | The lead did not write exactly one usable answer. |
| Unverified = 4 | No unambiguous review of this exact draft was written. |
| Rejected = 5 | The last allowed attempt was rejected. |

<a id="type-flowbatyr-review"></a>

### Review

[Source](../../src/FlowBatyr/FlowResult.cs)

A decision about the draft cited by this fact's direct inputs.

#### Data

| Name | Type |
| --- | --- |
| Approved | bool |
| Comment | string? |

<a id="type-focusbatyr-factref"></a>

### FactRef

Identifies one version, or a named empty slot when the ID is empty.

#### Data

| Name | Type |
| --- | --- |
| Id | Guid |
| Name | string |
