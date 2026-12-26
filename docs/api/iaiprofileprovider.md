# IAiProfileProvider

Chooses a ready client and model for one request using application policy.

[Library API](index.md) · [Reference](iaiprofileprovider.reference.md)

## Operations

- [ResolveAsync](iaiprofileprovider.reference.md#type-flowbatyr-ai-iaiprofileprovider-resolveasync) — Called immediately before each attempt, including a correction.

## Models

- [AiProfile](iaiprofileprovider.reference.md#type-flowbatyr-ai-aiprofile) — The selected client owns its default model when ModelId is absent. Reason is for the journal only.

- [AiRequest](iaiprofileprovider.reference.md#type-flowbatyr-ai-airequest) — Role, optional profile name and requirements derived from the rendered request.
