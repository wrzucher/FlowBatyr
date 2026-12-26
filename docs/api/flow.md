# Flow

Calls specialists at individual desks and executes explicit plans.

[Library API](index.md) · [Reference](flow.reference.md)

## Operations

- [Flow](flow.reference.md#type-flowbatyr-flow-ctor) — Calls specialists at individual desks and executes explicit plans.

- [Build](flow.reference.md#type-flowbatyr-flow-build-b21f86e6) — Builds a plan from a definition with text or option facts.

- [Build](flow.reference.md#type-flowbatyr-flow-build-ac7d0056) — Builds a plan with typed keys for facts that declare fields.

- [CallAsync](flow.reference.md#type-flowbatyr-flow-callasync-ee4cec5e) — Calls a keyed specialist once without running a plan.

- [CallAsync](flow.reference.md#type-flowbatyr-flow-callasync-4a51ee0b) — Calls just one specialist using the given plan's bindings.

- [RunAsync](flow.reference.md#type-flowbatyr-flow-runasync) — Runs the groups in order and evaluates the final answer, if requested.

## Models

- [Call](flow.reference.md#type-flowbatyr-call) — An invocation with its exact observations, committed versions and optional exception.

- [FlowResult](flow.reference.md#type-flowbatyr-flowresult) — The calls in plan order and the admitted answer, if any.

- [FlowState](flow.reference.md#type-flowbatyr-flowstate) — The reason the plan ended.

- [Review](flow.reference.md#type-flowbatyr-review) — A decision about the draft cited by this fact's direct inputs.

- [FactRef](flow.reference.md#type-focusbatyr-factref) — Identifies one version, or a named empty slot when the ID is empty.
