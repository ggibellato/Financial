# Implementation Plan: Ignore Investment Income Through a Month

**Prerequisites:** P77 F01 and F02 merged. Each stage one PR off `origin/main`. `/code-review` and `/simplify` before each push. No comments in code. Local checks never touch live data or port 8080.

### Stage 1: Stored setting (PR 1)

**1. Storage** - Add the ignored-through month to the CashFlow data, its converter and repository, with a round-trip test.

**2. Tithe reads it** - Make the tithe window start the month after the stored month (every month when empty), and remove the configuration setting, its registration, the appsettings entries and the test overrides.

### Stage 2: Settings → Tithe page (same PR: the user chose one PR over the size limit, so the stored setting never ships without a way to set it)

**3. API** - Add `GET` and `PUT tithe/settings` with their tests and the regenerated contract.

**4. Page** - Add the Settings → Tithe page with the month field, help text and the usual states, its route and navigation entry, with tests and the UI review checklist; tick F03's PRD boxes in their own commit.
