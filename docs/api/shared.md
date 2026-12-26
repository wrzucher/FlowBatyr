# Shared models

[Library API](index.md)

## Models

<a id="type-flowbatyr-call"></a>

### Call

[Source](../../src/FlowBatyr/FlowResult.cs)

An invocation with its exact observations, committed versions and optional exception.

**Remarks**

The desk ID is empty if no desk was opened. The run ID is null for a direct call.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Desk | Guid |  |
| Who | string |  |
| State | [CallState](#type-flowbatyr-callstate) |  |
| Taken | IReadOnlyList&lt;[FactRef](#type-focusbatyr-factref)&gt; |  |
| Written | IReadOnlyList&lt;Fact&gt; |  |
| Error | Exception? |  |
| RunId | Guid? |  |
| FlowPath | IReadOnlyList&lt;string&gt; | Names of the enclosing child flows, outermost first. Empty for the main plan and direct calls. |

**Requirements for `FlowPath`**

- P18. Journal records of child calls share the run ID and list the enclosing flow names in `FlowPath`, outermost first. A child plan opens no desk and has no record of its own. — [Source](../../tests/FlowBatyr.Tests/NestedPlanRequirements.cs)

<a id="type-flowbatyr-call-reviewof"></a>

#### ReviewOf

Returns the single review of this exact draft from a successful call, or null.

[Source](../../src/FlowBatyr/FlowResult.cs)

**Parameters**

| Name | Type |
| --- | --- |
| draft | Fact |

**Returns:** [Review](#type-flowbatyr-review)?

**Requirements**

- L9. `Call.ReviewOf` returns the verdict for a manual draft only when its exact version was reviewed successfully.

<a id="type-flowbatyr-callstate"></a>

### CallState

The outcome of a single specialist invocation.

| Value | Description |
| --- | --- |
| Completed = 0 | The specialist returned normally. |
| Failed = 1 | Resolution or execution failed. |
| Canceled = 2 | The desk, its scope or the caller canceled this invocation. |

<a id="type-flowbatyr-carddefinition"></a>

### CardDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

Text shown to a named specialist or to everyone.

#### Data

| Name | Type |
| --- | --- |
| Who | string |
| Text | string |
| Line | int |

<a id="type-flowbatyr-factdefinition"></a>

### FactDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

A fact source, its possible values and its audience.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Name | string |  |
| Line | int |  |
| By | string? | Specialist responsible for this decision. |
| From | string? | Application source that supplies the value. |
| Value | IReadOnlyList&lt;string&gt;? | Initial constant, with one element for a scalar. |
| Lives | string? | Floor alias for facts shared across child scopes. |
| Accumulates | bool | Keep every version available to the desk. |
| Optional | bool | Allow the specialist to omit this decision. |
| Several | bool | Accept a list of option codes. |
| Fields | IReadOnlyList&lt;string&gt; | Public property names of a typed record. |
| Seen | IReadOnlyList&lt;[CardDefinition](#type-flowbatyr-carddefinition)&gt; | Card templates by audience. |
| Options | IReadOnlyList&lt;[OptionDefinition](#type-flowbatyr-optiondefinition)&gt; | Permitted values for this fact. |
| FieldOptions | IReadOnlyList&lt;[FieldOptions](#type-flowbatyr-fieldoptions)&gt; | Constraints on individual record fields. |

<a id="type-flowbatyr-fieldoptions"></a>

### FieldOptions

[Source](../../src/FlowBatyr/FlowDefinition.cs)

Allowed values for one field of a record.

#### Data

| Name | Type |
| --- | --- |
| Field | string |
| Options | IReadOnlyList&lt;[OptionDefinition](#type-flowbatyr-optiondefinition)&gt; |
| Line | int |

<a id="type-flowbatyr-floordefinition"></a>

### FloorDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

A local name for a floor type supplied by the application.

#### Data

| Name | Type |
| --- | --- |
| Name | string |
| TypeName | string |
| Line | int |

<a id="type-flowbatyr-flowdefinition"></a>

### FlowDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

A portable description of a flow. Build it before opening a turn.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Floors | IReadOnlyList&lt;[FloorDefinition](#type-flowbatyr-floordefinition)&gt; | Floor aliases resolved against the application types supplied to Build. |
| Specialists | IReadOnlyList&lt;[SpecialistDefinition](#type-flowbatyr-specialistdefinition)&gt; | Named roles available to the plan. |
| Facts | IReadOnlyList&lt;[FactDefinition](#type-flowbatyr-factdefinition)&gt; | Sources and decisions in card display order. |
| Plan | IReadOnlyList&lt;[PlanCommand](#type-flowbatyr-plancommand)&gt; | Calls in execution order, optionally ending with a lead. |

<a id="type-flowbatyr-flowerror"></a>

### FlowError

[Source](../../src/FlowBatyr/FlowError.cs)

A problem in the source. Line zero denotes a definition supplied without locations.

#### Data

| Name | Type |
| --- | --- |
| Line | int |
| Message | string |

<a id="type-flowbatyr-optiondefinition"></a>

### OptionDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

A value with a description and optional cards.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Code | string |  |
| Hint | string |  |
| Line | int |  |
| Seen | IReadOnlyList&lt;[CardDefinition](#type-flowbatyr-carddefinition)&gt; | Card templates by audience. |

<a id="type-flowbatyr-plancommand"></a>

### PlanCommand

[Source](../../src/FlowBatyr/FlowDefinition.cs)

One call, parallel group or final lead in a plan.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Call | string? | One specialist to call. |
| Together | IReadOnlyList&lt;string&gt;? | Independent specialists to run in parallel. |
| Lead | string? | Author of the final answer. |
| Answer | string? | Required fact to return on success. |
| Reviewer | string? | Optional reviewer of the current draft. |
| Attempts | int? | Maximum drafts including the first, required with a reviewer. |
| Line | int | One-based source line, or zero if unavailable. |

<a id="type-flowbatyr-review"></a>

### Review

[Source](../../src/FlowBatyr/FlowResult.cs)

A decision about the draft cited by this fact's direct inputs.

#### Data

| Name | Type |
| --- | --- |
| Approved | bool |
| Comment | string? |

<a id="type-flowbatyr-specialistdefinition"></a>

### SpecialistDefinition

[Source](../../src/FlowBatyr/FlowDefinition.cs)

A role supplied by the application or described in the definition.

#### Data

| Name | Type |
| --- | --- |
| Name | string |
| How | string? |
| Profile | string? |
| Line | int |

<a id="type-focusbatyr-factref"></a>

### FactRef

Identifies one version, or a named empty slot when the ID is empty.

#### Data

| Name | Type |
| --- | --- |
| Id | Guid |
| Name | string |
