# Requirements (0.1)

Each test covers one requirement. A requirement can have several tests for distinct scenarios. The test's `<summary>` is the requirement's ID and text, word for word. Use `[Requirement<T>(nameof(T.Member))]` to link it to the public member. Adding or changing a requirement requires the owner's approval.

FlowBatyr decides who works next and seats them at a [FocusBatyr](https://github.com/wrzucher/FocusBatyr) desk. Focus keeps the facts, the authors, what each author saw, and staleness. Flow keeps no memory of its own: it reads what is decided from the scope every time.

Words used below

- **Plan** means the ordered steps of a `CasePlan`.
- **Step** means one fact to decide and the specialist who decides it.
- **Row** means the steps added by one `AtOnce`. Any other step is a row of its own.
- **Specialist** means a Focus `ISpecialist`: code, a model, or a person, addressed by name.
- **Settled step** means a step whose condition does not hold, or whose fact is recorded and not outdated.
- **Seat** means one call of `ISpecialist.DecideAsync` with a new desk.
- **Return** means a repeated seat caused by a fact from the same or a later row. A repeated seat caused by an earlier row or by an author outside the plan is a **refresh**.
- **Card** means a fact as one specialist reads it, in words.

## Public API

```text
FlowBatyr                                       depends on FocusBatyr
CasePlan
    CasePlan Decide<T>(who)
    CasePlan Decide(fact, who, specialist?)     specialist: Func<IServiceProvider, ISpecialist>
    CasePlan AtOnce(steps)                      steps: Action<CasePlan>
    CasePlan When<T>(condition)
    CasePlan When<T>(fact, condition)
    CasePlan Returns(count)
    CasePlan Require<T>(condition)
    CasePlan Require<T>(fact, condition)
Flow
    FlowResult RunAsync(plan, scope, progress?, ct?)
    KeepAsync(plan, scope, progress?, ct?)
FlowResult
    FlowState State                             Settled, Waiting, ReturnsSpent, Rejected
    IReadOnlyList<FlowStep> StoppedAt           who and which fact the plan stopped at, in plan order
    bool Settled
FlowRun                                         marker on the current scope, identified by its fact version ID
FlowStep                                        what IProgress<FlowStep> receives
    Guid Run                                    version ID of the run marker
    Fact, Who, State, Returns, Because          State: Seated, Decided, Waiting, Interrupted, Failed
Projections
    Projections Show<T>(who, card)              card: Func<T, string?>
    Projections Show<T>(fact, who, card)
    IReadOnlyList<Card> Render(who, facts)
Card
    Fact, Text
services.AddFlowBatyr(projections?)             projections: Action<Projections>
services.AddPerson(who)

FlowBatyr.Ai                                    depends on FlowBatyr, Microsoft.Extensions.AI.Abstractions
services.AddAiSpecialist<T>(who, instruction?, model?, options?)
services.AddAiSpecialist(who, fact, instruction?, model?, options?)
services.AddAiContent<T>(contents)              contents: Func<T, IEnumerable<AIContent>>
[Put]
IAiJournal
    RecordAsync(AiCall call)
AiCall
    Who, Model, Cards, Messages, Options, Attempt, Answer, Usage, Duration, Problem, Decisions
AiAnswerException

FlowBatyr.Files                                 depends on FlowBatyr.Ai, YamlDotNet
FlowFile
    static FlowFile Read(text, floors...)
    CasePlan Plan
    Projections Projections
    string Text
    OpenAsync(scope)
    static FactKey<string> TextFact
FlowFileException
    IReadOnlyList<FlowFileError> Errors         Line, Message
```

Limits of the promise

- Run replacement works within one process on a shared Focus scope. The latest marker saved there wins. Specialists must await their work. Cancellation cannot recall a save already in progress. An older save can land last. If its recorded question changed, the answer is outdated. To exclude late saves, cancel and await the previous call before starting the next one.
- Reserve the name `FlowRun` for Flow. Do not declare it on a shared floor or expose it to specialists.
- A plan ends when its specialists finish, outside changes stop, and a specialist causes no writes outside the plan. A specialist who has an outsider rewrite an input on every seat can keep a plan busy forever.
- Focus never counts an author's own writes as unseen. When one step depends on another, the two need specialists with different names.
- A verdict and a remark are two facts. A single fact for both would make an approval return the answer it approved.
- A fact gathered earlier stays recorded when its step is switched off later.
- Flow sends nothing. The application sends the version the verdict was based on.

## P. Plan and run

- **P1.** `Flow.RunAsync` seats the specialists of a `CasePlan` in plan order, each at a new desk opened under the specialist's name, and returns `Settled` when every step is settled and every `CasePlan.Require` holds.
- **P2.** `Flow.RunAsync` skips a step whose decision is recorded and not outdated, so a second run over a settled plan seats nobody.
- **P3.** `Flow.RunAsync` treats a recorded `null` as a decision.
- **P4.** `CasePlan.When` skips a step while its condition does not hold. An absent fact and a `null` value do not satisfy a condition.
- **P5.** `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold.
- **P6.** `CasePlan.When` with a `FactKey<T>` reads the named fact.
- **P7.** `Flow.RunAsync` settles a plan whose remaining steps are switched off by `CasePlan.When`, leaving their facts absent.
- **P8.** `Flow.RunAsync` seats the specialist supplied to `CasePlan.Decide` with the plan, and otherwise the keyed `ISpecialist` registered under the step's name.
- **P9.** `Flow.RunAsync` throws before seating anybody when a specialist of the plan is not registered. The message names the specialist and the fact.
- **P10.** One `CasePlan` can run on many scopes at the same time.
- **P11.** `Flow.RunAsync` on a reopened scope continues from the recorded decisions, so a run interrupted by a failure or a restart does not repeat finished steps.
- **P12.** `CasePlan.Decide` rejects a second step for the same fact, so every fact has one place in the plan.

## L. Lifetime of a run

- **L1.** `Flow.RunAsync` records a new `FlowRun` on the scope it starts on. A run on another floor does not replace it.
- **L2.** `FlowStep.Run` is the version ID of `FlowRun` for every progress report and every step in `FlowResult.StoppedAt`.
- **L3.** A newer `FlowRun` on the same scope cancels the desks of the previous run. The previous call throws `OperationCanceledException`.
- **L4.** A run that finds a different `FlowRun` when it starts watching the scope gives up before seating anyone.
- **L5.** Replacing a run does not hide a failure thrown by a specialist.
- **L6.** `FlowRun` stays off specialist desks. Starting again keeps current decisions and their spent returns.
- **L7.** `Flow.KeepAsync` keeps the same `FlowRun` through every refresh.
- **L8.** An idle `Flow.KeepAsync` throws `OperationCanceledException` when another run replaces it and does not start again.
- **L9.** A new `Flow.RunAsync` retires a busy `Flow.KeepAsync` and takes over the remaining work.
- **L10.** `FlowRun` is reserved. A plan cannot decide it or use it as a condition.
- **L11.** A `FlowFile` cannot declare a fact named `FlowRun`.
- **L12.** `Flow.RunAsync` checks its marker before returning a result, even if Focus has not yet notified the previous run of its replacement.

## A. Steps at once

- **A1.** `CasePlan.AtOnce` seats the unsettled steps of its row together, and the next row starts after all of them have finished.
- **A2.** After one specialist of an `AtOnce` row fails, `Flow.RunAsync` lets the others finish, keeps their decisions, and throws the failure.

## R. Returns and refreshes

- **R1.** When a later step records a fact that an earlier decision has not seen, `Flow.RunAsync` seats the earlier author again. The new decision is based on that fact.
- **R2.** After the number of returns allowed by `CasePlan.Returns`, `Flow.RunAsync` stops with `ReturnsSpent` and names the step in `FlowResult.StoppedAt`. The last decision and the last remark stay recorded.
- **R3.** A step without `CasePlan.Returns` allows no return, so a plan that never agrees always ends.
- **R4.** A change made outside the plan or in an earlier row refreshes a decision without spending a return, and starts the count of that step again, even when a remark arrives together with it.
- **R5.** When an input changes while a specialist works, `Flow.RunAsync` seats the specialist again with the new input. The interrupted seat records nothing and spends no return.
- **R6.** A verdict recorded for an earlier version of an answer does not settle the plan: `Flow.RunAsync` has the current version checked before it returns `Settled`.
- **R7.** An old remark that the current answer has already seen causes no further return.
- **R8.** Returns spent before the scope was reopened still count. `Flow.RunAsync` finds them in the recorded history when the remark was based on the decision it returned.
- **R9.** An `OperationCanceledException` thrown by a specialist whose desk was not canceled is a failure of that specialist, and nobody is seated again because of it.
- **R10.** `CasePlan.Require` names the value a decision must have for the plan to settle. When nothing is left to do and the value is different, `Flow.RunAsync` returns `Rejected` with that step in `FlowResult.StoppedAt`, even if the rejected answer was written or edited outside the plan.
- **R11.** A step switched off by `CasePlan.When` is not checked by its `CasePlan.Require`. `ReturnsSpent` and `Waiting` win over `Rejected`.

## W. Waiting for a person or a long job

- **W1.** When a specialist finishes without recording the step's fact, `Flow.RunAsync` returns `Waiting` with the fact and the specialist in `FlowResult.StoppedAt`. Later rows are not seated.
- **W2.** `AddPerson` registers a specialist who decides later at their own desk. After the decision is recorded, `Flow.RunAsync` continues with the next row.
- **W3.** Replacing a model with a person under the same name changes neither the plan nor the other specialists.
- **W4.** When the inputs of a person's decision change, `Flow.RunAsync` returns `Waiting` for a new decision and keeps the old one recorded.

## C. Cancellation and progress

- **C1.** Canceling the caller's token cancels the desks of everyone seated by `Flow.RunAsync`, and the call throws `OperationCanceledException`.
- **C2.** Canceling the scope ends `Flow.RunAsync` with `OperationCanceledException`, and nothing is recorded after it.
- **C3.** `Flow.RunAsync` reports each seat to `IProgress<FlowStep>` before the specialist starts and after the specialist finishes, with the fact, the name, and the outcome.
- **C4.** `FlowStep.Because` names the unseen facts that caused a repeated seat, and `FlowStep.Returns` counts the returns spent by the step.

## K. Keeping decisions fresh

- **K1.** `Flow.KeepAsync` settles the plan and refreshes it after each change made outside the plan, until its token or its scope is canceled.
- **K2.** `Flow.KeepAsync` seats only the specialists affected by a change. A write that is on nobody's desk seats nobody.
- **K3.** `Flow.KeepAsync` whose plan spent its returns seats nobody until a change arrives from outside the plan.
- **K4.** `Flow.KeepAsync` continues when the decision it waits for is recorded, even if no other specialist sees that fact.
- **K5.** `Flow.KeepAsync` takes into account the latest state of every change that arrives while the plan runs.
- **K6.** `Flow.KeepAsync` throws the failure of a specialist to its caller. Calling it again continues from the recorded decisions.
- **K7.** Canceling the caller's token ends `Flow.KeepAsync` with `OperationCanceledException`. Canceling its scope ends it normally.
- **K8.** `Flow.KeepAsync` seats a waiting specialist again when an input they took changes, including an input that was absent. A job whose data arrives later finishes this way.

## V. Projections

- **V1.** `Projections.Render` gives each specialist their own words for the same fact.
- **V2.** `Projections.Render` leaves out a card whose projection returns `null`.
- **V3.** `Projections.Render` shows a fact without a projection as its name and its value.
- **V4.** `Projections.Render` keeps the order of the facts it is given and renders each item of an accumulating fact as its own card.
- **V5.** `Projections.Render` over `Fact.BasedOn` shows what the author read, after the facts have changed.
- **V6.** `Projections.Show` rejects a second projection of the same fact for the same specialist.

## S. AI specialist

- **S1.** `AddAiSpecialist` with a text fact sends the instruction and the specialist's cards to the model and records the reply as that fact.
- **S2.** `AddAiSpecialist<T>` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`.
- **S3.** With `[Put]` on properties of `T`, `AddAiSpecialist<T>` records each marked non-null property as its own fact and does not record `T`.
- **S4.** `AddAiSpecialist<T>` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer.
- **S5.** `AddAiSpecialist<T>` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid.
- **S6.** A second invalid answer throws `AiAnswerException` with the reason and records nothing.
- **S7.** `AddAiSpecialist<T>` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason.
- **S8.** `AddAiSpecialist` uses the `IChatClient` registered under the model name. An absent name throws, and no other model is called.
- **S9.** `AddAiContent<T>` sends the contents of a fact, such as audio or an image, to the model together with its card.
- **S10.** Cancellation of the desk reaches the model call, and a late answer records nothing.
- **S11.** `AddAiSpecialist` reads its cards through the registered `Projections`.
- **S12.** `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer.

## J. Journal of model calls

- **J1.** A registered `IAiJournal` receives every attempt with the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.
- **J2.** `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one.
- **J3.** `IAiJournal` receives a failed or canceled call with its problem, and the failure still reaches the caller. Unknown usage is `null`.

## F. A plan in a file

- **F1.** `FlowFile.Read` turns a YAML text into a `CasePlan` that `Flow` runs like a plan written in C#: order, rows, conditions, and returns.
- **F2.** `FlowFile.OpenAsync` describes the facts of the file on a scope and records the values written in the file.
- **F3.** A specialist with an instruction in the file is an AI specialist. One without an instruction is taken from the application's registrations, so code and people take part by name.
- **F4.** A specialist sees a fact of a `FlowFile` only when the file gives them words for it. Words inside a chosen option replace the general ones.
- **F5.** A `FlowFile` projection can use the value, its fields, and the words shown to another specialist. A reference to a card that specialist does not have hides the card.
- **F6.** The options of a `FlowFile` fact and of its fields limit the model's answer and are listed in its instruction.
- **F7.** A `FlowFile` fact can hold several options, and a condition holds when the option is among them, so one specialist can choose what the others gather.
- **F8.** One specialist of a `FlowFile` records all its facts in one answer. A fact marked as optional can be left out.
- **F9.** `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle.
- **F10.** The text of a `FlowFile` is an input of every AI decision made from it. Reading that text again with `Fact.BasedOn` renders the desk as the author saw it, after the file has changed.
- **F11.** The words of the format can be written in English or in Russian.
- **F12.** Two `FlowFile` plans with the same names of specialists and facts run at the same time without affecting each other.
- **F13.** Steps of one row in a `FlowFile` can each have their own conditions, so a specialist chooses which of the others gather at once.
- **F14.** A `FlowFile` step can name the option its fact must have for the plan to settle.
