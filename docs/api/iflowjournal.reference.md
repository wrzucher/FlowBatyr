# IFlowJournal reference

[Library API](index.md) · [Overview](iflowjournal.md)

## Operations

<a id="type-flowbatyr-iflowjournal"></a>

### IFlowJournal

[Source](../../src/FlowBatyr/IFlowJournal.cs)

Receives every specialist call that opens a desk, both direct and planned.

**Remarks**

Calls of a parallel group arrive concurrently.

<a id="type-flowbatyr-iflowjournal-startedasync"></a>

#### StartedAsync

Records the call before the specialist is invoked. A failure prevents the invocation and skips RecordAsync.

[Source](../../src/FlowBatyr/IFlowJournal.cs)

**Parameters**

| Name | Type |
| --- | --- |
| start | [CallStart](#type-flowbatyr-callstart) |

**Returns:** Task

**Requirements**

- C13. If `IFlowJournal.StartedAsync` fails, the specialist is not invoked. The call reports the error and stays canceled if the desk was canceled. — [Source](../../tests/FlowBatyr.Tests/FlowJournalRequirements.cs)

<a id="type-flowbatyr-iflowjournal-recordasync"></a>

#### RecordAsync

Records the outcome when the call ends, including failure and cancellation.

[Source](../../src/FlowBatyr/IFlowJournal.cs)

**Parameters**

| Name | Type |
| --- | --- |
| call | [Call](shared.md#type-flowbatyr-call) |

**Returns:** Task

**Requirements**

- C14. If `IFlowJournal.RecordAsync` fails, the call keeps its written versions and both errors, and its plan releases no answer. A canceled call stays canceled. — [Source](../../tests/FlowBatyr.Tests/FlowJournalRequirements.cs)

## Models

<a id="type-flowbatyr-callstart"></a>

### CallStart

[Source](../../src/FlowBatyr/IFlowJournal.cs)

An opened desk. The desk ID links it to the finished call. The run ID is null for a direct call.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| RunId | Guid? |  |
| Desk | Guid |  |
| Who | string |  |
| FlowPath | IReadOnlyList&lt;string&gt; | Names of the enclosing child flows, outermost first. Empty for the main plan and direct calls. |
