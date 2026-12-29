# What is still open for the always-on app

Written 2026-12-25, when the app went live in its closed container. A session with no other context can start here.

**How to use it:** pick one item, read its part, and answer its open questions first. Each item is its own piece of work, with its own branch and pull request. When an item is done, delete it here. When the last one is gone, delete this file.

## Order

| # | Item | Why | When |
|---|---|---|---|
| 2, 3 | [Remote access with a sign-in](#2-and-3-remote-access-with-a-sign-in) | Every device on the home network can open the app, and it can be opened only at home | **Next:** starts with the read-only role, [P79](../technical/prd/P79-prd-read-only-access/prd-read-only-access.md) |
| 4 | [Review after two weeks](#4-review-after-two-weeks) | Jaeger or Tempo, the targets, the memory limit | **Scheduled: Friday 8 January 2027, 10:00** |
| 6 | [Two versions side by side](#6-two-versions-side-by-side-then-kubernetes) | Updates without downtime. For learning | After remote access |
| 7 | [Small things](#7-small-things) | | Any time |

## Where things are today

- The app runs in Docker behind two proxies: Traefik (`door-in`) and Squid (`door-out`). How it works and the daily commands: `infra/production/README.md`. Why: `docs/technical/adr/ADR-004-closed-container.md`.
- Its files are in `E:\apps\financial`; what each folder holds: `docs/baseline/12-deployment.md` §Install folder. The data is on Google Drive, in `data-investment.json.gz`, `data-cashflow.json.gz` and `data-fx-rates.json.gz`.
- `scripts/deploy.ps1` builds, switches, checks `/health` and goes back to the previous version when the new one fails. An update costs about 15 to 45 seconds.
- The tools that measure it: `infra/observability/README.md` and `docs/technical/adr/ADR-003-observability-stack.md`. Its alert emails: `infra/alert-email/README.md` and `docs/technical/adr/ADR-005-alert-emails.md`.
- The full plan, with every option and measurement: `docs/completed/app-instrumentation-and-always-on.md`. "Plan §8" below means its section 8.

## How the user wants to work

- This is for learning. The user takes part in each step: a short summary first, then questions with options, pros and cons, and a recommendation.
- The user creates the configuration files and runs the commands, one step at a time. The assistant explains, tests first with test data and checks afterwards. The assistant writes the C#, scripts and documents, and the user reads them before any push.
- **Test before recommending.** Two ideas of 2026-12-25 looked right and failed or cost too much when tried.
- **Closed by default.** The user prefers one mechanism that closes everything and opens what is needed, over a list of things to block.

---

## 2 and 3. Remote access with a sign-in

**Goal:** use the app and Grafana from the phone, away from home, after signing in with Google.

The user decided on 2026-12-26 to give the app a public address through Tailscale Funnel, with Google sign-in in front of it. On 2026-12-29 they put it before item 6 and chose to start with a read-only role for a second user. Decisions, design, rules and steps: [remote-access-plan.md](remote-access-plan.md).

## 4. Review after two weeks

Scheduled in the Claude app as "Jaeger or Tempo, and review the targets" for 8 January 2027 at 10:00. It only reads and reports. If it did not run, do this by hand:

- **Jaeger or Tempo.** Both hold the same traces. Choose one, then remove the other with its button, data source, exporter and volume, and write the choice in ADR-003. Compared so far: Jaeger has its own page and finds a new trace at once. Tempo lives inside Grafana, links to the logs both ways and uses less memory, but a new trace takes up to a minute to show in a search.
- **Targets** (`context.md` §Observability). Compare them with the data. Decide whether price reads stay in "95% of reads under 300 ms": they wait for other websites, and one price check lowers the figure.
- **Memory.** The app used about 230 MiB on 2026-12-25, and its container may use 1 GiB. Check the usual and highest use, then the limit and the memory alert.

## 6. Two versions side by side, then Kubernetes

**Goal:** learn updates without downtime. Not needed for daily use.

**Decided by the user on 2026-12-29:** a blue-green update, not load balancing. One version serves everything until the other is ready to replace it.

**Why it is hard here:** each running copy holds the whole data in memory and saves whole files. Two copies at once overwrite each other. So the old one must stop accepting changes and save, then the new one loads, and only then does the traffic move. The old one keeps answering reads meanwhile. If the new one fails its check, the old one accepts changes again: nothing changed since it stopped, so nothing is lost.

**What it gains, measured on 2026-12-29:** a normal update costs about 15 seconds, so 40 in 28 days use about 10 of the 27 minutes the 99.9% target allows. The 99.00% shown that day comes mostly from the go-live and the days before it. The 7 minutes of 2026-12-28 were the import of the assets spreadsheet, the last one the user has, so no more imports are expected. A release that needs a data file migrated first can also keep reads running: the old version stays read-only during the migration, so only the time without saves is longer (plan §13).

**What is missing:**

- a read-only mode in the API, and a message for it in the web app. P79 builds the rule that refuses saves; the handover can reuse it;
- proof that the old version's last save reached Google Drive before the new one loads. Today's flush at shutdown gives up after 8 seconds without an error;
- a second app container, and Traefik switching between the two (it already stands in front);
- a deploy script that does these steps in order.

When a release changes the version of a data file, the old version can't save again after the migration. Going back then means restoring the backup. Details: plan §8 (ladder, step 3) and §13 (handover without stopping reads).

**The Kubernetes lab (k3d)** comes after it, with test data only. The installed app stays on Docker Compose.

**Done when:** an update during constant reading shows no failed request in Grafana, and no change is lost.

## 7. Small things

- **Nothing reports that the computer is off or offline.** The alert script could expect a regular signal and email when it stops. Left out because the computer sleeps by design for now, and each sleep would look like a failure.
- **"App is down" after the computer sleeps: not tested.** It fires when the health check has no data for 2 minutes, so waking the computer could send a false alarm. If one arrives while the app is fine, change the rule in `infra/observability/grafana/alerts.yaml`.
- **A second app** in the same observability stack: what must change is in `infra/observability/README.md` §Adding a second app.
