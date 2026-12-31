# Observability stack

Six containers that collect what the app reports about itself and show it as dashboards, alerts, logs and traces. They run on the same machine as the app and can be reached from that machine only.

The app never depends on this stack: with the stack down, it starts and works normally.

This file covers the stack. The app's own settings (`Observability:*`, `LogFiles:Directory`) are in the [main README](../../README.md#observability). Why it was built this way, and what was rejected, is in [ADR-003](../../docs/technical/adr/ADR-003-observability-stack.md) and, for the alert emails, [ADR-005](../../docs/technical/adr/ADR-005-alert-emails.md).

## How the data flows

```mermaid
flowchart LR
    app[Financial.Api]
    collector[OpenTelemetry Collector]
    prometheus[(Prometheus<br/>metrics, 90 days)]
    jaeger[(Jaeger<br/>traces, 7 days)]
    tempo[(Tempo<br/>traces, 7 days)]
    loki[(Loki<br/>logs, 7 days)]
    grafana[Grafana<br/>dashboards, alerts, search]

    app -- "traces, metrics, logs" --> collector
    signin["Google sign-in and Traefik"] -- "log lines, sent by Docker" --> collector
    collector -. "health check every 15 s" .-> app
    collector -- "metrics, every 15 s" --> prometheus
    collector -- traces --> jaeger
    collector -- "same traces" --> tempo
    collector -- logs --> loki
    prometheus --> grafana
    jaeger --> grafana
    tempo --> grafana
    loki --> grafana
```

The app knows only one address, the Collector's. The Collector decides where everything goes, so a tool can be added or replaced without changing the app.

| Tool | Address | What it does | Configuration |
|---|---|---|---|
| OpenTelemetry Collector | `127.0.0.1:4317`, and `127.0.0.1:24224` for the log lines of the sign-in | Receives everything the app sends and passes it on. Calculates request counts and durations from the traces, and checks the health of the deployed install | `otel-collector.yaml` |
| Prometheus | `http://localhost:9090` | Stores the metrics | `prometheus.yml` |
| Jaeger | `http://localhost:16686` | Stores the traces and shows them on its own screen | `jaeger.yaml` |
| Tempo | None; read it through Grafana | Stores the same traces as Jaeger. Both run side by side until one is chosen | `tempo.yaml` |
| Loki | None; read it through Grafana | Stores the log lines | `loki.yaml` |
| Grafana | `http://localhost:3000/grafana`, and `/grafana` behind the Google sign-in | Shows everything. On port 3000 it asks for a login; the first one is `admin` / `admin`, and it asks for a new password. Behind the sign-in it recognises the email ([below](#grafana-behind-the-google-sign-in)) | `grafana/` |

**What is left out.** The web app and the health check call `health` and `sync-status` all the time, which would bury the real use:

| | Jaeger and Tempo | Loki | Prometheus |
|---|---|---|---|
| `health` and `sync-status` | Left out | Left out, except warnings and errors | Counted |
| Google Calendar sign-in callback, whose address holds a one-time code | Kept; values in an address are hidden | Left out, except warnings and errors | Counted |

The rule is `filter/polling` in `otel-collector.yaml`. The app's log files keep every line.

**The logs of the Google sign-in and Traefik** come from Docker itself, with its `fluentd` log driver, so those containers need no access to this stack and no collector needs control of Docker. A container joins in with the `logging` settings in `infra/production/docker-compose.shared.yml`; its `tag` is the environment. `transform/access` in `otel-collector.yaml` reads the person, the page and the result from each line. While the Collector is down, those containers keep working, but their lines may be lost here. `docker logs` still shows them.

- **A stranger chooses part of each line,** such as the page and the browser name. So oauth2-proxy writes the person and the result first, and the Collector drops the later parts of a line that Docker cut at 16 KB: such a part could imitate a sign-in.
- **Any container with internet access can write made-up lines,** as with the port 4317: neither asks for a password. Accepted: it takes a hacked container, and the lines only inform.

## Start, stop and change

Run these from the repo folder. **Grafana does not start without the two files of the [alert emails](../alert-email/README.md#set-it-up).** Start the stack once; after that it starts with Docker:

```powershell
docker compose -f infra/observability/docker-compose.yml up -d
```

The Collector also joins the network `telemetry`, through which the installed app reaches it. The deploy script creates that network; on a new machine without the app, create it once with `docker network create --internal telemetry`. Grafana joins `grafana-sign-in` in the same way: `docker network create --internal --subnet 10.84.94.0/24 grafana-sign-in`.

After changing a configuration file, restart the container that reads it. The tools read their files only when they start, and from this folder, so a restart uses the files of the branch that is checked out:

```powershell
docker compose -f infra/observability/docker-compose.yml restart otel-collector
```

| Changed file | What to do |
|---|---|
| `docker-compose.yml` | Run the `up -d` command again |
| `otel-collector.yaml`, `prometheus.yml`, `jaeger.yaml`, `tempo.yaml`, `loki.yaml` | Restart that container |
| `grafana/datasources.yaml`, `grafana/alerts.yaml`, `grafana/contact-points.yaml`, or a file in `secrets\alert-email` | Restart `grafana`, then refresh the page |
| `grafana/dashboards/*.json` | Nothing; Grafana reads them again within 30 seconds |

**Data.** Each tool keeps its data in a Docker volume: `observability_prometheus-data`, `observability_jaeger-data`, `observability_tempo-data`, `observability_loki-data` and `observability_grafana-data` (the login and the alert history). All survive `docker compose down`, but `docker compose down -v` deletes them.

**`observability_grafana-data` holds secrets:** Grafana keeps the address and the token of the [alert script](../alert-email/README.md) there in plain text. Never copy or share that volume; if a copy got out, follow [If the address or the token leaks](../alert-email/README.md#if-the-address-or-the-token-leaks).

## Grafana behind the Google sign-in

The two sign-ins of the [installed app](../production/README.md) pass `/grafana` to Grafana. It takes the person from the `X-Forwarded-Email` header, only from the addresses of those two containers (`GF_AUTH_PROXY_WHITELIST`). It creates nobody: an email with no user there gets the login page, where no login works. Create users as `admin`, on port 3000.

The settings in `docker-compose.shared.yml` are shared with the [sign-in test](../sign-in-test/README.md). `GF_USERS_VIEWERS_CAN_EDIT`, a deprecated setting, gives a viewer the button "Open in Tempo" on a log line; a viewer still can't save anything. Keep the limit of 1000 processes: with 200 the charts show "no data".

## Production and development

The deployed install and the test container share the stack. The standard attribute `deployment.environment.name` tells them apart. The app fills it with .NET's environment name (`ASPNETCORE_ENVIRONMENT`) in lowercase. To give one run its own label, set `OTEL_RESOURCE_ATTRIBUTES=deployment.environment.name=<label>`, which wins:

| App | Port | Value | Health check |
|---|---|---|---|
| Deployed install (`infra/production`) | 8480; health on 8481 | `production` | Yes |
| Test container (`infra/test`) | 8081 | `development` | No |

Each dashboard shows one environment at a time: choose it in the "Environment" list at the top, which starts on `production`. The list offers these two values, and any other label can be typed in. The alerts watch `production`; the three about the sign-in watch every environment. In a search, filter on `production` to see how the real app behaves. In Prometheus and Loki the label is written `deployment_environment_name`.

Only the deployed install has a health check, so on `development` the SLOs panels that use it (app status, availability, downtime and error budget) show "No data".

The health check calls `/api/v1/financial/health`. Plain `/health` answers `200` with the web page even though it never reaches the API.

## Dashboards and alerts

Everything in Grafana is loaded from files, so a new install starts with the same content:

| File in `grafana/` | Holds |
|---|---|
| `datasources.yaml` | The connections to Prometheus, Jaeger, Tempo and Loki, and the links between a log line and its trace |
| `dashboards.yaml` | Where Grafana finds the dashboards |
| `dashboards/golden-signals.json` | Traffic, errors and response times by route; memory, CPU, unsaved changes, upload and load times; the latest warnings and errors |
| `dashboards/slos.json` | App status, downtime and error budget, each objective against its target, and saves that reached Google Drive |
| `dashboards/sign-ins.json` | Who signed in, failed sign-ins, refused visits, the pages tried without a sign-in, and the use of the public address by hour. Its environments are `production` and `test` |
| `alerts.yaml` | The nine alert rules below |
| `contact-points.yaml` | Where alerts are sent: `email`, which calls the script in [infra/alert-email](../alert-email/README.md), and `email-once`, for "New sign-in" only: it adds the person and the environment to the name, and sends nothing when the alert ends |

The files are in charge: Grafana does not save changes made on its screen to these dashboards and alerts.

- **To change a dashboard,** edit it on the screen, export it as JSON with "share with another instance" off, and replace the file.
- **To change an alert,** edit `alerts.yaml` and restart `grafana`.
- **To add an alert,** create it on the screen in a group that is not in the file yet, export all rules as YAML and replace the file.

| Alert | Fires when | Severity |
|---|---|---|
| App is down | The health check fails for 2 minutes, or its data is missing | critical |
| App is failing | The app answered with a 5xx in the last 5 minutes | warning |
| Half the error budget is spent | More than 13 of the 27 minutes of downtime allowed in 28 days are used | warning |
| Changes are not being saved | A change has waited more than 5 minutes to reach Google Drive | critical |
| Memory is too high | The app uses more than 1 GiB for 15 minutes | warning |
| New sign-in | Somebody signed in with Google, on any address. The email says who, and comes once | info |
| A request passed the sign-in without a name | The sign-in let a request through with nobody signed in. Close the public address | critical |
| Something called the app without going through door-in | The app refused a request without the right secret. Another container may be hacked, or the secret was just changed | critical |
| Alerts are working | Always, on purpose (see below) | info |

Each alert is emailed to the owner when it starts, about every 4 hours while it lasts, and when it ends. "Half the error budget is spent" repeats every 5 days instead, the longest Grafana allows: it can last for weeks with nothing to do. "Alerts are working" is emailed about once a week instead; **9 days without it, with the computer in use, mean that the emails are broken** ([what to do](../alert-email/README.md#if-the-weekly-email-stops)), because Grafana cannot see when the script fails. Grafana sends it to the script every day, and again after the computer sleeps; the script decides when a week has passed, because Grafana cannot wait more than 5 days.

## Search

Use Explore in Grafana and choose the tool at the top.

**Metrics: Prometheus, with PromQL.** The share of successful health checks over 28 days:

```promql
avg_over_time(httpcheck_status{http_status_class="2xx", deployment_environment_name="production"}[28d]) * 100
```

| Metric | Shows |
|---|---|
| `traces_span_metrics_calls_total` | Requests and other operations, counted from the traces |
| `traces_span_metrics_duration_seconds_bucket` | How long they took |
| `httpcheck_status` | Whether the health check succeeded |
| `dotnet_process_memory_working_set_bytes`, `dotnet_process_cpu_time_seconds_total` | Memory and CPU of the app |
| `financial_storage_unsaved_changes_age_seconds` | Age of the oldest change not saved yet, by `document`. Always 0 with local storage, which saves at once |

**Logs: Loki, with LogQL.** Warnings and worse from the deployed install, and every line of one request:

```logql
{service_name="Financial.Api", deployment_environment_name="production"} | severity_number >= 13
{service_name="Financial.Api"} | trace_id="<trace id>"
```

**Traces: Tempo, with TraceQL.** Slow requests of the deployed install. A new trace can take up to a minute to show in a search:

```traceql
{ resource.deployment.environment.name = "production" && duration > 500ms }
```

**From one to the other.** A log line written during a request has the buttons "Open in Tempo" and "Open in Jaeger" in its details. A trace in Tempo has the button "Related logs".

**Without a query.** Drilldown > Traces explores the traces of Tempo. If its attribute list is empty, or choosing an attribute gives "unknown identifier", reload the page: on the first visit it reads the names from Prometheus.

## Adding a second app

The tools can serve several apps, because every trace, metric and log line carries the name of the app that sent it. Some of the configuration was written for `Financial.Api` only and must change first.

**What is specific to `Financial.Api` today**

| Where | What | If it is not changed |
|---|---|---|
| `otel-collector.yaml`, `http_check` | One address, the health port of the deployed install, 8481 | The new app has no uptime figure and no "App is down" alert |
| `otel-collector.yaml`, `attributes/health` | Adds only `production` to the health check, not the name of the app | The uptime of both apps would be mixed |
| `otel-collector.yaml`, `filter/polling` | Matches only paths under `/financial/` | Routine calls of the new app fill the traces and the logs |
| `grafana/datasources.yaml`, "Related logs" | `service_name="Financial.Api"` | The button finds no logs for the new app |
| `golden-signals.json`, "Warnings and errors" | `service_name="Financial.Api"` | Warnings of the new app do not show |
| Dashboards | Filter on the chosen environment but not on the app; the routes left out and the shortened names expect `/financial/` | **The numbers of both apps are mixed, SLOs included, and nothing shows an error** |
| `grafana/alerts.yaml` | Filter on `production` but not on the app | An alert does not say which app it is about |

**Steps**

1. **Separate the numbers first,** before the new app sends anything as `production`: add the name of the app to every query in the dashboards and alerts. In a dashboard, a variable gives a list at the top to choose the app from.
2. **Health check:** add the new address under `targets`. `httpcheck_status` has no app name, only the address in `http_url`, so filter on that or add a name.
3. **Routine calls:** add the paths of the new app to `filter/polling`, for traces and for logs.
4. **Related logs:** use `service_name=~".+"` in the query. The trace ID is already unique, and a request that goes through both apps then shows the logs of both. Not tested yet.
5. **Connect the app:** send OTLP over gRPC to `http://localhost:4317`, or `http://host.docker.internal:4317` from a container, with its own service name and `OTEL_RESOURCE_ATTRIBUTES=deployment.environment.name=<environment>`. Start with `development` and check it in Grafana before using `production`.

The name of the app is written differently in each tool:

| Tool | Name |
|---|---|
| Tempo | `resource.service.name` |
| Loki | `service_name` |
| Prometheus | `exported_job` on everything the app sends; `service_name` only on the metrics calculated from traces |
