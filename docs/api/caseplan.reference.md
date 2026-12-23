# CasePlan reference

[Library API](index.md) · [Overview](caseplan.md)

## Operations

<a id="type-flowbatyr-caseplan"></a>

### CasePlan

[Source](../../src/FlowBatyr/CasePlan.cs)

An ordered set of decisions to make on a scope.

<a id="type-flowbatyr-caseplan-atonce"></a>

#### AtOnce

Groups independent decisions. Each specialist writes at their own desk.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| steps | Action&lt;CasePlan&gt; |

**Returns:** CasePlan

**Requirements**

- A1. `CasePlan.AtOnce` seats the unsettled steps of its row together, and the next row starts after all of them have finished. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)

<a id="type-flowbatyr-caseplan-decide-4e09a8f5"></a>

#### Decide&lt;T&gt;

Assigns the fact named after T to a registered specialist.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |

**Returns:** CasePlan

**Requirements**

- L10. `FlowRun` is reserved. A plan cannot decide it or use it as a condition. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- P12. `CasePlan.Decide` rejects a second step for the same fact, so every fact has one place in the plan. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

<a id="type-flowbatyr-caseplan-decide-2fbdeba5"></a>

#### Decide

Assigns a named fact, optionally supplying its specialist with the plan.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | FactKey |
| who | string |
| specialist | Func&lt;IServiceProvider, ISpecialist&gt;? |

**Returns:** CasePlan

**Requirements**

- L10. `FlowRun` is reserved. A plan cannot decide it or use it as a condition. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)
- P12. `CasePlan.Decide` rejects a second step for the same fact, so every fact has one place in the plan. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)

<a id="type-flowbatyr-caseplan-when-989c6a37"></a>

#### When&lt;T&gt;

Requires a matching value of the fact named after T.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| condition | Func&lt;T?, bool&gt; |

**Returns:** CasePlan

**Requirements**

- P4. `CasePlan.When` skips a step while its condition does not hold. An absent fact and a `null` value do not satisfy a condition. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P6. `CasePlan.When` with a `FactKey<T>` reads the named fact. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)
- P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)

<a id="type-flowbatyr-caseplan-when-e9bab7b2"></a>

#### When&lt;T&gt;

Requires a matching non-null value of the named fact.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | FactKey&lt;T?&gt; |
| condition | Func&lt;T?, bool&gt; |

**Returns:** CasePlan

**Requirements**

- P4. `CasePlan.When` skips a step while its condition does not hold. An absent fact and a `null` value do not satisfy a condition. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P6. `CasePlan.When` with a `FactKey<T>` reads the named fact. — [Source](../../tests/FlowBatyr.Tests/PlanRequirements.cs)
- P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)
- P5. `CasePlan.When` and `CasePlan.Returns` after `AtOnce` apply to every step of that row, and each step counts its own returns. Several conditions on a step must all hold. — [Source](../../tests/FlowBatyr.Tests/RowRequirements.cs)

<a id="type-flowbatyr-caseplan-require-cae508c9"></a>

#### Require&lt;T&gt;

Checks the decision named after T when all work is done.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| condition | Func&lt;T?, bool&gt; |

**Returns:** CasePlan

**Requirements**

- R10. `CasePlan.Require` names the value a decision must have for the plan to settle. When nothing is left to do and the value is different, `Flow.RunAsync` returns `Rejected` with that step in `FlowResult.StoppedAt`, even if the rejected answer was written or edited outside the plan. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- R11. A step switched off by `CasePlan.When` is not checked by its `CasePlan.Require`. `ReturnsSpent` and `Waiting` win over `Rejected`. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)

<a id="type-flowbatyr-caseplan-require-102c563c"></a>

#### Require&lt;T&gt;

Checks a decision in the last row. A null value fails the check.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | FactKey&lt;T?&gt; |
| condition | Func&lt;T?, bool&gt; |

**Returns:** CasePlan

**Requirements**

- R10. `CasePlan.Require` names the value a decision must have for the plan to settle. When nothing is left to do and the value is different, `Flow.RunAsync` returns `Rejected` with that step in `FlowResult.StoppedAt`, even if the rejected answer was written or edited outside the plan. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- R11. A step switched off by `CasePlan.When` is not checked by its `CasePlan.Require`. `ReturnsSpent` and `Waiting` win over `Rejected`. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)

<a id="type-flowbatyr-caseplan-returns"></a>

#### Returns

Gives each step in the last row its own revision limit.

[Source](../../src/FlowBatyr/CasePlan.cs)

**Parameters**

| Name | Type |
| --- | --- |
| count | int |

**Returns:** CasePlan

<a id="type-flowbatyr-caseplan-ctor"></a>

#### CasePlan

[Source](../../src/FlowBatyr/CasePlan.cs)
