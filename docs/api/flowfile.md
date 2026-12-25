# FlowFile

A plan, its desk cards and the exact YAML that defines them.

[Library API](index.md) · [Reference](flowfile.reference.md)

## Operations

- [Read](flowfile.reference.md#type-flowbatyr-files-flowfile-read-120b34c6) — Reads a plan with text or option facts and the specified floor types.

- [Read](flowfile.reference.md#type-flowbatyr-files-flowfile-read-5c8e91e7) — Reads a plan with typed keys for records declared using Fields.

- [OpenAsync](flowfile.reference.md#type-flowbatyr-files-flowfile-openasync-f8bcce61) — Prepares imports and projections on an opened turn before its first desk.

- [OpenAsync](flowfile.reference.md#type-flowbatyr-files-flowfile-openasync-2a34541b) — Opens a path in one run and imports file values on the corresponding floors.

- [Plan](flowfile.reference.md#type-flowbatyr-files-flowfile-plan) — The plan can run on any turn prepared for this file.

- [Text](flowfile.reference.md#type-flowbatyr-files-flowfile-text) — The original file text.

- [TextFact](flowfile.reference.md#type-flowbatyr-files-flowfile-textfact) — The version of the file used by a model decision.
