# Library API

## Domains

- [AiAnswerException](aianswerexception.md) — The model gave two invalid answers.

- [AiServices](aiservices.md) — Registers model specialists and media on their desks.

- [IAiJournal](iaijournal.md) — Receives one record for each model attempt.

- [PutAttribute](putattribute.md) — Records this property as a fact. A null value is skipped.

- [CasePlan](caseplan.md) — An ordered set of decisions to make on a scope.

- [FlowFile](flowfile.md) — A plan, its desk cards and the exact YAML that defines them.

- [FlowFileException](flowfileexception.md) — The file could not be turned into a plan.

- [Flow](flow.md) — Seats specialists for missing or outdated decisions.

- [FlowBatyrServiceCollectionExtensions](flowbatyrservicecollectionextensions.md) — Registers the plan runner and its specialists.

- [Projections](projections.md) — Renders facts already selected by a Focus desk.

## Models

- [Card](shared.md#type-flowbatyr-card) — A fact rendered for one specialist.

- [FlowRun](shared.md#type-flowbatyr-flowrun) — Marks the latest run on a scope. The fact version ID identifies that run.
