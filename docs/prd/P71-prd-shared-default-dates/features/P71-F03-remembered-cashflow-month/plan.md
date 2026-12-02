# Implementation Plan: Remembered CashFlow Month

**Prerequisites:**
- `Financial.Web` dependencies installed (`npm ci`)
- Playwright browsers installed for the E2E spec (`npx playwright install`)

### Stage 1: Remembered month (one PR)

**1. Remembered month store** - Add a small module that reads and writes the remembered CashFlow month in session storage and ignores invalid values. See spec §3 and §6.

**2. Account screen and Accounts overview** - Make both views fall back to the remembered month when the address has no valid month, remember the month they show, and make the overview put the resolved month in its address as the account screen already does.

**3. Investment snapshots** - Start the snapshots page on the remembered month and remember the month picked there.
