# Library API

## Domains

- [AiAnswerException](aianswerexception.md) — The model did not provide a valid answer within the allowed attempts.

- [AiRunner](airunner.md) — Asks a model using projected cards from an existing desk.

- [AiServices](aiservices.md) — Registers model specialists and the runner.

- [IAiContentSource](iaicontentsource.md) — A projected value that supplies its own content for a model request.

- [IAiJournal](iaijournal.md) — Receives one record for each model attempt.

- [IAiProfileProvider](iaiprofileprovider.md) — Chooses a ready client and model for one request using application policy.

- [PutAttribute](putattribute.md) — Records this property as a fact. A null value is skipped.

- [CasePlan](caseplan.md) — An ordered list of specialist groups with an optional final lead.

- [FlowFile](flowfile.md) — Reads YAML with English keys into a portable flow definition.

- [FlowFileException](flowfileexception.md) — The input does not match the YAML document format.

- [Flow](flow.md) — Calls specialists at individual desks and executes explicit plans.

- [FlowBatyrServiceCollectionExtensions](flowbatyrservicecollectionextensions.md) — Registers the runner for use alongside Focus.

- [FlowDefinitionException](flowdefinitionexception.md) — The supplied definition cannot be built into a plan.

- [IFlowJournal](iflowjournal.md) — Receives every specialist call that opens a desk, both direct and planned.

- [PreparedFlow](preparedflow.md) — A validated plan with the imports and projections needed to open a turn.

## Models

- [Call](shared.md#type-flowbatyr-call) — An invocation with its exact observations, committed versions and optional exception.

- [CallState](shared.md#type-flowbatyr-callstate) — The outcome of a single specialist invocation.

- [CardDefinition](shared.md#type-flowbatyr-carddefinition) — Text shown to a named specialist or to everyone.

- [FactDefinition](shared.md#type-flowbatyr-factdefinition) — A fact source, its possible values and its audience.

- [FieldOptions](shared.md#type-flowbatyr-fieldoptions) — Allowed values for one field of a record.

- [FloorDefinition](shared.md#type-flowbatyr-floordefinition) — A local name for a floor type supplied by the application.

- [FlowDefinition](shared.md#type-flowbatyr-flowdefinition) — A portable description of a flow. Build it before opening a turn.

- [FlowError](shared.md#type-flowbatyr-flowerror) — A problem in the source. Line zero denotes a definition supplied without locations.

- [OptionDefinition](shared.md#type-flowbatyr-optiondefinition) — A value with a description and optional cards.

- [PlanCommand](shared.md#type-flowbatyr-plancommand) — One call, parallel group or final lead in a plan.

- [Review](shared.md#type-flowbatyr-review) — A decision about the draft cited by this fact's direct inputs.

- [SpecialistDefinition](shared.md#type-flowbatyr-specialistdefinition) — A role supplied by the application or described in the definition.

- [FactRef](shared.md#type-focusbatyr-factref) — Identifies one version, or a named empty slot when the ID is empty.
