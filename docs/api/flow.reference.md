# Flow reference

[Library API](index.md) · [Overview](flow.md)

## Operations

<a id="type-flowbatyr-flow"></a>

### Flow

[Source](../../src/FlowBatyr/Flow.cs)

Seats specialists for missing or outdated decisions.

<a id="type-flowbatyr-flow-ctor"></a>

#### Flow

Seats specialists for missing or outdated decisions.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceProvider |

<a id="type-flowbatyr-flow-runasync"></a>

#### RunAsync

Runs until no more work can proceed. Checks required values before settlement.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| plan | CasePlan |
| scope | Scope |
| progress | IProgress&lt;[FlowStep](#type-flowbatyr-flowstep)&gt;? |
| ct | CancellationToken |

**Returns:** Task&lt;[FlowResult](#type-flowbatyr-flowresult)&gt;

**Remarks**

A newer run on this scope cancels this call. A save already in progress may still finish.

**Requirements**

- S12. `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- S12. `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- S1. `AddAiSpecialist` with a text fact sends the instruction and the specialist's cards to the model and records the reply as that fact. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S2. `AddAiSpecialist<T>` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S3. With `[Put]` on properties of `T`, `AddAiSpecialist<T>` records each marked non-null property as its own fact and does not record `T`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S4. `AddAiSpecialist<T>` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S5. `AddAiSpecialist<T>` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S6. A second invalid answer throws `AiAnswerException` with the reason and records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S7. `AddAiSpecialist<T>` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S8. `AddAiSpecialist` uses the `IChatClient` registered under the model name. An absent name throws, and no other model is called. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S9. `AddAiContent<T>` sends the contents of a fact, such as audio or an image, to the model together with its card. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S10. Cancellation of the desk reaches the model call, and a late answer records nothing. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- S11. `AddAiSpecialist` reads its cards through the registered `Projections`. — [Source](../../tests/FlowBatyr.Tests/AiRequirements.cs)
- L1. `Flow.RunAsync` records a new `FlowRun` on the scope it starts on. A run on another floor does not replace it. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L3. A newer `FlowRun` on the same scope cancels the desks of the previous run. The previous call throws `OperationCanceledException`. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L4. A run that finds a different `FlowRun` when it starts watching the scope gives up before seating anyone. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L5. Replacing a run does not hide a failure thrown by a specialist. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L6. `FlowRun` stays off specialist desks. Starting again keeps current decisions and their spent returns. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L12. `Flow.RunAsync` checks its marker before returning a result, even if Focus has not yet notified the previous run of its replacement. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- P1. `Flow.RunAsync` seats the specialists of a `CasePlan` in plan order, each at a new desk opened under the specialist's name, and returns `Settled` when every step is settled and every `CasePlan.Require` holds. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P2. `Flow.RunAsync` skips a step whose decision is recorded and not outdated, so a second run over a settled plan seats nobody. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P3. `Flow.RunAsync` treats a recorded `null` as a decision. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P7. `Flow.RunAsync` settles a plan whose remaining steps are switched off by `CasePlan.When`, leaving their facts absent. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P8. `Flow.RunAsync` seats the specialist supplied to `CasePlan.Decide` with the plan, and otherwise the keyed `ISpecialist` registered under the step's name. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P9. `Flow.RunAsync` throws before seating anybody when a specialist of the plan is not registered. The message names the specialist and the fact. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P10. One `CasePlan` can run on many scopes at the same time. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P11. `Flow.RunAsync` on a reopened scope continues from the recorded decisions, so a run interrupted by a failure or a restart does not repeat finished steps. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- C1. Canceling the caller's token cancels the desks of everyone seated by `Flow.RunAsync`, and the call throws `OperationCanceledException`.
- C2. Canceling the scope ends `Flow.RunAsync` with `OperationCanceledException`, and nothing is recorded after it.
- C3. `Flow.RunAsync` reports each seat to `IProgress<FlowStep>` before the specialist starts and after the specialist finishes, with the fact, the name, and the outcome.
- R1. When a later step records a fact that an earlier decision has not seen, `Flow.RunAsync` seats the earlier author again. The new decision is based on that fact. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R2. After the number of returns allowed by `CasePlan.Returns`, `Flow.RunAsync` stops with `ReturnsSpent` and names the step in `FlowResult.StoppedAt`. The last decision and the last remark stay recorded. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R3. A step without `CasePlan.Returns` allows no return, so a plan that never agrees always ends. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R4. A change made outside the plan or in an earlier row refreshes a decision without spending a return, and starts the count of that step again, even when a remark arrives together with it. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R5. When an input changes while a specialist works, `Flow.RunAsync` seats the specialist again with the new input. The interrupted seat records nothing and spends no return. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R6. A verdict recorded for an earlier version of an answer does not settle the plan: `Flow.RunAsync` has the current version checked before it returns `Settled`. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R7. An old remark that the current answer has already seen causes no further return. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R8. Returns spent before the scope was reopened still count. `Flow.RunAsync` finds them in the recorded history when the remark was based on the decision it returned. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- R9. An `OperationCanceledException` thrown by a specialist whose desk was not canceled is a failure of that specialist, and nobody is seated again because of it. — [Source](../../tests/FlowBatyr.Tests/ReturnRequirements.cs)
- A2. After one specialist of an `AtOnce` row fails, `Flow.RunAsync` lets the others finish, keeps their decisions, and throws the failure. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)
- W1. When a specialist finishes without recording the step's fact, `Flow.RunAsync` returns `Waiting` with the fact and the specialist in `FlowResult.StoppedAt`. Later rows are not seated. — [Source](../../tests/FlowBatyr.Tests/WaitingRequirements.cs)
- W2. `AddPerson` registers a specialist who decides later at their own desk. After the decision is recorded, `Flow.RunAsync` continues with the next row. — [Source](../../tests/FlowBatyr.Tests/WaitingRequirements.cs)
- W3. Replacing a model with a person under the same name changes neither the plan nor the other specialists. — [Source](../../tests/FlowBatyr.Tests/WaitingRequirements.cs)
- W4. When the inputs of a person's decision change, `Flow.RunAsync` returns `Waiting` for a new decision and keeps the old one recorded. — [Source](../../tests/FlowBatyr.Tests/WaitingRequirements.cs)

<a id="type-flowbatyr-flow-keepasync"></a>

#### KeepAsync

Keeps decisions current until the caller or the scope cancels.

[Source](../../src/FlowBatyr/Flow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| plan | CasePlan |
| scope | Scope |
| progress | IProgress&lt;[FlowStep](#type-flowbatyr-flowstep)&gt;? |
| ct | CancellationToken |

**Returns:** Task

**Remarks**

A newer run cancels the watch. Scope cancellation ends it normally.

**Requirements**

- K1. `Flow.KeepAsync` settles the plan and refreshes it after each change made outside the plan, until its token or its scope is canceled. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K2. `Flow.KeepAsync` seats only the specialists affected by a change. A write that is on nobody's desk seats nobody. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K3. `Flow.KeepAsync` whose plan spent its returns seats nobody until a change arrives from outside the plan. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K4. `Flow.KeepAsync` continues when the decision it waits for is recorded, even if no other specialist sees that fact. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K5. `Flow.KeepAsync` takes into account the latest state of every change that arrives while the plan runs. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K6. `Flow.KeepAsync` throws the failure of a specialist to its caller. Calling it again continues from the recorded decisions. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K7. Canceling the caller's token ends `Flow.KeepAsync` with `OperationCanceledException`. Canceling its scope ends it normally. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- K8. `Flow.KeepAsync` seats a waiting specialist again when an input they took changes, including an input that was absent. A job whose data arrives later finishes this way. — [Source](../../tests/FlowBatyr.Tests/KeepRequirements.cs)
- L7. `Flow.KeepAsync` keeps the same `FlowRun` through every refresh. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L8. An idle `Flow.KeepAsync` throws `OperationCanceledException` when another run replaces it and does not start again. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- L9. A new `Flow.RunAsync` retires a busy `Flow.KeepAsync` and takes over the remaining work. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)

## Models

<a id="type-flowbatyr-flowresult"></a>

### FlowResult

[Source](../../src/FlowBatyr/FlowResult.cs)

Lists the steps that stopped the run in plan order.

**Remarks**

Rejected and exhausted steps show Decided because their last decisions still stand.

#### Data

| Name | Type |
| --- | --- |
| State | [FlowState](#type-flowbatyr-flowstate) |
| StoppedAt | IReadOnlyList&lt;[FlowStep](#type-flowbatyr-flowstep)&gt; |

#### Computed properties

| Name | Type | Description |
| --- | --- | --- |
| Settled | bool | Whether every applicable decision is current and meets its requirements. |

<a id="type-flowbatyr-flowstate"></a>

### FlowState

The reason a run ended.

| Value | Description |
| --- | --- |
| Settled = 0 | All applicable decisions are current. |
| Waiting = 1 | A decision is due later. |
| ReturnsSpent = 2 | A revision would exceed its allowance. |
| Rejected = 3 | All work is done but a required decision failed its check. |

<a id="type-flowbatyr-flowstep"></a>

### FlowStep

[Source](../../src/FlowBatyr/FlowResult.cs)

A seat and the changed inputs that prompted it.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Fact | string |  |
| Who | string |  |
| State | [FlowStepState](#type-flowbatyr-flowstepstate) |  |
| Returns | int |  |
| Because | IReadOnlyList&lt;string&gt; |  |
| Run | Guid | The version ID of the FlowRun that reported this step. |

**Requirements for `Because`**

- C4. `FlowStep.Because` names the unseen facts that caused a repeated seat, and `FlowStep.Returns` counts the returns spent by the step.

**Requirements for `Run`**

- L2. `FlowStep.Run` is the version ID of `FlowRun` for every progress report and every step in `FlowResult.StoppedAt`. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)

<a id="type-flowbatyr-flowstepstate"></a>

### FlowStepState

The stage of a specialist's seat.

| Value | Description |
| --- | --- |
| Seated = 0 | The specialist is about to start. |
| Decided = 1 | A decision was recorded. |
| Waiting = 2 | The specialist left the decision open. |
| Interrupted = 3 | The desk was canceled. |
| Failed = 4 | The specialist failed. |
