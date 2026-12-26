# Implementation Plan: CVM Fund Register

**Prerequisites:**
- P73 PRD update merged (#1570) and this spec merged.
- Two PRs, each on its own branch off `origin/main`; stage 2 starts after stage 1 merges.
- No contract regeneration and no data-file change. Tests use temp folders and `FakeCvmServer`; nothing reaches CVM
  except the Live test, run by hand.

### Stage 1: CVM files and cache (PR 1)

**1. Generalised cache** - Rename the CVM month-file store to `CvmFileStore`, let it cache any CVM file described by
its address, file name and readability check, report when each copy was last checked, and discard a download that
fails the check while keeping the previous copy (spec §3, §4).

**2. Daily quota on the new cache** - Give the daily report a descriptor for its month files, move its CSV cell helpers
into `DelimitedText`, and switch the quota fetcher, options and registration to the renamed cache with no change in
behaviour.

**3. FII monthly report reader** - Add the reader that checks a yearly report file and returns a fund's latest month
in the year, using the highest version of that month.

**4. Fund register reader** - Add the reader that checks the register file and returns a fund's legal name from its
class record, else its fund record, preferring a row that is not cancelled.

**5. Live verification** - Add the Live test that reads the real files for BTCI11 in 2025, run it once, and record the
result in the PR.

### Stage 2: Lookup (PR 2)

**6. Port and result** - Declare the fund register lookup interface, its result DTO and status enum in the Application
layer, and make the CNPJ check-digit rule public.

**7. Adapter** - Implement the lookup in Infrastructure over the cache and both readers, with the status, name and
administrator rules of spec §3 and §5, and register it in the container.

**8. Acceptance tests and PRD** - Add the acceptance tests for criteria `-01` to `-08` through the host's container,
and tick the PRD's F03 boxes in their own commit.
