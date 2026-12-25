# TDD assessment and risk-based coverage checklist

Reference for audit steps 5 and 7.

## 5. Assess coverage using TDD principles

**Red: the test states a behaviour that could fail.** It describes a rule, failure mode or user outcome, independent of the implementation, that would have failed before the code or the fix existed.

- Good: "An inactive customer cannot place an order." "A user cannot access another tenant's data." "A malformed webhook is rejected without persisting data." "A retryable failure is retried up to the configured limit."
- Weak: a private method, repository method or hook was called; a component rendered a static heading; a setter changed a property.

**Green: the test proves an observable outcome.** A return value, domain state, persisted data, domain event, authorization result, error contract, HTTP status and body, published message, external request contract, or a result the user sees. Code execution, a mock call, a snapshot or static markup proves nothing, unless it is a deliberate public contract.

**Refactor: the test survives safe internal changes.** Flag tests tied to private methods, class structure, call order, exact collaborator calls without meaning, CSS classes, static markup, component tree structure, snapshots without a behavioural assertion, or framework internals.

For every meaningful gap, answer:

1. Which behaviour, risk or user journey is unprotected?
2. What concrete bug could ship?
3. Which is the cheapest level that can prove it?
4. Is an existing test at another level already enough?
5. What is the smallest valuable scenario to add?
6. Which branch, failure mode, boundary or transition would it protect?
7. Why would it fail if the behaviour regressed?

Do not use rules such as "every file, method or line needs a test" or "a higher percentage means better quality".

## 7. Evaluate coverage by risk

Compare production code with the existing tests, and rank gaps by impact and likelihood.

### Worth testing

| Area | Look at |
|---|---|
| Business logic with branching | Conditionals, calculations, pricing, eligibility, invariants, state machines, workflow transitions, permission and entitlement decisions, rule evaluation, complex mapping, time and date rules, multi-tenant rules, domain events |
| Security boundaries | Authentication, authorization, roles, tenant isolation, resource ownership, sessions, password reset and recovery, rate limiting, input sanitization, XSS, CSRF, injection (SQL, command, path, template), file upload, secrets, privilege escalation |
| Data integrity | Transformations, serialization, import/export, migrations, idempotency, duplicates, concurrency control, transactions, precision, rounding and currency, dates and time zones, referential integrity, data loss |
| Error handling and resilience | Database unavailable, network failure, timeout, cancellation, retry, circuit breaker or fallback, malformed external response, authentication and permission failures, validation mapped to a public contract, partial failure, queue failure and poison messages, logging and auditing of critical failures |
| Critical flows | Sign-up, sign-in, sign-out, password reset, payment, checkout, upload/download, core create/read/update/delete, administration, account deletion, irreversible actions, approvals, search or filters whose wrong output causes harm, key desktop or mobile workflow |
| Races and asynchronous work | Queues, event consumers, scheduled jobs, concurrent updates, optimistic concurrency conflicts, duplicate or out-of-order delivery, idempotent processing, retries, cancellation, long-running and background work |
| Boundaries and edge cases | Null, empty, missing values, minimum and maximum, off-by-one, overflow, large input, invalid encoding, pagination, month and year limits, daylight saving, time zones, Unicode and locale, replayed requests |
| External integrations | Webhooks, API clients, request and response mapping, contract mismatch, unexpected status, malformed or missing fields, version changes, partial success, credentials, idempotency keys, signatures, callbacks |

### Usually not worth testing

- **Framework guarantees:** rendering, routing, request handling, loading states, dependency injection, ORM persistence without custom mapping, transactions or queries, default serialization without a custom contract or converter. The exception is a custom policy, mapping, contract, security boundary or behaviour that the application adds on top.
- **Validation-library passthrough:** one test that valid input passes and the wiring works may be enough. Test custom policies and business invariants, not every rule of the library.
- **Mirror tests:** assertions that repeat the production formula, condition or branches.
- **Duplicates across layers:** keep the same path at several layers only when each catches a different kind of failure. Do not write all three levels for every case by default.
- **Wiring only:** a call was made or arguments were forwarded, with no transformation, branch, error handling, policy or contract.
- **Static structure:** field or member existence, column types, initial state, default configuration, type checks, source text.
- **Static output:** rendered text, field presence, visual properties, snapshots, static pages, unless they are a deliberate public contract or meaningful business or security behaviour.
- **Variants without branching:** several values on the same path. Use one test, or a parameterized one for distinct boundaries.
- **Single-path utilities:** getters, setters, one-line delegations and wrappers without conditions, error handling, edge cases or transformation.

Decide with this question:

> If this behaviour regressed, would this test catch a meaningful defect that another retained test would not catch?

If not, do not recommend it. If the test already exists, recommend removing, merging or parameterizing it.
