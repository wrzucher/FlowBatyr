# AiServices reference

[Library API](index.md) · [Overview](aiservices.md)

## Operations

<a id="type-flowbatyr-ai-aiservices"></a>

### AiServices

[Source](../../src/FlowBatyr.Ai/AiServices.cs)

Registers model specialists and media on their desks.

<a id="type-flowbatyr-ai-aiservices-addflowbatyrai"></a>

#### AddFlowBatyrAi

Enables model specialists declared in a flow definition.

[Source](../../src/FlowBatyr.Ai/AiServices.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |

**Returns:** IServiceCollection

<a id="type-flowbatyr-ai-aiservices-addaispecialist-b28bff3c"></a>

#### AddAiSpecialist&lt;T&gt;

Asks for a structured decision. The type description supplies the default instruction.

[Source](../../src/FlowBatyr.Ai/AiServices.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| who | string |
| instruction | string? |
| profile | string? |
| options | ChatOptions? |
| cards | IReadOnlyList&lt;FactKey&gt;? |
| maxAttempts | int |

**Returns:** IServiceCollection

<a id="type-flowbatyr-ai-aiservices-addaispecialist-c9a7ca1e"></a>

#### AddAiSpecialist

Asks for a text decision under the given key.

[Source](../../src/FlowBatyr.Ai/AiServices.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| who | string |
| fact | FactKey&lt;string&gt; |
| instruction | string? |
| profile | string? |
| options | ChatOptions? |
| cards | IReadOnlyList&lt;FactKey&gt;? |
| maxAttempts | int |

**Returns:** IServiceCollection

<a id="type-flowbatyr-ai-aiservices-addaicontent"></a>

#### AddAiContent&lt;T&gt;

Renders a projected card of type T as model content.

[Source](../../src/FlowBatyr.Ai/AiServices.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| contents | Func&lt;T?, IEnumerable&lt;AIContent&gt;&gt; |

**Returns:** IServiceCollection
