# FlowFile reference

[Library API](index.md) · [Overview](flowfile.md)

## Operations

<a id="type-flowbatyr-files-flowfile"></a>

### FlowFile

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

A plan, its desk cards and the exact YAML that defines them.

<a id="type-flowbatyr-files-flowfile-read"></a>

#### Read

Reads a plan. Pass the floor types named in the file.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| text | string |
| floors | Type[] |

**Returns:** FlowFile

**Requirements**

- F13. Steps of one row in a `FlowFile` can each have their own conditions, so a specialist chooses which of the others gather at once. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- F14. A `FlowFile` step can name the option its fact must have for the plan to settle. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- F14. A `FlowFile` step can name the option its fact must have for the plan to settle. — [Source](../../tests/FlowBatyr.Tests/AcceptanceRequirements.cs)
- F1. `FlowFile.Read` turns a YAML text into a `CasePlan` that `Flow` runs like a plan written in C#: order, rows, conditions, and returns. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F3. A specialist with an instruction in the file is an AI specialist. One without an instruction is taken from the application's registrations, so code and people take part by name. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F4. A specialist sees a fact of a `FlowFile` only when the file gives them words for it. Words inside a chosen option replace the general ones. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F5. A `FlowFile` projection can use the value, its fields, and the words shown to another specialist. A reference to a card that specialist does not have hides the card. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F6. The options of a `FlowFile` fact and of its fields limit the model's answer and are listed in its instruction. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F7. A `FlowFile` fact can hold several options, and a condition holds when the option is among them, so one specialist can choose what the others gather. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F8. One specialist of a `FlowFile` records all its facts in one answer. A fact marked as optional can be left out. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports every mistake at once with its line: an unknown word, specialist, fact, field, floor, or option, a fact nobody decides or sees, steps at once that see each other, and words of specialists that refer to each other in a circle. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F10. The text of a `FlowFile` is an input of every AI decision made from it. Reading that text again with `Fact.BasedOn` renders the desk as the author saw it, after the file has changed. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F11. The words of the format can be written in English or in Russian. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F12. Two `FlowFile` plans with the same names of specialists and facts run at the same time without affecting each other. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- L11. A `FlowFile` cannot declare a fact named `FlowRun`. — [Source](../../tests/FlowBatyr.Tests/LifetimeRequirements.cs)

<a id="type-flowbatyr-files-flowfile-openasync"></a>

#### OpenAsync

Declares the file's facts on a fresh scope and saves its starting values.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| scope | Scope |

**Returns:** Task

**Requirements**

- F2. `FlowFile.OpenAsync` describes the facts of the file on a scope and records the values written in the file. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-files-flowfile-plan"></a>

#### Plan

The plan can run on any scope opened for this file.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** CasePlan

<a id="type-flowbatyr-files-flowfile-projections"></a>

#### Projections

Shows only the cards defined by the file, in file order.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** Projections

<a id="type-flowbatyr-files-flowfile-text"></a>

#### Text

The original file text.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** string

<a id="type-flowbatyr-files-flowfile-textfact"></a>

#### TextFact

The version of the file used by a model decision.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** FactKey&lt;string&gt;
