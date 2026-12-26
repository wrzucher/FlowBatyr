# CasePlan

An ordered list of specialist groups with an optional final lead.

[Library API](index.md) · [Reference](caseplan.reference.md)

## Operations

- [Call](caseplan.reference.md#type-flowbatyr-caseplan-call) — Calls a single specialist after all previous groups have finished.

- [Together](caseplan.reference.md#type-flowbatyr-caseplan-together) — Runs specialists at separate desks on the same live turn.

- [Lead&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-lead-e25fc964) — Ends the plan with a single author who must supply an answer.

- [Lead&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-lead-968b085d) — Ends the plan with a reviewed answer. Attempts include the first draft.

- [WithFlow](caseplan.reference.md#type-flowbatyr-caseplan-withflow) — Returns a copy of this plan for one turn. The named role runs the child plan at the child scope.

- [CasePlan](caseplan.reference.md#type-flowbatyr-caseplan-ctor)
