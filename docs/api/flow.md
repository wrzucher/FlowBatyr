# Flow

Calls specialists at individual desks and executes explicit plans.

[Library API](index.md) · [Reference](flow.reference.md)

## Operations

- [Flow](flow.reference.md#type-flowbatyr-flow-ctor) — Calls specialists at individual desks and executes explicit plans.

- [Build](flow.reference.md#type-flowbatyr-flow-build-b21f86e6) — Builds a plan from a definition with text or option facts.

- [Build](flow.reference.md#type-flowbatyr-flow-build-ac7d0056) — Builds a plan with typed keys for facts that declare fields.

- [CallAsync](flow.reference.md#type-flowbatyr-flow-callasync-ee4cec5e) — Calls a keyed specialist once without running a plan.

- [CallAsync](flow.reference.md#type-flowbatyr-flow-callasync-4a51ee0b) — Calls just one specialist using the given plan's bindings.

- [RunAsync](flow.reference.md#type-flowbatyr-flow-runasync) — Runs the groups in order, including child flows, and evaluates the final answer, if requested.

## Models

- [FlowResult](flow.reference.md#type-flowbatyr-flowresult) — The outcome of one run, the admitted answer and the call that ended the run early, if any.

- [FlowState](flow.reference.md#type-flowbatyr-flowstate) — The reason the plan ended.
