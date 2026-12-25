# ADR-006: Admin Entities Use Modal Dialogs

## Status

Accepted

## Context

"New X" actions open an inline form, so the user keeps the grid, chart and totals in view
(`forms-data-and-visualisations.md`). The Admin screens open a dialog instead.

## Decision

These admin entities may use a modal `Dialog` to create and edit: Broker, Category, Income source, Investment account,
Portfolio, Recurring bill, Pots (Manage pots), Asset and Account.

## Rationale

The inline rule protects the view of data that changes while the user enters rows again and again. Admin entities differ:

- they have no chart or running total;
- they are edited rarely;
- their forms are short. The longest is the Savings account: nine fields and its rates.

Manage pots edits the whole list at once, because the active splits must total 100%.

## Scope

- It does not cover transactional entry: expenses, incomes, transfers, withdrawals, balance adjustments, investment
  transactions, credits, prices and settlement entries stay inline.
- A new admin entity uses a dialog only if it has the same shape: plain reference data, no chart, a short form.
- An entity that gains a chart or becomes repeated entry moves to an inline form.
