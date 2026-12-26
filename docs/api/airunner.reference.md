# AiRunner reference

[Library API](index.md) · [Overview](airunner.md)

## Operations

<a id="type-flowbatyr-ai-airunner"></a>

### AiRunner

[Source](../../src/FlowBatyr.Ai/AiRunner.cs)

Asks a model using projected cards from an existing desk.

<a id="type-flowbatyr-ai-airunner-ctor"></a>

#### AiRunner

Creates a runner for direct requests using the supplied profile provider.

[Source](../../src/FlowBatyr.Ai/AiRunner.cs)

**Parameters**

| Name | Type |
| --- | --- |
| profiles | IAiProfileProvider |
| journal | IAiJournal? |

<a id="type-flowbatyr-ai-airunner-askasync-9d4a4087"></a>

#### AskAsync&lt;T&gt;

Returns a validated structured reply without writing facts, even for properties marked with Put.

[Source](../../src/FlowBatyr.Ai/AiRunner.cs)

**Parameters**

| Name | Type |
| --- | --- |
| desk | Desk |
| cards | IReadOnlyList&lt;FactKey&gt;? |
| maxAttempts | int |
| profile | string? |

**Returns:** Task&lt;T?&gt;

**Remarks**

Supply the task on the desk. Omit cards to use current projections, or name cards to load deferred inputs. Set maxAttempts to two to allow one correction.

**Requirements**

- R1. `AiRunner.AskAsync<T>` returns a validated answer in one attempt by default. It takes the visible projected cards and leaves all writes to the caller, including properties marked with `[Put]`. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R2. `AiRunner.AskAsync` returns plain text without requesting a schema. The profile provider sees the role, attempt, actual response shape and media types of the rendered request. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- S9. `IAiContentSource.ToAiContent` supplies media from a typed projected card for direct requests and specialists without registering a renderer. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R7. `AiRunner.AskAsync<T>` uses projected sources for `[OneOf]` constraints. Selecting cards explicitly opens deferred inputs and rejects raw facts. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R9. Profile selection accepts one or two attempts per request. An unsupported limit fails before the model is called. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R11. A direct request with no rendered cards fails before profile selection. An unsupported projected type reports the missing renderer. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)

<a id="type-flowbatyr-ai-airunner-askasync-d8c3bbfb"></a>

#### AskAsync

Returns a plain text reply without requesting a schema or writing facts.

[Source](../../src/FlowBatyr.Ai/AiRunner.cs)

**Parameters**

| Name | Type |
| --- | --- |
| desk | Desk |
| cards | IReadOnlyList&lt;FactKey&gt;? |
| maxAttempts | int |
| profile | string? |

**Returns:** Task&lt;string&gt;

**Remarks**

Omit cards to use current projections. Set maxAttempts to two to allow one correction.

**Requirements**

- R1. `AiRunner.AskAsync<T>` returns a validated answer in one attempt by default. It takes the visible projected cards and leaves all writes to the caller, including properties marked with `[Put]`. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R2. `AiRunner.AskAsync` returns plain text without requesting a schema. The profile provider sees the role, attempt, actual response shape and media types of the rendered request. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- S9. `IAiContentSource.ToAiContent` supplies media from a typed projected card for direct requests and specialists without registering a renderer. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R7. `AiRunner.AskAsync<T>` uses projected sources for `[OneOf]` constraints. Selecting cards explicitly opens deferred inputs and rejects raw facts. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R9. Profile selection accepts one or two attempts per request. An unsupported limit fails before the model is called. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
- R11. A direct request with no rendered cards fails before profile selection. An unsupported projected type reports the missing renderer. — [Source](../../tests/FlowBatyr.Tests/RunnerRequirements.cs)
