# Instrumenting the app with the four golden signals, and running it 24x7

Written 2026-12-21 from a planning conversation. This file is self-contained, so a session with no other context can continue from it.

> **Status (2026-12-25).** Steps 1 and 2 of the order of growth (section 11) are merged (pull requests 1765 and 1766), and so is the polling filter (1767). Step 3, Grafana, is merged too (1768). Step 4, app metrics, is merged and deployed (1770). Step 5, Loki, is merged and deployed (1771). Step 6, Tempo, is merged (1772) and runs beside Jaeger until one is chosen. Section 18 says what is done and what is left. Everything else is still a plan. The decisions so far are below. **The app runs in a closed container since 2026-12-25 17:39, not as a Windows Service** (section 18, "Always-on").

**Decided by the user (2026-12-22)**

| Decision | Reason |
|---|---|
| SonarQube is not used. | Too much to run for a small gain over the checks already in place. |
| The SLOs in section 3 are accepted as a start. | To be corrected with real data. |
| The desktop keeps sleeping. "Turn off sleep on the desktop" in the deploy note is a possibility, not a plan. | The user's choice. |
| The idle-unload idea is judged by measurement. | Measured on 2026-12-22, see section 5. |
| Start with the Middle stack and add one tool at a time until the Full stack is running. | To learn each tool on its own. |
| Every tool keeps its data under `E:\apps\observability\<tool>`, except Prometheus, Jaeger, Grafana, Loki and Tempo, which use Docker volumes (changed on 2026-12-22; Grafana on 2026-12-23, Loki on 2026-12-24, Tempo on 2026-12-25). | Nothing is lost on a restart. Prometheus does not support a data folder on a Windows drive and could corrupt its history. Jaeger's database reserves its files at full size there: about 4 GB for two test traces, against 56 KB in a volume. Layout in section 15. |
| Prometheus keeps 90 days of metrics. | About three 28-day SLO windows, so one can be compared with the one before. The default of 15 days does not cover one window. |
| The Collector publishes and Prometheus reads every 15 seconds. | A request shows in the graphs within about half a minute. |
| One stack serves production and dev, told apart by the standard label `deployment.environment.name` (`production`, `development`). Every SLO query filters on `production`. | Dev testing must not spend the production error budget. The standard name was preferred to the shorter `env`. The dev side is the compose test container on port 8081; `dotnet run` sends nothing. |
| `start-web.ps1` only checks that the stack is listening on port 4317, and warns if it is not. It never starts the stack. | The stack is shared by several apps, and the app must be able to start without Docker. |
| Common metrics come from spans (spanmetrics); the app adds its own metrics only where spans cannot give the number. | One base for every service, plus specific ones when needed. |
| Always-on base is a closed container with two proxies (changed on 2026-12-25 from a Windows Service under a virtual service account); then the update ladder. | A service account can read or change everything that is not blocked, file by file. `sc.exe sidtype restricted` blocks writing everywhere, but Windows then refuses HTTPS to the service (tested). A container sees only what it is given. |
| The availability SLO is 99.9% of awake time, over 28 days: about 27 minutes of budget at 16 awake hours a day. | A tight budget makes every update visible, so there is something to manage. It can be relaxed later. |
| The tools run from one compose file with a restart policy. Configuration is in the repo (`infra/observability/`), and Jaeger moves into that file. | Same mechanism Jaeger uses today, and the course uses compose. |
| The Collector's HTTP check calls `/api/v1/financial/health` every 15 seconds, for production only (changed from `/health` each minute on 2026-12-22). | No new tool; the result lands in Prometheus. An update takes about 25 seconds, so a check each minute would miss most of them. Plain `/health` answers 200 with the web page and does not reach the API. |
| A failed save is counted from its span at step 1; the app adds "save failed" and "seconds since last good save" at step 4. The probe does not treat a failed save as down. | Common from spans first, specific from the app after. |
| Only 5xx spends the error budget. 4xx gets its own graph. | A 400 for a wrong value is the app working; a rise in 4xx still points to a web app bug. |
| The log folder moves to `E:\apps\financial\logs` as its own small change. | Every update deleted the logs. Done in step 5. |
| The app and the tools start with Docker Desktop, after signing in to Windows (changed on 2026-12-25). | The price of the closed container. Until the sign-in after a restart, the app cannot be reached. |
| Everything of the deployed app lives under `E:\apps\financial`, and the service account can reach nothing outside it. Other apps follow the same pattern. | Isolation per app. Section 15. |
| One observability stack is shared by all apps, under `E:\apps\observability\<tool>`. Apps are told apart by their service name. The proxy is shared too, under `E:\apps\proxy`. | How it is done in practice; one Grafana for everything. |
| A local run keeps its own configuration (Development: `data/dev`, port 5190). | It is for testing and debugging. |
| Kubernetes: a k3d lab on test data, later, as the place for update ladder step 3. The real install stays on Windows. | Learn rolling updates and the read-only handoff with no risk to live data; moving the real install is a later decision. |
| A reverse proxy, Traefik, sits in front of the app as a native Windows program started with the app. It is added after Grafana and before update ladder step 3. | It switches between two versions, routes by host name (`financial.localhost`), measures from outside the app, and is the ingress that comes with k3s, so the lab reuses it. |
| The user takes part in every step. Each step starts with a short summary, and every question comes with options. | The goal is to learn, not only to have it built. |
| Grafana asks for a login. | The user's choice. |
| Dashboards and alerts are files in the repo, and the files are in charge: the screen cannot save over them. | One source of truth; a new Grafana starts complete. |
| Alerts stay inside Grafana. ntfy, Telegram and email were looked at and rejected. | No extra app on the phone and no password to store. |
| The app sends its logs itself, over OTLP. The Collector reading the log files was the other option. | Each line carries its trace ID and its fields without extra work, and it is the path the traces and metrics already use. If the Collector is down those lines miss Loki, but the files keep them. |
| Tempo runs beside Jaeger first, on the same traces. Then one of them stays. | Both can be compared on real use, and nothing is lost if Jaeger is preferred. |
| All of this is for learning. | The app has one user on one machine and does not need it. |

**Sources read**

- `docs/pending/personal-desktop-app-deploy.md` (the deploy note).
- The course module `E:\dev\fullcycle-mba-ai\material-do-curso\disciplinas\DevOps e SRE com IA` (transcripts and the `app-api` sample). The AI parts are ignored on purpose: the app has no AI features.
- Google SRE book, "Monitoring Distributed Systems": the four golden signals are latency, traffic, errors and saturation.

**Goal.** Learn how to instrument the app. Not a goal: AI automation for SRE.

## 1. Where the app stands today

- **Traces only, no metrics.** `Integrations/Observability/ObservabilityServiceCollectionExtensions.cs` registers `.WithTracing(...)` and nothing else. A test pins this: `AddObservability_WhenEnabled_ExportsTracesButNoMetrics`.
- **Traces are lost on restart.** Jaeger keeps them in memory. (Fixed in step 2.)
- **The golden signals need metrics.** Jaeger shows one request's latency. It cannot give a percentile, a rate or an error ratio over a month.
- **The health endpoint is a ready-made "implicit error".** `Financial.Api/DTOs/HealthStatusDTO.cs` says: "The endpoint answers 200 whenever the process is serving, including when a context's storage is failing - the body says so instead."
- **The course writes by hand what .NET gives built in.** `app-api/app/telemetry.py` creates the `http.server.request.duration` histogram in a middleware. ASP.NET Core emits a metric with that name itself, tagged with route and status code. **(unverified)** Check the exact package set for .NET 10 before building.

## 2. Tools in the module

The module's own stack (lesson 03/01) is: OpenTelemetry SDK → Collector → Prometheus for metrics, Tempo for traces, Loki for logs → Grafana.

| Tool | What it does | Fit for a single-user app | Cost to run | Golden signals |
|---|---|---|---|---|
| OpenTelemetry SDK | Instruments the app | Yes, already in use; add metrics | No new process | Source of all four |
| OTel Collector | Receives telemetry and routes it to backends | Optional; the app can export directly | One small container | None itself |
| Prometheus | Stores metrics, queries, alert rules | Yes, the core piece for this goal | One container, a few hundred MB RAM, disk grows | Latency, traffic, errors, saturation |
| Grafana | Dashboards and alerts | Yes, for learning SLO dashboards | One container | Shows all four |
| Tempo | Stores traces | No, Jaeger is already there | One container | Latency per request only |
| Loki | Stores logs | Low; log files exist | One container | Errors (detail) |
| Alert rules (`k8s/alert-rules.yaml`) | PromQL alerts | The error-rate and P95 rules are reusable; the pod rules are not | None | Errors, latency |
| SonarQube | Static code analysis: bugs, smells, vulnerabilities | Low, see below | Server plus database, about 2 GB RAM or more | **None** |
| Trivy | Scans dependencies and images | Already in `security.yml` | None new | None |
| GitHub Actions, self-hosted runner | CI and deploy | Actions in use; the deploy note lists the runner as "Later, optional" | Runner is a service on the desktop | None |
| Docker Compose | Runs the stack locally | Yes, for the observability containers | Docker must be running | None |
| K3d, Kubernetes, HPA | Orchestration and scaling | No, one process and one user | High | Would give saturation, not needed |
| Runbook (`runbooks/api-runbook.md`) | Recovery steps | Yes, a short one for "Drive save failed" | A file | None |
| OpenCode, LM Studio, Open WebUI, MCP, Langfuse, promptfoo | AI parts | Ignored | n/a | n/a |

**SonarQube.** It is in the module (lesson 02/07, `security.yml`, `sonar-project.properties`), but it is a code quality tool, not an observability tool. It measures the code before it runs, so it covers no golden signal.

- Pros: one dashboard for smells, duplication and coverage history; free Community Build.
- Cons: the repo already has CodeQL, Gitleaks, Trivy, a 90% coverage gate and nightly Stryker, so most findings overlap. It is the heaviest tool on the list.

**Two viewers outside the course.** They are not a fourth choice. They are what you look at in the "Minimal" shape below, where there is no Prometheus or Grafana.

- **Aspire dashboard as a single container.** It shows traces, metrics and logs over OTLP. Pros: one container, .NET-native. Cons: data is in memory, so no 28-day SLO window.
- **`dotnet-counters`.** Pros: no install beyond a .NET tool, shows live request and memory counters. Cons: no history. It stays useful as a quick check in any shape.

**Three shapes to choose from**

| Shape | What it is | Pros | Cons |
|---|---|---|---|
| Minimal | Add metrics to `AddObservability`; view with the Aspire dashboard or `dotnet-counters` | Smallest change; teaches instrumentation | No history, so no real SLO |
| Middle | Add Prometheus and Grafana to the compose overlay; keep Jaeger | Teaches SLIs, SLOs and error budgets with real history | Two more containers; Docker must run |
| Full course stack | Collector, Prometheus, Tempo, Loki, Grafana | Closest to the lessons | Five containers to watch one process |

**Middle against Full**

| | Middle | Full course stack |
|---|---|---|
| Golden signals, SLOs, error budget, burn-rate alerts | All covered | All covered, no more than Middle |
| New containers | 2 (Prometheus, Grafana) | 5; Jaeger is replaced by Tempo |
| Traces | Stay in Jaeger; Grafana can read Jaeger as a data source | In Tempo, with a jump from a metric to a trace to a log line in one screen |
| Logs | Stay in the Serilog files | In Loki, searchable in Grafana; needs the app to ship logs over OTLP |
| Collector | Skipped: the app sends metrics straight to Prometheus | Learned; it can also read machine metrics (disk, CPU) for saturation |
| Change to the app | Add metrics to `AddObservability` | The same, plus log export, plus `start-web.ps1` no longer starts Jaeger |
| Memory on the desktop | A guess: under 1 GB | A guess: 1 to 2 GB |
| Risk | Low | More parts that can fail after a sleep or a restart |

Middle can grow into Full one piece at a time (Collector first, then Loki, then Tempo), so choosing Middle does not close the door.

## 3. SLI, SLO and SLA

- **SLI** is a measurement. The course says it "não julga, ele só mede" (lesson 03/01).
- **SLO** is the internal target for an SLI over a time window. The **error budget** is what the target allows to be missed.
- **SLA** is a contract with a customer, with a penalty when missed.

**SLA for this app:** it does not make sense. The user is both the provider and the customer, and there is no penalty. The course drops it too for internal services.

**Proposed SLIs and SLOs** (28-day window; the numbers are starting points to correct after two weeks of data)

| Signal | SLI | SLO to discuss |
|---|---|---|
| Latency, reads | Share of `GET /api/v1/financial/*` answered under 300 ms | 95% under 300 ms, 99% under 1 s |
| Latency, saves | Share of writes answered under 3 s | 95% under 3 s (saves take about 2 s since #1528) |
| Latency, failures | Duration of 5xx responses, tracked apart | No target; watch for slow failures such as Drive timeouts |
| Traffic | Requests per day, by route | No target; it is the denominator and shows idle periods |
| Errors, explicit | Share of API requests that are not 5xx | 99.5% |
| Errors, implicit | Minutes with `Sync = Failed` in the health body; price fetches that returned stale data | Zero failed saves left unresolved for 10 minutes |
| Saturation | Process working set and GC heap against a budget | Under a budget set after measuring, for 99% of samples |
| Availability (always-on only) | Share of the 15-second checks of `/api/v1/financial/health` that succeed | 99.9% while the machine is awake (decided 2026-12-22) |

**Cautions**

- **Small numbers.** At roughly 3,000 requests a month, 99.5% allows 15 failures. The course's 99.9% example (43.2 minutes a month) is called aggressive there, and it would leave 3 requests.
- **Count requests, not time.** In start-use-stop the app is "down" most of the day by design.
- **Most constrained resource.** For this app it is probably the Google Drive round trip, not CPU or memory. A save queue depth or save duration may be a better saturation signal than memory.

## 4. Running the app 24x7

The deploy note already chose a shape: "The app runs as a Windows Service under the virtual service account" because "The service starts at boot with no login."

| Option | Pros | Cons |
|---|---|---|
| **A. Start-use-stop (today)** | No change; every start loads fresh data from Drive; nothing runs idle | No availability to measure; thin metrics history; no phone access when stopped |
| **B. Windows Service (the deploy note)** | Starts at boot without login; least-privilege account; `sc.exe failure` can restart it on a crash | Needs `AddWindowsService()`; `deploy.ps1` must switch from `Stop-Process` to `Stop-Service`; the service account needs read access to the Google credentials path |
| **C. Task Scheduler running `start-web.ps1` at logon** | No code change; runs as the user, so credentials work as today | Needs a login; no crash restart by default; not least privilege |
| **D. `docker-compose` with a restart policy** | Restart is built in | Compose serves the local `data/` copy on 8081, not Drive; Docker Desktop needs a login |
| **E. A separate small machine** | True 24x7; the desktop can sleep | Hardware cost; the deploy note lists it as "(not chosen)" |

**Sleep.** The process is frozen and resumes; it does not restart.

- The first request after waking may be slow or fail, because the connections to Google are stale.
- Prometheus sleeps too, so graphs have gaps. A probe on the same machine measures "available while awake"; a probe from the phone counts sleep as downtime.
- The desktop keeps sleeping (decided). "Turn off sleep on the desktop" in the deploy note (B6, step 7) is only a possibility. The consequence to accept: the phone cannot reach the app while the desktop sleeps.
- So availability is measured only while the machine is awake, by a probe on the same machine.

**Restart.** `start= auto` brings the service back.

- The app reads from Drive at startup, so if the network is not up yet, startup fails. Delayed auto-start or a restart-on-failure action covers this.

**A risk that is new with always-on.** The document is read once at startup. Today, each start is a fresh read. A process that runs for weeks holds an old copy if the file changes elsewhere (a migration, another install), and its next save overwrites that change.

## 5. The idea: clear the model after 10 idle minutes

**Measured on 2026-12-22.** A throwaway console program outside the repo loaded copies of `data/data-cashflow.json` and `data/data-investment.json` with the app's own serializers, three rounds, Release build.

| | CashFlow | Investment |
|---|---|---|
| File on disk | 5.0 MB | 2.8 MB |
| Model in memory | 3.7 MB | 1.0 MB |
| Time to parse | about 200 ms | about 55 ms |
| JSON text as a .NET string | 9.5 MB | 5.3 MB |

- `CashFlowJsonRepository` also keeps the last saved JSON text (`_lastPersistedJson`), so CashFlow holds about 13 MB in total.
- Clearing both models gave back 4.7 MB of heap. The working set of the process did not go down: it was 183 MB before clearing in round 1 and 191 MB after clearing in round 2.
- Not measured: the download from Google Drive, and the memory of the whole API process while serving.

**Saturation**

- Unloading frees about 5 MB of models, or about 15 MB with the saved JSON text, in a process of well over 100 MB.
- The .NET garbage collector did not hand the memory back to Windows in the test, so the number Windows shows would not change.
- Windows already pages out idle memory by itself.

**Latency.** It becomes two-peaked.

- Warm requests stay at a few milliseconds.
- The first request after idle pays a Drive download, unzip and about 250 ms of parsing. The download is not measured; a guess for the total is 1 to 3 seconds.
- Sessions nearly always start after more than 10 idle minutes, so every session starts cold. With 100 requests in a session, the median does not change and P99 becomes the cold-load time.
- If Drive is unreachable at reload, the request fails slowly. Today that failure happens at startup, where it is seen.

| Variant | Pros | Cons |
|---|---|---|
| Always in memory (today) | Simplest; flat latency | Stale-copy risk when running for weeks |
| Unload after 10 idle minutes | Fresh data each session; shows the latency and saturation trade-off on a graph | Cold first request; must flush pending saves before clearing; needs a gate so concurrent requests load once |
| Keep in memory, reload only if the Drive file changed | Fresh data without a full cold load | One metadata call to Drive per check |
| Unload, then pre-load when the SPA page is opened | Cold cost is hidden behind the page load | Most moving parts |

**View after measuring.** As a memory saving it is not worth building: about 5 to 15 MB that Windows would not even show as freed. What remains useful is the mechanism behind it, loading the model on demand instead of only at startup. That mechanism gives fresh data, and it is what an update without downtime needs (section 8).

## 6. Always-on compared with start-use-stop

| | Start-use-stop | Always-on |
|---|---|---|
| Latency | Cold start once, by hand | Flat, or cold per session with the unload idea |
| Traffic | Only while the app is used | Long idle stretches, good for seeing rate graphs |
| Errors | Startup failures are visible | Failures can happen unseen; needs an alert |
| Saturation | Memory freed on stop | Memory held; leaks become visible over days |
| Availability SLO | Not meaningful | Measurable, with the sleep question to settle |
| Data freshness | Fresh on every start | Stale-copy risk |
| Effort | None | Service, permissions, deploy script change |

## 7. Points in the deploy note that do not match the app today

- It uses port `5000` and "Keep Kestrel on `localhost`"; `start-web.ps1` binds `0.0.0.0:8080`.
- "Move everything the app writes (database, logs, uploaded files)" assumes local files; the live data is on Google Drive.
- "Apply migrations at start-up" contradicts the rule that a restart never runs a migration.

## 8. Error budgets and updates

The options in section 4 only answer "what keeps the process alive". They teach nothing about budgets. The lesson is in what happens around an update, so this section treats always-on as a base and the update as the experiment.

**What an update costs today**

- `scripts/deploy.ps1` builds the new version beside the old one, then stops the app, swaps the folder and ends with "Start with: ...start-web.ps1". It does not start the app.
- So the downtime of an update is: stop, swap, a manual start, then the load from Google Drive. Nobody has measured it.
- With an SLO that counts requests, an update done while nobody uses the app costs nothing. Only the probe-based availability SLI makes an update visible. That SLI is the one to learn budgets with.

**The arithmetic** (assumptions: awake 16 hours a day, one probe a minute, 28 days = 26,880 probes)

| Availability SLO | Budget in 28 days | 40 updates of 30 seconds each use |
|---|---|---|
| 99% | 269 minutes | 7% |
| 99.5% | 134 minutes | 15% |
| 99.9% | 27 minutes | 74% |

The course (lesson 03/02) gives the budget three uses: decide whether an update may go out, alert when half is spent, and freeze updates when it is gone. At 99.9% the update habit of December 2026 (several a day) would nearly spend the budget alone. That leaves three levers: a lower target, fewer updates, or cheaper updates. The ladder below is about cheaper updates.

**A ladder of update techniques**

| Step | What changes | What it teaches | Pros | Cons |
|---|---|---|---|---|
| 0. Measure | A probe of `/health` every few seconds during a normal update | The real cost of one update | No code change | Nothing improves yet |
| 1. Automatic restart | The script starts the app, waits for `/health`, and puts the previous folder back if it fails | Time to recover, rollback, checking an update | Removes the manual gap; the script already keeps the previous folder | Downtime is still the restart plus the Drive load |
| 2. Hide the gap | The web app retries a failed call for a few seconds and shows "reconnecting" | The difference between downtime and what the user feels | Small change, in the SPA only | The probe still counts the gap; saves in flight need care |
| 3. Two versions side by side | The new version starts on a second port; a proxy in front (for example `tailscale serve`, or Caddy) moves traffic to it; the old one stops | Blue-green updates, draining, readiness | No failed requests | Needs a proxy, a second port and a handoff of the data (below) |
| 4. Rolling or canary updates | Several copies, traffic moved in parts | What Kubernetes does in the course (`k8s/deployment.yaml`) | Closest to the course | Needs several copies and several users; not meaningful here |

**Why step 3 is hard in this app, and why that is the interesting part**

- Each process reads the whole document at startup and saves the whole document. Two live processes are two copies. A save in the old one after the new one has loaded is overwritten by the new one's next save.
- So the switch needs a handoff: the old version stops taking writes and flushes (the `ShutdownFlushHostedService` registrations already flush on shutdown), then the new version loads, then the proxy moves traffic.
- If the proxy holds requests during the handoff, no request fails; one request is slow by the load time. "Zero downtime" here means paying in latency instead of in errors. Both show on the golden signals.
- Loading the model on demand is the same mechanism as the idle-unload idea in section 5. It is not worth building for memory, but it is the piece step 3 needs.
- An update that raises the data file version cannot be done side by side: the old version cannot read the new file, and the migration is a manual step by rule. Those updates are planned downtime and spend budget on purpose.

**Other ways to spend budget on purpose**

- Stop the process by hand and watch the alert and the budget graph.
- Cut the network during a save and watch the implicit-error SLI (`Sync = Failed`).
- Wake the machine from sleep and look at the first request.

**View so far.** The always-on base was going to be option B, the Windows Service; on 2026-12-25 it became a container (see the table at the top). Then go up the ladder in order: 0 and 1 first, since they are cheap and give the first real budget numbers; 3 as the main learning project; 2 only if 3 shows a gap worth hiding.

## 9. Keeping logs for a week

**What exists today**

| Kind | Where | Kept for | Rolled automatically |
|---|---|---|---|
| App logs | Serilog files, `deploy/Financial.Web/logs/app-<date>.log`, level Debug in Production (`Financial.Api/Program.cs`) | 14 daily files by setting | Yes, one file a day |
| Traces | Jaeger container of the observability stack | 7 days, in a Docker volume (step 2) | Yes, by age |
| Metrics | Prometheus, since 2026-12-22 | 90 days | Yes, Prometheus deletes older data itself |

**Found on 2026-12-22**

- The app logs are inside the release folder. `deploy.ps1` moves that folder aside and deletes it, so every update deletes the logs. The folder held only two files (21 and 22 December) after the update of 2026-12-21 20:57.
- Size is not a limit. The two files are 198 KB and 147 KB. A week is about 1.5 MB and a year is under 100 MB, against 300 GB free on `E:`.

**Options**

| What | Option | Pros | Cons |
|---|---|---|---|
| App logs | Move the log folder outside the release folder (a configured path on `E:`) and keep the daily rolling | Small change; logs survive updates; the 14-day limit can become any number | A path setting to add to the app and to `deploy.local.json` |
| App logs | Ship logs to Loki with a 7-day retention | Searchable in Grafana beside metrics | Only with the Full stack |
| Traces | Run Jaeger with storage on disk and a 7-day expiry | Traces survive restarts; old ones are removed automatically | Settings in `infra/observability/jaeger.yaml` (step 2) |
| Traces | Move to Tempo with a 7-day retention | Same, inside Grafana | Only with the Full stack |
| Metrics | Prometheus keeps 15 days by default and deletes older data itself; the period is one flag | Nothing to build | Comes with the Middle or Full stack |

The deploy note already says to move "everything the app writes (database, logs, uploaded files)" out of the release folder. The log move is that step.

## 10. Common metrics from spans, specific metrics from the app

**The idea.** A spanmetrics component reads the traces the app already sends and turns them into metrics: how many requests, how many failed, how long they took. The app adds its own metrics only for what a span cannot tell.

| Kind | Source | Golden signal | Change to the app |
|---|---|---|---|
| Requests per route | spanmetrics | Traffic | None |
| Failed requests (span status, HTTP status) | spanmetrics | Errors, explicit | None |
| Duration histogram per route | spanmetrics | Latency, also of failed requests | None |
| Calls to Google Drive and price sites (client spans) | spanmetrics | Latency and errors of dependencies | None |
| Process memory, GC heap | App (.NET runtime metrics) | Saturation | Add metrics export |
| Save state `Sync = Failed`, time since last good save | App | Errors, implicit | A new metric |
| Stale price after a fetch | App | Errors, implicit | A new metric |

**What this changes in the plan.** spanmetrics runs inside the OTel Collector. So the Collector is no longer a late addition: it is the first tool, together with Prometheus. In return, the first step needs no change to the app code, only a new address for the traces.

**Limits to know**

- Spans cannot give saturation. That always needs the app's own metrics.
- If traces are ever sampled, the counts are wrong by the same factor. Today every request is traced.
- The latency buckets are set in the Collector, not in the app.
- Each route becomes a series. Routes with ids in the path must use the route template, not the raw path.

## 11. Order of growth (one tool at a time)

Where each tool stores its data is in the table; the reasons are in the decisions table at the top. Whether the tools still to come can use a folder on a Windows drive is checked when each one is added.

| Step | Tool added | Folder | What works after it | Change to the app |
|---|---|---|---|---|
| 1 | OTel Collector with spanmetrics, and Prometheus | Docker volume `observability_prometheus-data` | Latency, traffic and errors with history; traces still reach Jaeger through the Collector | None: the Collector listens on the address Jaeger had |
| 2 | Jaeger storage on disk, 7-day expiry | Docker volume `observability_jaeger-data` | Traces survive restarts | None |
| 3 | Grafana | Docker volume `observability_grafana-data` | Dashboards, SLOs, error budget, alerts | None |
| 4 | App metrics | n/a | Saturation and the implicit errors | Metrics in `AddObservability` |
| 5 | Loki | Docker volume `observability_loki-data` | Logs searchable beside metrics, 7 days | Log export |
| 6 | Tempo, beside Jaeger first | Docker volume `observability_tempo-data` | Full course stack | None: the Collector sends each trace to both |

The log move from section 9 (a folder `E:\apps\financial\logs`) was done together with step 5.

**Beside the tools, in this order**

1. The app runs always on. Done on 2026-12-25, in a container.
2. Update ladder step 0: measure one update.
3. Update ladder step 1: the script starts the app, checks `/health` and rolls back.
4. Update ladder step 3: two versions side by side.

## 12. What survives an update

Data survives when it lives outside the container, in a folder or a Docker volume. An update replaces the container, not its data.

| Data | Survives a tool update | Survives an app update | Kept for | Condition |
|---|---|---|---|---|
| Metrics (Prometheus) | Yes | Yes | 90 days | In a Docker volume (done in step 1) |
| Traces (Jaeger, Tempo) | Yes | Yes | 7 days | In Docker volumes (done in steps 2 and 6) |
| App logs | n/a | Yes, with `LogDirectory` set | 14 daily files | `LogDirectory` in `scripts/deploy.local.json` (done in step 5) |
| Dashboards and alerts (Grafana) | Yes | Yes | Until deleted | Files in the repo; the login and alert history are in a Docker volume (done in step 3) |
| Logs (Loki) | Yes | Yes | 7 days | In a Docker volume (done in step 5) |

**Limits**

- While a tool restarts it collects nothing, so the graphs show a gap of some seconds.
- A large version jump of a tool can change its data format. Going back to the old version then needs a copy of the folder taken before the update.
- `docker compose down -v` deletes Docker volumes, so it deletes the metrics, the traces, the logs in Loki and Grafana's login. It does not delete folders on `E:`.
- The Docker volumes are inside Docker's virtual disk on `C:`; Docker Desktop can move that whole disk (64 GB on 2026-12-22) to `E:`.

## 13. A migration without downtime (read-only handoff)

Needed by any way of running two versions side by side, with or without Kubernetes.

1. The old version goes read-only: it flushes pending saves, then refuses writes.
2. A one-off job backs up the data file and runs the migration.
3. The new version starts, loads the migrated file and reports ready.
4. Traffic moves to the new version and the old one stops.

- Reads never stop. Writes are refused during the four steps; they spend the error budget while the availability probe stays green.
- The old version never re-reads the file and can no longer save, so it cannot damage the migrated file.
- The migration stays an explicit step. A restart still never runs one.
- Going back after step 2 means restoring the backup.
- App work needed: a read-only mode on the API and a read-only state in the web app.

## 14. The reverse proxy (Traefik)

```
browser or phone -> proxy :8080 -+- financial.localhost -> Financial, version A on :5000
                                 |                         Financial, version B on :5001 (during an update)
                                 +- otherapp.localhost  -> another app on its own port
```

- The proxy is the only program on the public port. Each app listens on a private port on `localhost` only, as the deploy note asks ("Keep Kestrel on `localhost`").
- Names ending in `.localhost` reach the own machine in browsers with no DNS setup. Other programs may need a line in the Windows hosts file.
- **Measuring.** The error and latency SLOs are measured at the proxy, because it still sees a request when the app is down. spanmetrics stays for the detail inside the app.
- **Updates.** Version B starts on its own port; when it is ready the proxy is pointed at it and version A stops. The proxy can hold a request during the switch.
- **Google Calendar.** The sign-in has a fixed return address, so a new host name must also be registered with Google.

**With Tailscale** (the deploy note, B6)

- `tailscale serve` forwards the machine's private `https://<desktop-name>.<tailnet>.ts.net` address to the proxy's port instead of to the app.
- Requests from the phone then pass through the proxy too, so they are counted and they follow a version switch.
- Tailscale gives one name per machine. Several apps are told apart by a rule in the proxy on that name plus a path or a port. **(unverified)** whether Tailscale offers one name per app.
- The deploy note's rule stays: "Never use `tailscale funnel` or router port forwarding."

**Place in the order of growth:** after Grafana (step 3 in section 11), before update ladder step 3.

## 15. Folder layout and the service account

```
E:\apps\
  financial\
    deploy\         the releases and the `current` link      service account: read and run
    logs\           app log files                           service account: write
    secrets\        Google Drive key file                   service account: read only
    state\          calendar connection file, CVM file cache service account: read and write
    data\           the app's own data, when stored locally  service account: read and write
  observability\    shared by all apps
    loki\ tempo\ ...  (the other tools: volumes)            app service accounts: no access
  proxy\            Traefik, shared by all apps              its own limited account
```

- The service account gets rights folder by folder, not on the whole tree. The deploy note asks for this: the account "reads and runs the release folders and writes only in `data`", so a compromised app cannot replace its own program files.
- The observability folders are written by the tools, which run in Docker under the user. An app never touches them; it sends telemetry over the network, labelled with its service name.
- **Checked in the code on 2026-12-22: what the app writes on the machine.** The financial data is on Google Drive, not here. Three things are written locally:
  - the log files;
  - the Google Calendar connection file: `CalendarConnectionStore` saves it when the calendar is connected and again during background syncs, and deletes it on disconnect, because it holds the tokens Google issues;
  - the CVM file cache (`Investment:PriceQuotes:Cvm:CacheDirectory`, default `data/cvm-cache`), downloaded price files. Today it is inside the release folder, so every update deletes it, like the logs.
- **`data\` is part of the standard for every app (decided 2026-12-22).** Financial leaves it empty while its data is on Google Drive; it is where the JSON files go if the storage is ever switched to local. `state\` is for files the app can rebuild or reconnect; `data\` is for what must be backed up.
- **Read only:** the Google Drive key file. It goes in `secrets\`, apart from anything the app can write. The Calendar client id and secret are read only too; `deploy.ps1` stamps them into `appsettings.Production.json` in the release folder.
- Today the paths of both Google files are in `scripts/deploy.local.json` and may be in the user profile, which the service account cannot read.
- `scripts/deploy.ps1` publishes to `E:\apps\financial\deploy` instead of the repo's `deploy/` folder.
- What the account does not protect: the financial data itself (the app holds the Google Drive credentials), and a lost phone (only a login in the app helps).
- The observability configuration is shared by several apps, so it may later belong in its own repo. It starts in this repo.

## 16. How the app and the tools link

```mermaid
flowchart TD
    client[Browser or phone]
    proxy[Traefik proxy<br/>routes, switches versions]
    app[Financial app<br/>Windows service]
    drive[(Google Drive<br/>data files)]

    subgraph shared [Docker tools, shared by all apps, E:\apps\observability]
        collector[OTel Collector<br/>spanmetrics, health probe]
        prometheus[(Prometheus<br/>metrics)]
        traces[(Jaeger, later Tempo<br/>traces)]
        loki[(Loki<br/>logs, step 5)]
        grafana[Grafana<br/>dashboards, SLOs, alerts]
    end

    client --> proxy --> app --> drive
    app -- traces, metrics, logs --> collector
    proxy -- traces, metrics --> collector
    collector -. probes /health .-> app
    collector --> prometheus
    collector --> traces
    collector --> loki
    prometheus --> grafana
    traces --> grafana
    loki --> grafana
```

- **Left chain:** a request goes from the browser or phone to Traefik, then to the app. Traefik and the app are Windows programs that start at boot.
- **One door for telemetry:** the app and Traefik both send to the Collector. Traefik's share is how a failed request is still counted when the app is down.
- **The probe goes the other way:** the Collector calls the app's health address every 15 seconds; that feeds the 99.9% availability target.
- **Storage:** each tool keeps its data in a Docker volume or in its own folder; section 11 says which.
- **During an update** two copies of the app exist for a moment, and Traefik moves the traffic from the old one to the new one.
- **Traces:** the course stores traces in Tempo ("os traces vao ficar no Tempo", lesson 03/01). The app uses Jaeger today. Tempo has no screen of its own; traces in Tempo are read in Grafana.

## 17. Open questions

None blocks step 5.

**Read from Jaeger and the log files on 2026-12-22** (the update of 2026-12-21, and about 22 hours of traces)

| What | Value | How it was read |
|---|---|---|
| Downtime of one update | About 25 to 27 seconds | The folder swap finished at 20:57:52 (`deploy-info.txt`); the log says "Now listening" at 20:58:16.9. The stop is a few seconds before the swap. |
| Start of the app, including the load from Google Drive | At most 25 seconds | Same interval. It also contains the time the user took to run `start-web.ps1`, so the real value is lower. |
| Save of CashFlow to Google Drive | 2.1 to 2.6 seconds (12 saves) | Upload spans in Jaeger |
| Save of Investment to Google Drive | 1.5 to 1.7 seconds (4 saves) | Upload spans in Jaeger |
| First save after the machine woke up | 4.4 and 4.7 seconds, then 2.1 | Upload spans at 06:36 on 2026-12-22; the app had been running since the evening before |

- **The load from Google Drive was not in Jaeger.** There was no span before the first request and no download span at all. Fixed in step 4, see section 18.
- The slow first saves after the wake-up confirm the sleep effect described in section 4.
- At 27 seconds an update, the 99.9% budget of about 27 minutes pays for about 60 updates in 28 days.

**Still not measured:** the load from Google Drive alone. The panel "Load time at start-up" on Golden signals shows it after the deploy of step 4.

## 18. Progress of steps 1 to 6

**Step 1, merged on 2026-12-22**

| Piece | Where |
|---|---|
| Collector: receives traces, passes them to Jaeger, derives metrics | `infra/observability/otel-collector.yaml` |
| Prometheus: reads the Collector every 15 seconds, keeps 90 days | `infra/observability/prometheus.yml` |
| Collector, Prometheus and Jaeger started together | `infra/observability/docker-compose.yml` |
| The start script checks the stack instead of starting its own Jaeger | `scripts/deploy-templates/start-web.ps1` |
| The installed app is labelled `production`, seen in both Jaeger and Prometheus | `start-web.ps1` (`OTEL_RESOURCE_ATTRIBUTES`) and `otel-collector.yaml` (`dimensions`) |
| The health probe: every 15 seconds, production only | `infra/observability/otel-collector.yaml` (`http_check`, `metrics/health`) |
| The test container runs beside production on port 8081, labelled `development`, with no health probe. Both labels seen in Prometheus | `docker-compose.yml` |
| `context.md` has an "Observability" section | `context.md` |

**Step 2, merged on 2026-12-23**

| Piece | Where |
|---|---|
| Jaeger stores its traces with Badger, its built-in database, and drops them after 7 days | `infra/observability/jaeger.yaml` |
| The settings file and the `jaeger-data` volume are connected | `infra/observability/docker-compose.yml` |
| Restarting the app no longer starts a new set of series: the Collector groups by service name and environment, not by the random ID of each start | `infra/observability/otel-collector.yaml` (`resource_metrics_key_attributes`) |

- Tested in throwaway containers: traces survive a restart and a forced kill, and disappear when their time is up (tried with a 15-second limit).
- Confirmed on the real stack on 2026-12-23: Jaeger kept 55 app traces across a restart, and an app restart added no new series.
- The volume is mounted on `/tmp` because Jaeger does not run as root and cannot write to a new volume anywhere else ("permission denied").

**After step 2, on 2026-12-23**

| Piece | Where |
|---|---|
| The automatic `health` and `sync-status` calls no longer reach Jaeger; Prometheus still counts them | `infra/observability/otel-collector.yaml` (`filter/polling`, `traces/jaeger`) |

- Why: on 2026-12-23 they were 547 of 553 server requests, so real use was hard to find in Jaeger.
- The cost: a slow or failed call of these two has no trace, only its count and duration in Prometheus.
- Confirmed on the real stack on 2026-12-23: before the change Jaeger got 48 automatic traces in 10 minutes, after it none, while Prometheus kept counting them.

**Step 3, merged on 2026-12-24**

| Piece | Where |
|---|---|
| Grafana 13.4.1 on `127.0.0.1:3000`, with Prometheus and Jaeger as data sources | `infra/observability/docker-compose.yml`, `infra/observability/grafana/datasources.yaml` |
| "Golden signals" dashboard: requests, most used and slowest routes, success rate, failed requests, response times | `infra/observability/grafana/dashboards/golden-signals.json` |
| "SLOs" dashboard: app status, availability, downtime used, error budget left, and each objective against its target | `infra/observability/grafana/dashboards/slos.json` |
| Alerts: "App is down", "App is failing", "Half the error budget is spent" | `infra/observability/grafana/alerts.yaml` |

- Tested on the real app on 2026-12-23: it was stopped for 4 minutes, and "App is down" went from Pending to Firing and back to Normal.
- "App is failing" has never fired, because there has been no 5xx. The same query with 4xx caught the burst of 23 December within a minute.
- "App is down" also fires when its data is missing. The other two stay Normal then, so a stopped Collector gives one alert and not three.
- The alert pages do not refresh by themselves. The "App status" panel on the SLOs dashboard does, every 30 seconds.
- `alerts.yaml` was exported from rules made on the screen. Grafana took the existing rules over by their id, without duplicates.

**What the data showed on 2026-12-24**

| What | Value |
|---|---|
| Downtime used | 9.25 of about 27 minutes, 4 of them from the alert test |
| Reads under 300 ms (2026-12-23) | 93.9%, against a target of 95% |
| Slowest routes | `dashboard`, `allocation-breakdown` and `prices/current`, mostly 0.5 to 1 second |

- **To watch: the start of the day.** On 2026-12-24 five checks in a row (1.25 minutes) failed just after the stack came back, probably because the app was not ready yet. Every day, that would use 35 minutes in 28 days, more than the whole budget. The Windows Service step is the place to fix it.

**Step 4, merged and deployed on 2026-12-24**

| Piece | Where |
|---|---|
| Google Drive panels, from spans the app already sent: "Saves that reached Drive" and "Upload time to Drive" | `slos.json`, `golden-signals.json` |
| Memory and CPU: the app sends .NET's built-in metrics when `Observability:ExportMetrics` is on | `Integrations/Observability`, `start-web.ps1`, `docker-compose.yml` |
| The Collector copies the environment onto each number and drops the ID that changes at every start | `infra/observability/otel-collector.yaml` (`transform/app`, `metrics/app`) |
| The first metric of our own: the age of the oldest change not saved yet, per data file | `UnsavedChangesMetricHostedService.cs`, `DebouncedJsonStorage.cs` |
| The start-up load is recorded: the recorder now exists before the files are read | `ObservabilityServiceCollectionExtensions.cs` |
| Alerts: "Changes are not being saved" and "Memory is too high" | `infra/observability/grafana/alerts.yaml` (group `resources`) |

- "Seconds since last good save", planned at first, was replaced by the age of the oldest unsaved change: with nothing to save, the first grows for days while all is well.
- After a failed save the app tries again only at the next change or when it closes, so a change could wait for days. That is why this alert is critical.
- Both alerts were seen firing in a throwaway Grafana with lower limits, on the numbers of the test container. The 1 GiB limit is a first guess: normal is about 200 to 300 MiB.
- Checked in production after the deploy: memory about 176 MiB, CPU 0.01%, no change waiting.
- The three data files load from Google Drive one after the other: 2.2, 1.5 and 1.3 seconds, about 5 of the 9 seconds of the start. Loading them at the same time could save almost 3 seconds.
- That deploy failed 4 health checks, 1 minute of the budget. Most of it was the wait between the end of the deploy and running the start script.
- Not built: a metric for a price that is stale after a fetch.

**Step 5, merged and deployed on 2026-12-25**

| Piece | Where |
|---|---|
| Loki 3.7.11, 7 days of logs, no port open on the machine | `infra/observability/docker-compose.yml`, `infra/observability/loki.yaml` |
| The app sends its log lines when `Observability:ExportLogs` is on | `Integrations/Observability`, `Program.cs` (`writeToProviders`), `start-web.ps1`, `docker-compose.yml` |
| The Collector passes them to Loki, without the routine lines of `health` and `sync-status` | `infra/observability/otel-collector.yaml` (`logs`, `filter/polling`) |
| A button from a log line to its trace in Jaeger | `infra/observability/grafana/datasources.yaml` (`derivedFields`) |
| "Warnings and errors" panel | `golden-signals.json` |
| The log folder is a setting, so an update no longer deletes the files | `LogFiles:Directory`, `LogDirectory` in `scripts/deploy.local.json` |

- Why the filter: on 2026-12-24 about 9 in 10 lines of the live log were these two calls. Each health check writes 8 lines. Their warnings and errors are kept.
- The compactor deletes old logs only with `retention_enabled: true`; without it the 7 days are ignored.
- The text of a line has extra quotes in Loki (`"GET"`), because of how Serilog passes lines on. The files do not.
- Tested with a dividend lookup of a ticker that does not exist: two warnings with the same trace ID, one with the cause (Google asked for a verification) and one with the result (404), and the button opened the trace.

- Checked in production after the deploy: lines reach Loki without the polling ones, and the log files are in `E:\apps\financial\logs`.

**Step 6, merged on 2026-12-25**

| Piece | Where |
|---|---|
| Tempo 3.1.2, 7 days of traces, no port open on the machine | `infra/observability/docker-compose.yml`, `infra/observability/tempo.yaml` |
| The Collector sends each trace to Jaeger and Tempo; the pipeline `traces/jaeger` is now `traces/storage` | `infra/observability/otel-collector.yaml` |
| Tempo in Grafana, "Related logs" on a trace and "Open in Tempo" on a log line | `infra/observability/grafana/datasources.yaml` |

- Checked on 22 real traces: both tools had exactly the same ones.
- Tested in throwaway containers: the traces survive a forced stop of Tempo, and disappear when their time is up (tried with a 20-second limit).

| To compare | Jaeger | Tempo |
|---|---|---|
| Search | Service, operation, tags, duration | TraceQL, or Traces Drilldown without a query |
| Own screen | Yes, `http://localhost:16686` | No, only in Grafana |
| New trace shows in a search | At once | Up to a minute later |
| From a trace to its logs | Possible in Grafana, not set up | Set up |
| Memory on 2026-12-25 | 105 MiB, with 7 days of traces | 55 MiB, with a few minutes of traces |
| Rough edges found | None | Traces Drilldown lists Prometheus names on the first visit; a reload fixes it |

What a second app in this stack would need is in `infra/observability/README.md` §Adding a second app.

**Always-on, done on 2026-12-25** (pull requests 1784, 1787 and 1788)

| What works | Where |
|---|---|
| The production settings are in the app's file; traces, metrics and logs turn off and on without a restart | `Financial.Api/appsettings.Production.json`, `Integrations/Observability` |
| Every compose file has its place | `infra/` |
| The app runs closed, with Traefik as the way in and Squid, with a list of sites, as the way out | `infra/production` |
| The deploy waits for `/health` and puts the previous version back when it fails (steps 0 and 1 of the update ladder) | `scripts/deploy.ps1` |
| Google Calendar access is limited to the app's own calendar (pull request 1786) | `Integrations/GoogleCalendar` |

- The first switch took about 45 seconds of downtime, seen by the health check. Data loads in about 1.5 seconds a file and a save uploads in 2.3 seconds, as before.
- The app has no login: every device on the home network can open it.

**Left**

- Clean up the first design: the service `Financial`, the rule on `E:` (remove it before the service, with `icacls E:\ /remove:d "NT SERVICE\Financial"`), `AddWindowsService`, the old `deploy` folder and its check in the deploy script, and the old copies of the Google files.
- A daily backup of the data files that the app cannot change.
- A login at the way in.
- Tailscale, to reach the app from the phone away from home.
- Step 3 of the update ladder, two versions side by side, and the k3d lab.
- After one or two weeks: choose Jaeger or Tempo and remove the other, with its button, data source and volume.
- Review the SLO targets and the memory limit after two weeks of data. Decide then whether the price reads stay in the 300 ms objective: they wait for price websites, so each price check lowers it.
- Review how alerts reach the user. They are only seen by opening Grafana, whose alert pages do not refresh. A Windows notification or a banner in the app would need no phone app and no password; neither is tested.
- Optional: rename `otlp/jaeger` to `otlp_grpc/jaeger` in the Collector file. The old name works but the Collector logs it as deprecated.

**First numbers** (one short session on 2026-12-22: 31 API requests, without `sync-status`)

| Signal | Value |
|---|---|
| Traffic | 31 requests over 15 routes; `sync-status` had 13 more |
| Errors | No 5xx |
| Latency | 29 of 31 (93.5%) within 300 ms, against a target of 95% |

- The sample is too small to judge the SLO.
- The two slow requests were `allocation-breakdown` and `dashboard`, about 1 second each. In the dashboard's trace, about 830 of 993 ms were two calls to the exchange-rate service (Frankfurter).
- `sync-status` is left out of the SLO queries: its frequent, fast calls would make the result look better than it is.

**Queries** (metrics stored before the label was added on 2026-12-22 are left out)

```promql
sum by (http_route) (traces_span_metrics_calls_total{deployment_environment_name="production", span_kind="SPAN_KIND_SERVER", http_route=~"/api/.*", http_route!~".*/(sync-status|health)"})

sum(traces_span_metrics_calls_total{deployment_environment_name="production", span_kind="SPAN_KIND_SERVER", http_response_status_code=~"5.."}) or vector(0)

sum(traces_span_metrics_duration_seconds_bucket{deployment_environment_name="production", span_kind="SPAN_KIND_SERVER", http_route=~"/api/.*", http_route!~".*/(sync-status|health)", le="0.3"})
/
sum(traces_span_metrics_duration_seconds_count{deployment_environment_name="production", span_kind="SPAN_KIND_SERVER", http_route=~"/api/.*", http_route!~".*/(sync-status|health)"})

avg_over_time(httpcheck_status{http_status_class="2xx", deployment_environment_name="production"}[28d]) * 100
```

## 19. Where this ends up

The main decisions about the observability stack, with the rejected options, are in `docs/decisions/ADR-003-observability-stack.md`.

`context.md` has an "Observability" section since step 1, so a reader can tell what exists.

- **At the end of each step**, `context.md` gets what exists by then: the tools, what each one measures, the SLOs, and where the configuration is. It describes only what is running, never the plan. `infra/observability/README.md` describes the stack and how to change it, and `README.md` keeps the app's settings.
- **When the plan is finished**, this file moves from `docs/pending/` to `docs/completed/`, as the record of the options and the reasons.
