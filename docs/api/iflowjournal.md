# IFlowJournal

Receives every specialist call that opens a desk, both direct and planned.

[Library API](index.md) · [Reference](iflowjournal.reference.md)

## Operations

- [StartedAsync](iflowjournal.reference.md#type-flowbatyr-iflowjournal-startedasync) — Records the call before the specialist is invoked. A failure prevents the invocation and skips RecordAsync.

- [RecordAsync](iflowjournal.reference.md#type-flowbatyr-iflowjournal-recordasync) — Records the outcome when the call ends, including failure and cancellation.

## Models

- [CallStart](iflowjournal.reference.md#type-flowbatyr-callstart) — An opened desk. The desk ID links it to the finished call. The run ID is null for a direct call.
