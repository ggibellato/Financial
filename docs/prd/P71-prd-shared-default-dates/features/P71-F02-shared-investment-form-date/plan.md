# Implementation Plan: Shared Investment Form Date

**Prerequisites:**
- `Financial.Web` dependencies installed (`npm ci`)
- F01 PR 1 merged (shared key module and invalid-date check), or add them here if F02 goes first

### Stage 1: Shared Investment date (one PR)

**1. Investment date key and forms** - Expose one Investment date key beside the CashFlow one and point the transaction, credit and price-history (price mode) forms at it, remembering the date only after a successful create. Balance mode and corporate actions keep opening on today. See spec §3 and §4.
