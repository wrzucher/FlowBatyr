# CasePlan reference

[Library API](index.md) · [Overview](caseplan.md)

## Operations

<a id="type-flowbatyr-caseplan"></a>

### CasePlan

[Source](../../src/FlowBatyr/CasePlan.cs)

An ordered list of specialist groups with an optional final lead.

<a id="type-flowbatyr-caseplan-call"></a>

#### Call

Calls a single specialist after all previous groups have finished.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |

**Returns:** CasePlan

<a id="type-flowbatyr-caseplan-together"></a>

#### Together

Runs specialists at separate desks on the same live turn.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| specialists | string[] |

**Returns:** CasePlan

**Requirements**

- P2. `CasePlan.Together` runs specialists concurrently and waits for every result. Each call is journaled when it finishes, without waiting for its peers. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P9. A parallel group cannot include the same role twice and a lead cannot review its own draft. Sequential calls may repeat a role. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

<a id="type-flowbatyr-caseplan-lead-e25fc964"></a>

#### Lead&lt;T&gt;

Ends the plan with a single author who must supply an answer.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| answer | FactKey&lt;T?&gt; |

**Returns:** CasePlan

**Requirements**

- P4. Plans reject empty groups, blank roles, nonpositive attempt limits and work after a lead. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

<a id="type-flowbatyr-caseplan-lead-968b085d"></a>

#### Lead&lt;T&gt;

Ends the plan with a reviewed answer. Attempts include the first draft.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| answer | FactKey&lt;T?&gt; |
| reviewer | string |
| attempts | int |

**Returns:** CasePlan

**Requirements**

- P4. Plans reject empty groups, blank roles, nonpositive attempt limits and work after a lead. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

<a id="type-flowbatyr-caseplan-ctor"></a>

#### CasePlan

[Source](../../src/FlowBatyr/CasePlan.cs)
