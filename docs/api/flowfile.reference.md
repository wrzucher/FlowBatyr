# FlowFile reference

[Library API](index.md) · [Overview](flowfile.md)

## Operations

<a id="type-flowbatyr-files-flowfile"></a>

### FlowFile

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

Reads YAML with English keys into a portable flow definition.

<a id="type-flowbatyr-files-flowfile-read"></a>

#### Read

Reads the document structure and preserves the original source for diagnostics.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Parameters**

| Name | Type |
| --- | --- |
| text | string |

**Returns:** [FlowDefinition](shared.md#type-flowbatyr-flowdefinition)

**Requirements**

- F23. `FlowFile.Read` returns a definition without resolving names, binding types, checking templates or building a plan. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines. — [Source](../../tests/FlowBatyr.Tests/DefinitionRequirements.cs)
- F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
- F24. `FlowFile.Read` reports malformed YAML, duplicate keys, unsupported words and invalid document shapes with source lines. — [Source](../../tests/FlowBatyr.Tests/FileRequirements.cs)
