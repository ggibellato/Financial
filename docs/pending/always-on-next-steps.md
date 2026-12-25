# What is still open for the always-on app

Written 2026-12-25, when the app went live in its closed container. A session with no other context can start here.

**How to use it:** pick one item, read its part, and answer its open questions first. Each item is its own piece of work, with its own branch and pull request. When an item is done, delete it here. When the last one is gone, delete this file.

## Order

| # | Item | Why | When |
|---|---|---|---|
| 1 | [Daily backup](#1-daily-backup) | Nothing else brings the data back after a mistake or an attack | Next, when the user says so |
| 2 | [Login in the app](#2-login-in-the-app) | Every device on the home network can open the app | Later |
| 3 | [Phone away from home](#3-phone-away-from-home-tailscale) | The app can be opened only at home | Later. Decide it together with the login |
| 4 | [Review after two weeks](#4-review-after-two-weeks) | Jaeger or Tempo, the targets, the memory limit | **Scheduled: Friday 8 January 2027, 10:00** |
| 5 | [Alerts that reach the user](#5-alerts-that-reach-the-user) | An alert is seen only by opening Grafana | Open, no decision |
| 6 | [Two versions side by side](#6-two-versions-side-by-side-then-kubernetes) | Updates without downtime. For learning | Last |
| 7 | [Small things](#7-small-things) | | Any time |

## Where things are today

- The app runs in Docker behind two proxies: Traefik (`door-in`) and Squid (`door-out`). How it works and the daily commands: `infra/production/README.md`. Why: `docs/decisions/ADR-004-closed-container.md`.
- Its files are in `E:\apps\financial`: `config`, `secrets`, `state`, `logs`. The data is on Google Drive, in `data-investment.json.gz`, `data-cashflow.json.gz` and `data-fx-rates.json.gz`.
- `scripts/deploy.ps1` builds, switches, checks `/health` and goes back to the previous version when the new one fails. An update costs about 15 to 45 seconds.
- The tools that measure it: `infra/observability/README.md` and `docs/decisions/ADR-003-observability-stack.md`.
- The full plan, with every option and measurement: `docs/completed/app-instrumentation-and-always-on.md`. "Plan §8" below means its section 8.

## How the user wants to work

- This is for learning. The user takes part in each step: a short summary first, then questions with options, pros and cons, and a recommendation.
- The user creates the configuration files and runs the commands, one step at a time. The assistant explains, tests first with test data and checks afterwards. The assistant writes the C#, scripts and documents, and the user reads them before any push.
- **Test before recommending.** Two ideas of 2026-12-25 looked right and failed or cost too much when tried.
- **Closed by default.** The user prefers one mechanism that closes everything and opens what is needed, over a list of things to block.

---

## 1. Daily backup

**Goal:** dated copies of the three data files, in a place the app cannot reach.

**Why:** the app and its Google key can change the files on Drive. A bug, a wrong edit or an attack would be saved over the good data. Whether Google Drive keeps older versions of these files, and for how long, was not checked.

**Proposed on 2026-12-25, not decided:**

| Part | Proposal |
|---|---|
| Runs | Once a day with Windows Task Scheduler, or at the next sign-in when the computer was off |
| How | A script outside Docker downloads the files from Drive. It uses the same key but asks Google for the read-only permission, so it cannot damage the originals |
| Keeps | 30 daily copies, then one a month for a year |
| Checks | Each file opens, is not empty and is not suddenly much smaller. When something looks wrong, it keeps the older copies and says so |

**To decide:**

1. **Where do the copies go?** `E:\bkp\financial` (recommended first: no work once set up) or that plus a second place, such as a USB disk. Only a second place survives a virus on this computer or its loss.
2. **How does a failure reach the user?** A file nobody opens is not a warning. Item 5 has the same question.

**Done when:** copies appear every day, a failure is noticed, and **one copy was restored for a test** into the local app, not only downloaded.

## 2. Login in the app

**Goal:** nobody uses the app without signing in. The user decided on 2026-12-25 that the login is **inside the app**, not at Traefik.

**It needs a PRD first** (`prd-writer`): it changes the API, the web app and the tests.

**Know this before choosing:** at home the phone opens `http://192.168.1.65:8080`, without HTTPS.

| Option | On this computer | On the phone at home, today | With an HTTPS address (item 3) |
|---|---|---|---|
| **A. One password**, kept as a hash, with a sign-in cookie | Works | Works, but the password and the cookie travel unencrypted | Works |
| **B. Sign in with Google**, only the user's account | Works | Does not work: Google accepts plain HTTP and raw IP addresses only for `localhost` | Works |
| **C. Passkey** (fingerprint, face or Windows Hello) | Works | Does not work: browsers need HTTPS, except on `localhost` | Works |

So the HTTPS address of item 3 decides which options are real. Deciding both together avoids building the login twice.

**What must be thought through:**

- **What stays open:** `/api/v1/financial/health` is called without a login by the Collector every 15 seconds and by the deploy script. It must keep answering, and it gives no data away. The web page itself must load to show the sign-in.
- **The Google Calendar return address** (`integrations/calendar/callback`) is opened by a redirect from Google and must keep working.
- **How long a sign-in lasts,** and how to end all sign-ins at once when a device is lost.
- **Wrong passwords** (option A): slow down repeated tries and show them in the logs, never the password itself.
- **Where the keys of the cookie live:** the container's files are read-only, so they belong in `state`. Otherwise every deploy signs everybody out.
- **Requests sent by other websites:** with a cookie, saving must be protected against them (`SameSite`, or a token).
- **Swagger** is open today in every environment.
- **Tests:** `ApiEndpointTests`, the Playwright specs and the parity script call the API without a login. The test container and `dotnet run` need a simple way in.
- **An ADR,** and the documents that say "no sign-in, by design": `README.md`, `docs/baseline/README.md`, `docs/baseline/06-api.md`, and the CodeQL notes in `docs/ci-affected-pipeline.md`.

**Done when:** a device without a sign-in sees only the sign-in page, every other API address answers 401, and the health check, the calendar and the deploy still work.

## 3. Phone away from home (Tailscale)

**Goal:** open the app from the phone anywhere, with nothing open to the internet.

**How it would work:** Tailscale connects the user's own devices privately. `tailscale serve --bg 8080` gives the app an HTTPS address, `https://<computer>.<tailnet>.ts.net`, that only those devices can open. The request goes to `door-in`, like any other.

**Fixed rule:** never `tailscale funnel` and never a port opened on the router. Both put the app on the internet.

**To decide:** it needs the Tailscale app on the phone. On another subject (alerts) the user did not want an extra app there, so ask first.

**Steps, not tested yet:**

1. Install Tailscale on the computer and the phone, with the same account and two-step verification.
2. In its admin page, turn on MagicDNS and HTTPS certificates, and turn off key expiry for the computer.
3. On the computer, turn on "Run unattended" and run `tailscale serve --bg 8080`.
4. Add the `ts.net` name to the rule in `infra/production/routes.yml`. Without it, `door-in` answers 404.
5. Connecting the calendar from that address needs its return address registered with Google (`docs/google-setup.md`).

**Limits:** the computer must be on, awake and signed in to Windows. The user keeps it sleeping when unused.

**Done when:** with home Wi-Fi off, the phone opens the app and saves a change, and a device outside the user's network cannot.

## 4. Review after two weeks

Scheduled in the Claude app as "Jaeger or Tempo, and review the targets" for 8 January 2027 at 10:00. It only reads and reports. If it did not run, do this by hand:

- **Jaeger or Tempo.** Both hold the same traces. Choose one, then remove the other with its button, data source, exporter and volume, and write the choice in ADR-003. Compared so far: Jaeger has its own page and finds a new trace at once. Tempo lives inside Grafana, links to the logs both ways and uses less memory, but a new trace takes up to a minute to show in a search.
- **Targets** (`context.md` §Observability). Compare them with the data. Decide whether price reads stay in "95% of reads under 300 ms": they wait for other websites, and one price check lowers the figure.
- **Memory.** The app used about 230 MiB on 2026-12-25, and its container may use 1 GiB. Check the usual and highest use, then the limit and the memory alert.

## 5. Alerts that reach the user

**Problem:** the five alerts are visible only in Grafana, and its alert pages do not refresh by themselves.

**Rejected by the user:** an app on the phone (ntfy, Telegram) and anything that stores a password (email).

**Ideas, not tested:** a Windows notification, or a banner in the app itself, like the one for payments due. The banner needs no new tool but cannot say that the app is down.

**Done when:** a failed save or a stopped app is noticed within minutes, without opening Grafana.

## 6. Two versions side by side, then Kubernetes

**Goal:** learn updates without downtime. Not needed for daily use.

**Why it is hard here:** each running copy holds the whole data in memory and saves whole files. Two copies at once overwrite each other. So the old one must stop accepting changes and save, then the new one loads, and only then does the traffic move.

**What is missing:**

- a read-only mode in the API, and a message for it in the web app;
- a second app container, and Traefik switching between the two (it already stands in front);
- a deploy script that does these steps in order.

A release that changes the version of a data file cannot run side by side with the old one. Details: plan §8 (ladder, step 3) and §13 (handover without stopping reads).

**The Kubernetes lab (k3d)** comes after it, with test data only. The installed app stays on Docker Compose.

**Done when:** an update during constant reading shows no failed request in Grafana, and no change is lost.

## 7. Small things

- **Updates of the pinned images.** Dependabot watches only the `Dockerfile`. Nobody watches Traefik, Squid and the six observability tools in `infra/`. Check whether Dependabot can follow compose files, or look at them by hand every few months.
- **Collector:** rename `otlp/jaeger` to `otlp_grpc/jaeger`. The old name works, but the Collector logs it as deprecated. Not needed if Jaeger goes (item 4).
- **The `production` label** repeats .NET's own environment name. The app could set it, and the setting could go from both the installed app and the test container.
- **The three data files load one after the other** at start, about 1.5 seconds each. Loading them together would make every update shorter.
- **A second app** in the same observability stack: what must change is in `infra/observability/README.md` §Adding a second app.
