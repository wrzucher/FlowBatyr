# IAiJournal reference

[Library API](index.md) · [Overview](iaijournal.md)

## Operations

<a id="type-flowbatyr-ai-iaijournal"></a>

### IAiJournal

[Source](../../src/FlowBatyr.Ai/AiCall.cs)

Receives one record for each model attempt.

<a id="type-flowbatyr-ai-iaijournal-startedasync"></a>

#### StartedAsync

Records the request before sending it to the model.

[Source](../../src/FlowBatyr.Ai/AiCall.cs)

**Parameters**

| Name | Type |
| --- | --- |
| call | [AiCall](#type-flowbatyr-ai-aicall) |

**Returns:** Task

**Requirements**

- J4. `IAiJournal.StartedAsync` records the actual request before each model attempt. `RecordAsync` links its outcome by request ID, desk ID and attempt number, including cancellation. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- R3. Before each attempt the profile provider selects the client and model. The journal records the selection before sending and keeps the actual response model separately. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)

<a id="type-flowbatyr-ai-iaijournal-recordasync"></a>

#### RecordAsync

Records the call even when the desk was canceled.

[Source](../../src/FlowBatyr.Ai/AiCall.cs)

**Parameters**

| Name | Type |
| --- | --- |
| call | [AiCall](#type-flowbatyr-ai-aicall) |

**Returns:** Task

**Requirements**

- J1. A registered `IAiJournal` receives every attempt with the desk ID, the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J1. A registered `IAiJournal` receives every attempt with the desk ID, the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J3. `IAiJournal` receives a failed or canceled call with its problem. The caller sees the failure and unknown usage is `null`. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J3. `IAiJournal` receives a failed or canceled call with its problem. The caller sees the failure and unknown usage is `null`. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- V3. The journal keeps the displayed version after another desk changes its source, and the reply cites the original version.

## Models

<a id="type-flowbatyr-ai-aicall"></a>

### AiCall

[Source](../../src/FlowBatyr.Ai/AiCall.cs)

The input, reply and recorded facts of one model attempt.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Desk | Guid |  |
| Who | string |  |
| Model | string? |  |
| Cards | IReadOnlyList&lt;Card&gt; |  |
| Messages | IReadOnlyList&lt;ChatMessage&gt; |  |
| Options | ChatOptions |  |
| Attempt | int |  |
| Answer | string? |  |
| Usage | UsageDetails? |  |
| Duration | TimeSpan |  |
| Problem | string? |  |
| Decisions | IReadOnlyList&lt;Fact&gt; |  |
| State | [CallState](shared.md#type-flowbatyr-callstate)? |  |
| RequestId | Guid | Identifies this request across its start and completion records. |
| Profile | string? | Gets the profile key requested by the caller. |
| ProfileReason | string? | Gets the selection reason reported by the profile provider. |
| ResponseModel | string? | Gets the model ID reported by the response, if supplied. |

**Requirements for `Decisions`**

- J2. `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J5. If the second write of a split answer fails, the failed attempt and the call both retain the first recorded version. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
