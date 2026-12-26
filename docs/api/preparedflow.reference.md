# PreparedFlow reference

[Library API](index.md) · [Overview](preparedflow.md)

## Operations

<a id="type-flowbatyr-preparedflow"></a>

### PreparedFlow

[Source](../../src/FlowBatyr/PreparedFlow.cs)

A validated plan with the imports and projections needed to open a turn.

<a id="type-flowbatyr-preparedflow-openasync-0beb9c08"></a>

#### OpenAsync

Prepares imports and projections on an opened turn before its first desk.

[Source](../../src/FlowBatyr/PreparedFlow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| scope | Scope |

**Returns:** Task

**Requirements**

- F16. `PreparedFlow.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F17. `PreparedFlow.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F2. `PreparedFlow.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-preparedflow-openasync-ed669bf4"></a>

#### OpenAsync

Opens a path in one run and imports initial values on the corresponding floors.

[Source](../../src/FlowBatyr/PreparedFlow.cs)

**Parameters**

| Name | Type |
| --- | --- |
| root | Scope |
| path | IFloor[] |

**Returns:** Task&lt;Scope&gt;

**Requirements**

- F16. `PreparedFlow.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F17. `PreparedFlow.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F2. `PreparedFlow.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-preparedflow-plan"></a>

#### Plan

The plan can run on any turn prepared for this definition.

[Source](../../src/FlowBatyr/PreparedFlow.cs)

**Returns:** CasePlan

<a id="type-flowbatyr-preparedflow-text"></a>

#### Text

The original source or the serialized definition when created or changed in code.

[Source](../../src/FlowBatyr/PreparedFlow.cs)

**Returns:** string

**Requirements**

- F26. Unchanged definitions retain their original source text. A definition edited in code uses its own content for decisions and projections. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F10. Each file-based model decision cites the exact version of `PreparedFlow.Text` even if no cards were shown. Editing another copy cannot replace the original decision's references. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-preparedflow-textfact"></a>

#### TextFact

The version of the definition used by a model decision.

[Source](../../src/FlowBatyr/PreparedFlow.cs)

**Returns:** FactKey&lt;string&gt;
