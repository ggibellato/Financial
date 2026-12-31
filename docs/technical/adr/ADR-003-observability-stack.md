# Observability with OpenTelemetry and a Shared Stack Beside the App

- Status: Accepted
- Date: 2026-12-25
- Deciders: Gleison Gibellato da Silva
- Related: `observability/README.md` (how the stack works today), `context.md` §Observability (what is measured, the objectives), `docs/pending/app-instrumentation-and-always-on.md` (the plan, measurements and full list of options), `docs/technical/specs/001-application-observability` (the tracing the app already had)

## Status

Accepted. Implemented by pull requests 1765 to 1768 and 1770 to 1772, merged between
2026-12-22 and 2026-12-25. One choice is still open: Jaeger or Tempo (see Decision, point 6).

This ADR covers how the app is measured. Running it all the time (Windows Service, reverse
proxy, updates without downtime) is a separate decision, still in the plan.

Update, 2026-12-25: that decision is now `ADR-004-closed-container.md`. The files named here have moved:
`observability/` to `infra/observability/`, and the plan to `docs/completed/`.

Update, 2026-12-27: point 10 is replaced by `ADR-005-alert-emails.md`. Alerts are now emailed.

Update, 2026-12-31: the installed app no longer records request bodies, so its traces
no longer hold what is typed in a save.

## Context

The app already sent OpenTelemetry traces to Jaeger, which kept them in memory. That showed
one request at a time and forgot everything at a restart. It could not answer how often
requests fail, how slow they usually are, or whether the app was up last week.

Some failures were also invisible:

- A save answers before the file reaches Google Drive, so a failed upload does not show as a
  failed request.
- The health endpoint answers 200 while the storage is failing; only the body says so.
- The log files were inside the release folder, so every deploy deleted them.

The goal was to measure the app by the four golden signals of Google's SRE book (latency,
traffic, errors, saturation) and to set objectives (SLOs) with an error budget.

**The main reason is learning.** The app has one user on one machine and does not need a stack
of this size. That is a deliberate exception to the "right-sized, not over-engineered"
invariant in `CLAUDE.md`. It is acceptable because the stack stays outside the app: it can be
stopped or removed without changing how the app works.

## Decision

1. **OpenTelemetry is the only way out of the app.** Traces, metrics and logs all leave over
   OTLP, to one address. Only `Integrations/Observability` knows OpenTelemetry, and everything is
   off by default.
2. **An OpenTelemetry Collector sits between the app and the tools.** It decides where each
   signal goes, leaves out the automatic `health` and `sync-status` calls, and checks the health
   of the deployed install.
3. **Request metrics are calculated from the traces.** The app adds a metric of its own only for
   what a trace cannot tell: memory, CPU and the age of the oldest unsaved change.
4. **One tool per signal, all read in Grafana.** Prometheus keeps metrics for 90 days, Loki keeps
   logs for 7 days, and Jaeger and Tempo keep traces for 7 days. The app keeps writing its log
   files, in a folder that a deploy does not delete.
5. **The app never depends on the stack.** The tools run from their own compose file and can be
   reached from this machine only. The start script warns when the stack is down, but never
   starts it.
6. **Tempo runs beside Jaeger, on the same traces, until one of them is chosen.** Record the
   choice here.
7. **One stack serves every environment, and later every app.** The standard attribute
   `deployment.environment.name` tells production from development. What must change before a
   second app joins is in `observability/README.md` §Adding a second app.
8. **The configuration is files in this repository.** Dashboards, alerts and data sources are
   loaded from `observability/`, and Grafana cannot save over them.
9. **The objectives apply to production only.** 99.9% of health checks succeed while the machine
   is awake, over 28 days. `context.md` lists the others. They are a start, to be reviewed with
   real data.
10. **Alerts stay inside Grafana.** Nothing is sent to a phone or by email.

## Alternatives Considered

- **Keep only the traces in Jaeger.** Rejected. A trace explains one request. It gives no rate, no
  percentile and no history to compare with an objective.
- **A light viewer: the Aspire dashboard or `dotnet-counters`.** Rejected. Both are simpler to run,
  but keep no history, so a 28-day objective cannot be measured.
- **Prometheus and Grafana only, with the app sending metrics straight to Prometheus.** Rejected as
  the final shape, although it covers the four golden signals just as well with fewer containers.
  It would have needed a change to the app before the first request metric, and it teaches less. The
  Collector gave those metrics with no change to the app. The other tools were then added one at a
  time.
- **The Collector reads the log files, instead of the app sending its logs.** Rejected. The app adds
  the trace ID and the fields to each line without extra work, and it is the path the traces and
  metrics already use. The files remain for when the Collector is down.
- **Tempo in place of Jaeger from the start.** Rejected for now. Running both on the same traces
  allows a comparison on real use, and nothing is lost if Jaeger is preferred.
- **The data of the tools in folders on `E:`.** Rejected in favour of Docker volumes. Prometheus does
  not support a data folder on a Windows drive, and Jaeger reserved about 4 GB there for two test
  traces, against 56 KB in a volume.
- **Alerts through ntfy, Telegram or email.** Rejected. They need another app on the phone or a
  stored password.
- **SonarQube, which the course also uses.** Rejected. It checks code before it runs and measures no
  golden signal. CodeQL, Gitleaks, Trivy, the coverage gate and the nightly mutation tests already
  cover most of what it finds.

## Consequences

### Positive

- Requests, errors, response times, memory and CPU have a history, so a change can be compared with
  the time before it.
- A failed or late save to Google Drive is visible and raises an alert.
- A log line opens the trace of its request, and a trace in Tempo opens its log lines.
- A tool can be added or replaced in the Collector without touching the app. Loki needed one new
  setting in the app, and Tempo needed none.
- A new install of Grafana starts with the same dashboards and alerts.

### Negative

- Six containers watch one process. They use memory, need Docker running, and have to be updated.
- The tools start with Docker, after the user logs in. Until then the app is not measured, and that
  time is missing from the figures.
- Nobody is told about an alert: it is seen only by opening Grafana.
- The Collector is a single way in. While it is down, that time has no traces, metrics or logs in the
  tools; only the log files remain.
- Request metrics are correct only while every request is traced. Sampling the traces later would
  make the counts wrong.
- Parts of the configuration are specific to `Financial.Api`. A second app that joins without those
  changes would mix its numbers into the objectives, with no error shown.
- The traces hold request bodies, including amounts and descriptions, with credentials masked. That
  is acceptable while the tools can be reached from this machine only, and must be reviewed before
  that changes.

## Review This Decision When

- Jaeger or Tempo is chosen, after one or two weeks of use.
- The objectives have two weeks of real data.
- A second app is about to use the stack.
- The tools need to be reached from another machine.
