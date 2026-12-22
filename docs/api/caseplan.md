# CasePlan

An ordered set of decisions to make on a scope.

[Library API](index.md) · [Reference](caseplan.reference.md)

## Operations

- [AtOnce](caseplan.reference.md#type-flowbatyr-caseplan-atonce) — Groups independent decisions. Each specialist writes at their own desk.

- [Decide&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-decide-4e09a8f5) — Assigns the fact named after T to a registered specialist.

- [Decide](caseplan.reference.md#type-flowbatyr-caseplan-decide-2fbdeba5) — Assigns a named fact, optionally supplying its specialist with the plan.

- [When&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-when-989c6a37) — Requires a matching value of the fact named after T.

- [When&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-when-e9bab7b2) — Requires a matching non-null value of the named fact.

- [Require&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-require-cae508c9) — Checks the decision named after T when all work is done.

- [Require&lt;T&gt;](caseplan.reference.md#type-flowbatyr-caseplan-require-102c563c) — Checks a decision in the last row. A null value fails the check.

- [Returns](caseplan.reference.md#type-flowbatyr-caseplan-returns) — Gives each step in the last row its own revision limit.

- [CasePlan](caseplan.reference.md#type-flowbatyr-caseplan-ctor)
