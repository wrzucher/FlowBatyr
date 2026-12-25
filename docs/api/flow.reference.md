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
- S8. `AddAiSpecialist` uses the `IChatClient` registered under the model name. An absent name fails the call, and no other model is called. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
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
- S8. `AddAiSpecialist` uses the `IChatClient` registered under the model name. An absent name fails the call, and no other model is called. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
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
