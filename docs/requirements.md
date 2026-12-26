# FlowBatyr requirements

A turn is one prepared Focus scope tree. A call invokes one specialist at one desk. Only the host or the plan selects the next call. Historical observations remain available as diagnostic information.

Each test links a public member to one requirement using its identifier and exact wording. A requirement may have multiple scenarios. See the [API reference](api/index.md).

## Explicit calls, plans and review

- **C1.** Each `Flow.CallAsync` opens a new desk and records its distinct inputs and all successful writes, including withdrawals.
- **C2.** A specialist may write nothing. A completed `Call` still has its own identity and appears in the journal.
- **C3.** Failure after a write preserves its version and original exception in the call and stops later groups.
- **C4.** A missing specialist produces a failed direct call with the resolution error.
- **C5.** Explicit cancellation reaches the desk and preserves earlier writes without admitting an answer.
- **C6.** Canceling a desk or its scope stops its plan even if the specialist returns normally.
- **C7.** An unrelated cancellation exception is a failed call when the desk is still active.
- **C8.** A run canceled before it begins opens no desks and returns no answer.
- **P1.** A plan calls each listed specialist in order, including repeats, without inferring extra calls from changed inputs.
- **P2.** `CasePlan.Together` runs specialists concurrently and waits for every result. Each call is journaled when it finishes, without waiting for its peers.
- **P3.** Failure in a group retains completed peers and prevents the next group from starting.
- **P4.** Plans reject empty groups, blank roles, nonpositive attempt limits and work after a lead.
- **P5.** Calling a named specialist with a plan invokes only that role, without executing the plan.
- **L1.** A lead supplies the one non-null version written under its typed answer key, alongside any unrelated outputs.
- **L2.** A missing, withdrawn, repeated or incorrectly typed answer is rejected even when an earlier answer exists.
- **L3.** Approval must cite exactly the current draft. A rejection may request a new draft within the attempt limit.
- **L4.** Exhausted attempts keep every draft and review in the journal and release no answer.
- **L5.** Missing, null, repeated or unlinked reviews stop the plan without a retry.
- **L6.** A review of a replacement or of two different drafts cannot approve the original answer.
- **L7.** A failed or canceled reviewer cannot release an answer even after writing approval.
- **C9.** An optional `IFlowJournal` receives the start of each opened desk and its successful, failed or canceled call with the same desk ID as the caller. A call that opened no desk is not journaled.
- **P6.** The runner checks every role, including the reviewer, before starting any paid work and without creating specialists.
- **P7.** A reviewed answer cannot accumulate. Invalid plans fail before calling the author.
- **P8.** Editing the plan during a call cannot change the running sequence.
- **C10.** After a call finishes, a retained desk cannot write more facts.
- **L8.** Cancellation between drafting and review prevents review and release.
- **L9.** `Call.ReviewOf` returns the verdict for a manual draft only when its exact version was reviewed successfully.
- **C11.** A direct call canceled before starting returns a canceled result with an empty desk ID and leaves imports open.
- **C12.** Journal records of a plan carry the run ID of its `FlowResult`. A direct call has no run ID.
- **C13.** If `IFlowJournal.StartedAsync` fails, the specialist is not invoked. The call reports the error and stays canceled if the desk was canceled.
- **C14.** If `IFlowJournal.RecordAsync` fails, the call keeps its written versions and both errors, and its plan releases no answer. A canceled call stays canceled.
- **P9.** A parallel group cannot include the same role twice and a lead cannot review its own draft. Sequential calls may repeat a role.
- **P10.** `FlowResult.StoppedAt` is the failed or canceled call, the lead without a usable answer or the reviewer without an approval. In a group it is the first call in plan order that matches the final state. It is null for a settled run and for cancellation between calls.
- **P11.** `CasePlan.WithFlow` returns a copy in which a named role runs a child plan at its own scope. The original plan stays unchanged, and later edits of either plan do not reach the copy. A role already bound to a model or a flow is rejected.
- **P12.** One `Flow.RunAsync` runs child plans called alone, in a group or as a lead, at any depth. The parent continues after the child plan is settled.
- **P13.** Branches of a group advance independently. A blocked specialist in one branch does not hold back the next call of another branch.
- **P14.** A child plan that does not settle stops its parent with the same state and the same `StoppedAt`. Its peers in a group finish first.
- **P15.** Canceling a child scope cancels its plan and stops the parent as canceled.
- **P16.** A lead that is a child plan supplies the exact version its plan admitted, even if a newer version exists. A parent reviewer checks that version and needs to see it on the parent scope.
- **P17.** Before any desk opens, `Flow.RunAsync` checks the roles of the whole tree. It rejects reused child scopes, unused bindings, flows used as reviewers and child leads with a different answer key or type.
- **P18.** Journal records of child calls share the run ID and list the enclosing flow names in `FlowPath`, outermost first. A child plan opens no desk and has no record of its own.
- **P19.** `Flow.CallAsync` rejects a role bound to a child plan before opening a desk.

## V. Model displays

- **V1.** An AI specialist opens the selected cards in order and takes only projected rows, including each displayed entry of a series.
- **V2.** A selected raw fact with no projection fails the call before any request, without taking the fact.
- **V3.** The journal keeps the displayed version after another desk changes its source, and the reply cites the original version.
- **V4.** An AI specialist opens a deferred projection before sending the prompt and leaves unrelated loaders untouched.

## S. AI specialist

- **S1.** `AddAiSpecialist` with a text key sends the instruction and selected cards, requests a JSON object with a nonempty `text` field and writes that text.
- **S2.** `AddAiSpecialist<T>` requests an answer by the schema of `T` and records it as the fact `T`. The instruction defaults to the type's `[Description]`.
- **S3.** With `[Put]` on properties of `T`, `AddAiSpecialist<T>` records each marked non-null property as its own fact and does not record `T`.
- **S4.** `AddAiSpecialist<T>` puts the current values of an `[OneOf]` source into the schema, at any depth of the answer.
- **S5.** `AddAiSpecialist<T>` returns an invalid answer to the model once with the reason. Nothing is recorded before an answer is valid.
- **S6.** A second invalid answer fails the call with `AiAnswerException` and records nothing.
- **S7.** `AddAiSpecialist<T>` treats a failed `IValidatableObject` rule of `T` as an invalid answer, so a rule over several properties reaches the model as a reason.
- **S8.** `AddAiSpecialist` uses the `IChatClient` registered under the profile name by default. An absent name fails the call, and no other model is called.
- **S9.** `IAiContentSource.ToAiContent` supplies media from a typed projected card for direct requests and specialists without registering a renderer.
- **S10.** Cancellation of the desk reaches the model call, and a late answer records nothing.
- **S11.** An AI specialist never renders raw source fields or attaches media from a hidden card.
- **S12.** `AddAiSpecialist<T>` ignores a field that `T` does not have. A missing required field is an invalid answer.
- **S13.** A nullable value marked with `[Put]` can target a matching nullable fact key. A null value skips the write.
- **S14.** Invalid annotations on a nested answer prevent all split writes until the model corrects the answer.
- **S15.** A request with no displayed cards includes a short user message without reading other visible inputs.

## R. Direct AI calls and profiles

- **R1.** `AiRunner.AskAsync<T>` returns a validated answer in one attempt by default. It takes the visible projected cards and leaves all writes to the caller, including properties marked with `[Put]`.
- **R2.** `AiRunner.AskAsync` returns plain text without requesting a schema. The profile provider sees the role, attempt, actual response shape and media types of the rendered request.
- **R3.** Before each attempt the profile provider selects the client and model. The journal records the selection before sending and keeps the actual response model separately.
- **R4.** An invalid structured answer can be corrected once when enabled. A correction resolves the profile again and keeps the original cards and response schema.
- **R5.** Registered specialists and roles built from definitions use the same provider. Application data used only for profile selection stays out of the prompt and the recorded answer inputs.
- **R6.** Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client.
- **R7.** `AiRunner.AskAsync<T>` uses projected sources for `[OneOf]` constraints. Selecting cards explicitly opens deferred inputs and rejects raw facts.
- **R8.** Without an application profile provider the default profile uses the configured chat client. A named profile uses the corresponding keyed client.
- **R9.** Profile selection accepts one or two attempts per request. An unsupported limit fails before the model is called.
- **R10.** Without explicit keys, direct calls and registered specialists use current projections. Deferred inputs open only for named cards.
- **R11.** A direct request with no rendered cards fails before profile selection. An unsupported projected type reports the missing renderer.

## J. Journal of model calls

- **J1.** A registered `IAiJournal` receives every attempt with the desk ID, the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration.
- **J2.** `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one.
- **J3.** `IAiJournal` receives a failed or canceled call with its problem. The caller sees the failure and unknown usage is `null`.
- **J4.** `IAiJournal.StartedAsync` records the actual request before each model attempt. `RecordAsync` links its outcome by request ID, desk ID and attempt number, including cancellation.
- **J5.** If the second write of a split answer fails, the failed attempt and the call both retain the first recorded version.

## F. Flow definitions and YAML


- **F1.** `Flow.Build` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit.
- **F2.** `PreparedFlow.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens.
- **F3.** `AddFlowBatyrAi` supplies roles with `How` using the profile named in the definition. Other roles use the application's named specialists, including specialists that write nothing.
- **F4.** `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt.
- **F5.** A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card.
- **F6.** Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer.
- **F7.** `Several` accepts a list of allowed codes and presents the selected options in order without duplicates.
- **F8.** A model can supply several typed decisions in one answer, omitting optional decisions.
- **F9.** `Flow.Build` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles.
- **F10.** Each file-based model decision cites the exact version of `PreparedFlow.Text` even if no cards were shown. Editing another copy cannot replace the original decision's references.
- **F11.** English YAML keys describe named specialists, facts and typed fields with their own options.
- **F12.** Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards.
- **F13.** `Fields` needs a compatible typed key when the plan is built. An absent or incompatible binding reports the fact name and line.
- **F14.** `Flow.Build` rejects mixed commands, invalid review settings and a lead before the end of the plan.
- **F15.** A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision.
- **F16.** `PreparedFlow.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown.
- **F17.** `PreparedFlow.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported.
- **F18.** A model specialist refuses to use a different file's instruction even if there are no cards to display.
- **F19.** Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision.
- **F20.** A required `Several` selection needs at least one allowed option. Initial values, the schema and answer validation enforce the same minimum before any decision is written.
- **F21.** `Flow.Build` reports a role template inside a field option at its source line instead of silently dropping it.
- **F22.** The model adapter rejects a model record if deserialization loses a supplied field. No part of that answer is written.
- **F23.** `FlowFile.Read` returns a definition without resolving names, binding types, checking templates or building a plan.
- **F24.** `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines.
- **F25.** `Flow.Build` accepts a definition created in code. Application specialists can use initial values and projections without model services.
- **F26.** Unchanged definitions retain their original source text. A definition edited in code uses its own content for decisions and projections.
- **F27.** Before starting a plan, `Flow.RunAsync` checks that model roles have an adapter registered with `AddFlowBatyrAi`.
- **F28.** The shared card audience `everyone` is reserved. A specialist cannot claim that name.
