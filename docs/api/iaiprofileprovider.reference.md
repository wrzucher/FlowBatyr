# IAiProfileProvider reference

[Library API](index.md) · [Overview](iaiprofileprovider.md)

## Operations

<a id="type-flowbatyr-ai-iaiprofileprovider"></a>

### IAiProfileProvider

Chooses a ready client and model for one request using application policy.

<a id="type-flowbatyr-ai-iaiprofileprovider-resolveasync"></a>

#### ResolveAsync

Called immediately before each attempt, including a correction.

**Parameters**

| Name | Type |
| --- | --- |
| request | [AiRequest](#type-flowbatyr-ai-airequest) |
| ct | CancellationToken |

**Returns:** Task&lt;[AiProfile](#type-flowbatyr-ai-aiprofile)&gt;

**Requirements**

- R4. An invalid structured answer can be corrected once when enabled. A correction resolves the profile again and keeps the original cards and response schema. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R4. An invalid structured answer can be corrected once when enabled. A correction resolves the profile again and keeps the original cards and response schema. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R5. Registered specialists and roles built from definitions use the same provider. Application data used only for profile selection stays out of the prompt and the recorded answer inputs. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R6. Concurrent turns can use separate profile providers for the same role. A canceled or failed profile selection never sends the request to another client. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)
- R8. Without an application profile provider the default profile uses the configured chat client. A named profile uses the corresponding keyed client. — [Source](../../tests/FlowBatyr.Tests/ProfileRequirements.cs)

## Models

<a id="type-flowbatyr-ai-aiprofile"></a>

### AiProfile

[Source](../../src/FlowBatyr.Ai/AiProfile.cs)

The selected client owns its default model when ModelId is absent. Reason is for the journal only.

#### Data

| Name | Type |
| --- | --- |
| Client | IChatClient |
| ModelId | string? |
| Reason | string? |

<a id="type-flowbatyr-ai-airequest"></a>

### AiRequest

[Source](../../src/FlowBatyr.Ai/AiProfile.cs)

Role, optional profile name and requirements derived from the rendered request.

#### Data

| Name | Type |
| --- | --- |
| Who | string |
| Profile | string? |
| Attempt | int |
| Structured | bool |
| MediaTypes | IReadOnlyList&lt;string&gt; |
