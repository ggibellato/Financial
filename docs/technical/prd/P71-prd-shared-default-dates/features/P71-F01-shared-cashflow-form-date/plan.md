# Implementation Plan: Shared CashFlow Form Date

**Prerequisites:**
- `Financial.Web` dependencies installed (`npm ci`)
- No API, configuration or data file changes

### Stage 1: Shared CashFlow date (PR 1)

**1. Shared key and validation** - Expose one CashFlow date key from the create-form defaults module and make the date lookup ignore stored values that are not real dates. See spec §3 and §6.

**2. Form hooks** - Point the nine CashFlow form hooks that already remember a date at the shared key, and make each one remember the date only after a successful create. Refund and future-date caps stay as they are.

### Stage 2: Card credit refund (PR 2)

**3. Refund form date** - Give the Card credit refund form the viewed month, open it on the shared CashFlow date under the viewed-month rule capped at today, and remember the date after a successful refund. Its unsaved-changes check compares against the date it opened with.
