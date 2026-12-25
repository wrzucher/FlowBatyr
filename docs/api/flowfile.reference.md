# FlowFile reference

[Library API](index.md) · [Overview](flowfile.md)

## Operations

<a id="type-flowbatyr-files-flowfile"></a>

### FlowFile

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

A plan, its desk cards and the exact YAML that defines them.

<a id="type-flowbatyr-files-flowfile-read-120b34c6"></a>

#### Read

Reads a plan with text or option facts and the specified floor types.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| text | string |
| floors | Type[] |

**Returns:** FlowFile

**Requirements**

- F13. `Fields` needs a compatible typed key at read time. An absent or incompatible binding reports the fact name and line. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F14. `FlowFile.Read` rejects obsolete plan words, mixed commands, invalid review settings and a lead before the end of the plan. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F18. A model specialist refuses to use a different file's instruction even if there are no cards to display. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F19. Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F20. A required `Several` answer needs at least one allowed option. The schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F21. `FlowFile.Read` reports a role template inside a field option at its source line instead of silently dropping it. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F22. The file rejects a model record if deserialization loses a supplied field. No part of that answer is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F1. `FlowFile.Read` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F3. A role with `How` uses the file's model. Other roles use the application's named specialists, including specialists that write nothing. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F4. `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F5. A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F6. Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F7. `Several` accepts a list of allowed codes and presents the selected options in order without duplicates. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F8. A model can supply several typed decisions in one answer, omitting optional decisions. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F10. Each file-based model decision cites the exact version of `FlowFile.Text` even if no cards were shown. Editing another copy cannot replace the original decision's references. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F11. English and Russian plan words use the same runner and typed field bindings. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F12. Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-files-flowfile-read-5c8e91e7"></a>

#### Read

Reads a plan with typed keys for records declared using Fields.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| text | string |
| bindings | IReadOnlyList&lt;FactKey&gt; |
| floors | Type[] |

**Returns:** FlowFile

**Requirements**

- F13. `Fields` needs a compatible typed key at read time. An absent or incompatible binding reports the fact name and line. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F14. `FlowFile.Read` rejects obsolete plan words, mixed commands, invalid review settings and a lead before the end of the plan. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F15. A model reviewer writes a typed `Review` based on the current reply. The lead sees the rejection comment on its next attempt. A rejection without a comment still requests a revision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F18. A model specialist refuses to use a different file's instruction even if there are no cards to display. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F19. Optional records and lists have a schema with two alternatives, the full value or null. A null answer writes no decision. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F20. A required `Several` answer needs at least one allowed option. The schema and answer validation enforce the same minimum before any decision is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F21. `FlowFile.Read` reports a role template inside a field option at its source line instead of silently dropping it. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F22. The file rejects a model record if deserialization loses a supplied field. No part of that answer is written. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F1. `FlowFile.Read` builds one `CasePlan` with explicit calls, parallel groups and a final lead. A review retries only the lead and reviewer up to the specified attempt limit. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F3. A role with `How` uses the file's model. Other roles use the application's named specialists, including specialists that write nothing. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F4. `Seen` determines which cards reach a model and in what file order. Option-specific words override the general template. Raw sources and the file text stay out of the prompt. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F5. A template can show a value, selected fields and the text another role would see. A missing referenced card hides the dependent card. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F6. Fact and field options appear in the model's instructions and schema. Invalid codes are rejected before writing any part of the answer. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F7. `Several` accepts a list of allowed codes and presents the selected options in order without duplicates. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F8. A model can supply several typed decisions in one answer, omitting optional decisions. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F9. `FlowFile.Read` reports independent mistakes with their source lines, including unknown names, invalid sources, circular templates and dependencies between parallel roles. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F10. Each file-based model decision cites the exact version of `FlowFile.Text` even if no cards were shown. Editing another copy cannot replace the original decision's references. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F11. English and Russian plan words use the same runner and typed field bindings. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F12. Concurrent runs of different files with matching role and fact names keep separate models, instructions and cards. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-files-flowfile-openasync-f8bcce61"></a>

#### OpenAsync

Prepares imports and projections on an opened turn before its first desk.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| scope | Scope |

**Returns:** Task

**Requirements**

- F16. `FlowFile.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F17. `FlowFile.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F2. `FlowFile.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-files-flowfile-openasync-2a34541b"></a>

#### OpenAsync

Opens a path in one run and imports file values on the corresponding floors.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| root | Scope |
| path | IFloor[] |

**Returns:** Task&lt;Scope&gt;

**Requirements**

- F16. `FlowFile.OpenAsync` leaves application imports open. Model preparation opens only its declared cards and records the exact accumulated versions shown. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F17. `FlowFile.OpenAsync` can open a path from a run root. Invalid floor paths fail before any file value is imported. — [Source](../../tests/FlowBatyr.Tests/FileBindingRequirements.cs)
- F2. `FlowFile.OpenAsync` imports file values on their declared floors and prepares accumulating inputs before a desk opens. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)

<a id="type-flowbatyr-files-flowfile-plan"></a>

#### Plan

The plan can run on any turn prepared for this file.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** CasePlan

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
