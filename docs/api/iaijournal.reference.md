# IAiJournal reference

[Library API](index.md) · [Overview](iaijournal.md)

## Operations

<a id="type-flowbatyr-ai-iaijournal"></a>

### IAiJournal

Receives one record for each model attempt.

<a id="type-flowbatyr-ai-iaijournal-recordasync"></a>

#### RecordAsync

Records the call even when the desk was canceled.

**Parameters**

| Name | Type |
| --- | --- |
| call | [AiCall](#type-flowbatyr-ai-aicall) |

**Returns:** Task

**Requirements**

- J1. A registered `IAiJournal` receives every attempt with the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J1. A registered `IAiJournal` receives every attempt with the name, the model, the cards, the exact messages, the request options with the schema, the raw answer, the usage, and the duration. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J3. `IAiJournal` receives a failed or canceled call with its problem, and the failure still reaches the caller. Unknown usage is `null`. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
- J3. `IAiJournal` receives a failed or canceled call with its problem, and the failure still reaches the caller. Unknown usage is `null`. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)

## Models

<a id="type-flowbatyr-ai-aicall"></a>

### AiCall

[Source](../../src/FlowBatyr.Ai/AiCall.cs)

The input, reply and recorded facts of one model attempt.

#### Data

| Name | Type |
| --- | --- |
| Who | string |
| Model | string? |
| Cards | IReadOnlyList&lt;[Card](shared.md#type-flowbatyr-card)&gt; |
| Messages | IReadOnlyList&lt;ChatMessage&gt; |
| Options | ChatOptions |
| Attempt | int |
| Answer | string? |
| Usage | UsageDetails? |
| Duration | TimeSpan |
| Problem | string? |
| Decisions | IReadOnlyList&lt;Fact&gt; |

**Requirements for `Decisions`**

- J2. `AiCall.Decisions` lists the facts recorded from an accepted answer. `AiCall.Problem` holds the reason of a rejected one. — [Source](../../tests/FlowBatyr.Tests/JournalRequirements.cs)
