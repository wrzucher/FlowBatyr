# Library API

## Domains

- [AiAnswerException](aianswerexception.md) — The model gave two invalid answers.

- [AiServices](aiservices.md) — Registers model specialists and media on their desks.

- [IAiJournal](iaijournal.md) — Receives one record for each model attempt.

- [PutAttribute](putattribute.md) — Records this property as a fact. A null value is skipped.

- [CasePlan](caseplan.md) — An ordered list of specialist groups with an optional final lead.

- [FlowFile](flowfile.md) — A plan, its desk cards and the exact YAML that defines them.

- [FlowFileException](flowfileexception.md) — The file could not be turned into a plan.

- [Flow](flow.md) — Calls specialists at individual desks and executes explicit plans.

- [FlowBatyrServiceCollectionExtensions](flowbatyrservicecollectionextensions.md) — Registers the runner for use alongside Focus.

## Models

- [CallState](shared.md#type-flowbatyr-callstate) — The outcome of a single specialist invocation.
