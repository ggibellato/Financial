# Email the Alerts Through a Google Apps Script

- Status: Accepted
- Date: 2026-12-27
- Deciders: Gleison Gibellato da Silva
- Related: `infra/alert-email/README.md` (how it works and how to set it up), `infra/observability/README.md` §Dashboards and alerts, `ADR-003-observability-stack.md` (point 10, which this replaces), `docs/pending/remote-access-plan.md` (which needs alerts that reach the phone)

## Status

Accepted. Live since 2026-12-27. Implemented by pull request 1809. Replaces point 10 of ADR-003, "Alerts
stay inside Grafana". The rest of ADR-003 stands.

## Context

An alert was seen only by opening Grafana, so a failed save or a stopped app could go unnoticed for
days. The user wanted to be told on the phone, without another app on it and without a stored
password. Those two conditions had ruled out ntfy, Telegram and email in ADR-003.

The nightly backup already emails its warnings from a Google Apps Script in the user's own account,
with no password stored.

## Decision

1. **Grafana calls a Google Apps Script, and the script emails its owner.** The recipient is fixed in the
   script; the message cannot change it.
2. **The script has a Google project of its own,** never the backup's. Its address is public, and the
   backup project can reach the whole Drive.
3. **A token in the message protects it.** Grafana can sign its messages, but in a header, which
   Apps Script is reported not to read (not tested).
4. **The address and the token are files outside the repository,** in a folder that only Grafana's
   container sees. The app cannot read it.
5. **The message holds only the token, the name of the alert and its status.** An email can show on a
   locked phone.
6. **The script sends at most 20 emails a day.** Google's daily limit is shared with the backup's
   warnings.
7. **One alert fires all the time, as proof that the emails still arrive.** The script emails it at most
   once every 7 days. Grafana cannot do that itself: it repeats after 5 days at most, and sends the alert
   again after the computer sleeps.

## Alternatives Considered

- **ntfy or Telegram.** Rejected again: another app on the phone.
- **Email from Grafana with a stored password.** Rejected again. A Gmail app password can open the
  mailbox, not only send.
- **A browser notification from the app (Web Push).** Rejected for alerts: the app cannot report that it
  is down. It could fit payment reminders later.
- **An outside monitor, such as Healthchecks.io.** Rejected for now. It would notice a computer that is
  off, but the computer sleeps by design, so each sleep would be a false alarm.
- **A Windows notification or a banner in the app.** Rejected: neither reaches the user away from the
  computer.

## Consequences

### Positive

- A stopped app or a failed save reaches the phone within minutes.
- Nothing is installed, nothing is paid, and no password is stored.
- Whoever steals the address and the token cannot read email, open Drive or write to anybody else.

### Negative

- Grafana cannot see that an email failed: Google answers 200 even when the script stops with an error.
  The weekly email is the only sign, so a failure can go unnoticed for about 9 days.
- Whoever has the address, with or without the token, can stop the real alerts for a day.
- Any Grafana account, a viewer included, can read both.
- Grafana does not start without the two files.
- A change to the script must be pasted into Google and published by hand.
- Nothing is sent while the computer is off, asleep or offline.

## Review This Decision When

- Grafana can be reached from outside this computer.
- The computer stays on all the time, so that silence means a problem.
- Somebody else gets a Grafana account.
