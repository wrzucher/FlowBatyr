# Flow

Seats specialists for missing or outdated decisions.

[Library API](index.md) · [Reference](flow.reference.md)

## Operations

- [Flow](flow.reference.md#type-flowbatyr-flow-ctor) — Seats specialists for missing or outdated decisions.

- [RunAsync](flow.reference.md#type-flowbatyr-flow-runasync) — Runs until no more work can proceed. Checks required values before settlement.

- [KeepAsync](flow.reference.md#type-flowbatyr-flow-keepasync) — Keeps decisions current until the caller or the scope cancels.

## Models

- [FlowResult](flow.reference.md#type-flowbatyr-flowresult) — Lists the steps that stopped the run in plan order.

- [FlowState](flow.reference.md#type-flowbatyr-flowstate) — The reason a run ended.

- [FlowStep](flow.reference.md#type-flowbatyr-flowstep) — A seat and the changed inputs that prompted it.

- [FlowStepState](flow.reference.md#type-flowbatyr-flowstepstate) — The stage of a specialist's seat.
