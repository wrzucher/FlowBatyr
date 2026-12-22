# FlowFile

A plan, its desk cards and the exact YAML that defines them.

[Library API](index.md) · [Reference](flowfile.reference.md)

## Operations

- [Read](flowfile.reference.md#type-flowbatyr-files-flowfile-read) — Reads a plan. Pass the floor types named in the file.

- [OpenAsync](flowfile.reference.md#type-flowbatyr-files-flowfile-openasync) — Declares the file's facts on a fresh scope and saves its starting values.

- [Plan](flowfile.reference.md#type-flowbatyr-files-flowfile-plan) — The plan can run on any scope opened for this file.

- [Projections](flowfile.reference.md#type-flowbatyr-files-flowfile-projections) — Shows only the cards defined by the file, in file order.

- [Text](flowfile.reference.md#type-flowbatyr-files-flowfile-text) — The original file text.

- [TextFact](flowfile.reference.md#type-flowbatyr-files-flowfile-textfact) — The version of the file used by a model decision.
