# Projections reference

[Library API](index.md) · [Overview](projections.md)

## Operations

<a id="type-flowbatyr-projections"></a>

### Projections

[Source](../../src/FlowBatyr/Projections.cs)

Renders facts already selected by a Focus desk.

<a id="type-flowbatyr-projections-show-54fb3261"></a>

#### Show&lt;T&gt;

Sets the words for a fact named after T.

[Source](../../src/FlowBatyr/Projections.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| card | Func&lt;T?, string?&gt; |

**Returns:** Projections

**Requirements**

- V6. `Projections.Show` rejects a second projection of the same fact for the same specialist. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)

<a id="type-flowbatyr-projections-show-e75cce42"></a>

#### Show&lt;T&gt;

Sets the words for a named fact. Returning null hides its card.

[Source](../../src/FlowBatyr/Projections.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | FactKey&lt;T?&gt; |
| who | string |
| card | Func&lt;T?, string?&gt; |

**Returns:** Projections

**Requirements**

- V6. `Projections.Show` rejects a second projection of the same fact for the same specialist. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)

<a id="type-flowbatyr-projections-render"></a>

#### Render

Renders non-empty inputs in the supplied order, including historical inputs.

[Source](../../src/FlowBatyr/Projections.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| facts | IEnumerable&lt;Fact&gt; |

**Returns:** IReadOnlyList&lt;[Card](#type-flowbatyr-card)&gt;

**Requirements**

- V1. `Projections.Render` gives each specialist their own words for the same fact. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)
- V2. `Projections.Render` leaves out a card whose projection returns `null`. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)
- V3. `Projections.Render` shows a fact without a projection as its name and its value. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)
- V4. `Projections.Render` keeps the order of the facts it is given and renders each item of an accumulating fact as its own card. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)
- V5. `Projections.Render` over `Fact.BasedOn` shows what the author read, after the facts have changed. — [Source](../../tests/FlowBatyr.Tests/ProjectionRequirements.cs)

<a id="type-flowbatyr-projections-ctor"></a>

#### Projections

[Source](../../src/FlowBatyr/Projections.cs)

## Models

<a id="type-flowbatyr-card"></a>

### Card

[Source](../../src/FlowBatyr/Projections.cs)

A fact rendered for one specialist.

#### Data

| Name | Type |
| --- | --- |
| Fact | string |
| Text | string |
