# FlowBatyrServiceCollectionExtensions reference

[Library API](index.md) · [Overview](flowbatyrservicecollectionextensions.md)

## Operations

<a id="type-flowbatyr-flowbatyrservicecollectionextensions"></a>

### FlowBatyrServiceCollectionExtensions

[Source](../../src/FlowBatyr/FlowBatyrServiceCollectionExtensions.cs)

Registers the plan runner and its specialists.

<a id="type-flowbatyr-flowbatyrservicecollectionextensions-addflowbatyr"></a>

#### AddFlowBatyr

Registers a runner and shared card definitions.

[Source](../../src/FlowBatyr/FlowBatyrServiceCollectionExtensions.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| projections | Action&lt;Projections&gt;? |

**Returns:** IServiceCollection

<a id="type-flowbatyr-flowbatyrservicecollectionextensions-addperson"></a>

#### AddPerson

Reserves the decision for a person who writes at a separate desk.

[Source](../../src/FlowBatyr/FlowBatyrServiceCollectionExtensions.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| who | string |

**Returns:** IServiceCollection
