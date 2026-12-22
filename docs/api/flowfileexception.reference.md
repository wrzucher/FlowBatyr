# FlowFileException reference

[Library API](index.md) · [Overview](flowfileexception.md)

## Operations

<a id="type-flowbatyr-files-flowfileexception"></a>

### FlowFileException

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

The file could not be turned into a plan.

<a id="type-flowbatyr-files-flowfileexception-errors"></a>

#### Errors

All problems found while reading the file.

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

**Returns:** IReadOnlyList&lt;[FlowFileError](#type-flowbatyr-files-flowfileerror)&gt;

## Models

<a id="type-flowbatyr-files-flowfileerror"></a>

### FlowFileError

[Source](../../src/FlowBatyr.Files/FlowFile.cs)

A problem on a one-based line in the file.

#### Data

| Name | Type |
| --- | --- |
| Line | int |
| Message | string |
