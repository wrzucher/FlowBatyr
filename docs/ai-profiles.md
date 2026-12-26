# Asking a model at a desk

Use `FlowBatyr.Ai` with an open Focus desk. A direct call needs no plan or registered specialist. Put the question and supporting information on the desk as projected cards.

```csharp
var ai = new AiRunner(profiles, journal);
var answer = await ai.AskAsync<Offer>(desk);
await desk.PutAsync(answer); // Optional application decision.

public sealed record Offer(string Car, int Price);
```

`AskAsync(desk)` returns plain text. `AskAsync<T>(desk)` derives the response schema from `T` and validates the result, including `[OneOf]` choices from displayed sources. Both take the displayed versions on the desk. The application owns the returned value, including any properties tagged with `[Put]`. A registered specialist uses the same request path and writes decisions automatically.

## Choosing inputs

| Call | Inputs |
| --- | --- |
| `ai.AskAsync<Offer>(desk)` | Current visible projections in desk order. Raw facts and pending sources stay out. |
| `ai.AskAsync<Offer>(desk, [question, stock])` | Opens the named cards in order, loading their deferred sources. A raw fact fails before sending. |
| `ai.AskAsync<Offer>(desk, [])` | No cards. A direct request fails before selection. |

A direct call needs at least one rendered card. For a custom display type, implement `IAiContentSource` on the projected value. The same conversion works for direct requests and specialists. An unsupported type fails before selection.

```csharp
public sealed record VoiceNote(string Caption, DataContent Audio) : IAiContentSource
{
    public IReadOnlyList<AIContent> ToAiContent() => [new TextContent(Caption), Audio];
}
```

Project a `VoiceNote` onto the desk using a `FactKey<VoiceNote>`. Only the selected projection supplies model content. The source fact needs no AI dependency. Plain string and `AIContent` cards still work directly.

A direct call defaults to one attempt. Set `maxAttempts: 2` for one correction of invalid output. A registered specialist defaults to two attempts. Set `maxAttempts: 1` in `AddAiSpecialist` to disable correction. A transport, selection or write failure stops the call. The attempt limit applies to calls to `IChatClient`. The client controls any transport-level retries.

## Choosing a profile

```yaml
Specialists:
  consultant:
    How: Answer the buyer about the current offer.
    Profile: sales
```

```csharp
services.AddFlowBatyrAi();
services.AddAiSpecialist<Offer>("consultant", profile: "sales");
```

A profile name expresses a preference. The application implements `IAiProfileProvider` to choose a client and optional model ID. The call contains the specialist name, optional profile, attempt number, response shape and media types actually present. Read current business facts from the application's active turn. A child turn may differ from the root scope registered in DI.

```csharp
public sealed class SalesProfiles(Scope turn, AiProfile standard, AiProfile revision)
    : IAiProfileProvider
{
    public async Task<AiProfile> ResolveAsync(AiRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (request.Profile == "sales" && (await turn.GetAsync<Review>())?.Value is { Approved: false })
        {
            return revision;
        }

        return standard;
    }
}
```

```csharp
var profiles = new SalesProfiles(turn, new AiProfile(client), new AiProfile(reviewerClient));
var ai = new AiRunner(profiles);
var offer = await ai.AskAsync<Offer>(desk, profile: "sales");
```

Use a provider per turn when it reads live application data. For dependency injection, register `IAiProfileProvider` in the same service scope as the active turn and resolve `AiRunner` there. The [running example](../samples/Consultant/SalesProfiles.cs) checks capabilities, reads the latest review and uses clients owned by DI. The runner never disposes the selected client.

Without a custom provider the default uses the registered `IChatClient`, or a keyed client for a named profile. A missing key fails before sending. The profile controls the outgoing model ID. A null ID leaves the choice to the client. A value in `ChatOptions.ModelId` cannot override the profile.

## Tracing a correction

Each attempt resolves the profile before the journal receives `StartedAsync`. A correction keeps the original cards and schema and adds the rejected reply and validation error. Selection can change between attempts. Application data used only for selection stays out of the request and the answer's evidence.

`AiCall.RequestId` pairs the start and result of one attempt, even when the same desk makes several requests. `Profile` is the requested key, `Model` is the selected ID when known, and `ResponseModel` is the ID reported by the service. Keep `ProfileReason` safe for the journal. The direct caller's later writes are outside the attempt. A selection that fails before sending produces no model journal entry.
