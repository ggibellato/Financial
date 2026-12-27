# What is still open for the always-on app

Written 2026-12-25, when the app went live in its closed container. A session with no other context can start here.

**How to use it:** pick one item, read its part, and answer its open questions first. Each item is its own piece of work, with its own branch and pull request. When an item is done, delete it here. When the last one is gone, delete this file.

## Order

| # | Item | Why | When |
|---|---|---|---|
| 2, 3 | [Remote access with a sign-in](#2-and-3-remote-access-with-a-sign-in) | Every device on the home network can open the app, and it can be opened only at home | **Planned:** first step not started |
| 4 | [Review after two weeks](#4-review-after-two-weeks) | Jaeger or Tempo, the targets, the memory limit | **Scheduled: Friday 8 January 2027, 10:00** |
| 5 | [Alerts that reach the user](#5-alerts-that-reach-the-user) | An alert is seen only by opening Grafana | **Next.** Needed before step 5 of the remote access plan |
| 6 | [Two versions side by side](#6-two-versions-side-by-side-then-kubernetes) | Updates without downtime. For learning | Last |
| 7 | [Small things](#7-small-things) | | Any time |

## Where things are today

- The app runs in Docker behind two proxies: Traefik (`door-in`) and Squid (`door-out`). How it works and the daily commands: `infra/production/README.md`. Why: `docs/technical/adr/ADR-004-closed-container.md`.
- Its files are in `E:\apps\financial`: `config`, `secrets`, `state`, `logs`. The data is on Google Drive, in `data-investment.json.gz`, `data-cashflow.json.gz` and `data-fx-rates.json.gz`.
- `scripts/deploy.ps1` builds, switches, checks `/health` and goes back to the previous version when the new one fails. An update costs about 15 to 45 seconds.
- The tools that measure it: `infra/observability/README.md` and `docs/technical/adr/ADR-003-observability-stack.md`.
- The full plan, with every option and measurement: `docs/completed/app-instrumentation-and-always-on.md`. "Plan §8" below means its section 8.

## How the user wants to work

- This is for learning. The user takes part in each step: a short summary first, then questions with options, pros and cons, and a recommendation.
- The user creates the configuration files and runs the commands, one step at a time. The assistant explains, tests first with test data and checks afterwards. The assistant writes the C#, scripts and documents, and the user reads them before any push.
- **Test before recommending.** Two ideas of 2026-12-25 looked right and failed or cost too much when tried.
- **Closed by default.** The user prefers one mechanism that closes everything and opens what is needed, over a list of things to block.

---

## 2 and 3. Remote access with a sign-in

**Goal:** use the app and Grafana from the phone, away from home, after signing in with Google.

The user decided on 2026-12-26 to give the app a public address through Tailscale Funnel, with Google sign-in in front of it. Decisions, design, rules and steps: [remote-access-plan.md](remote-access-plan.md).

## 4. Review after two weeks

Scheduled in the Claude app as "Jaeger or Tempo, and review the targets" for 8 January 2027 at 10:00. It only reads and reports. If it did not run, do this by hand:

- **Jaeger or Tempo.** Both hold the same traces. Choose one, then remove the other with its button, data source, exporter and volume, and write the choice in ADR-003. Compared so far: Jaeger has its own page and finds a new trace at once. Tempo lives inside Grafana, links to the logs both ways and uses less memory, but a new trace takes up to a minute to show in a search.
- **Targets** (`context.md` §Observability). Compare them with the data. Decide whether price reads stay in "95% of reads under 300 ms": they wait for other websites, and one price check lowers the figure.
- **Memory.** The app used about 230 MiB on 2026-12-25, and its container may use 1 GiB. Check the usual and highest use, then the limit and the memory alert.

## 5. Alerts that reach the user

**Problem:** the five alerts are visible only in Grafana, and its alert pages do not refresh by themselves.

**Rejected by the user:** an app on the phone (ntfy, Telegram) and anything that stores a password (email).

**Needed by:** step 5 of [remote-access-plan.md](remote-access-plan.md), whose attack alerts must reach the phone. So the alert must arrive away from the computer.

**To test first:** a Google Apps Script in the user's own account that emails the user, as the backup's warnings do, with no password stored. Grafana calls the script's web address when an alert fires. To check:

- The address works as a key: whoever knows it can send false alerts. It goes in a secrets file, never in the repository.
- Grafana's container can reach Google.
- Google's daily limit on emails from a script is enough when an alert repeats.

**Not covered by it:** "the computer is off or asleep" cannot be reported from that computer. It needs something outside, and the computer sleeps by design for now.

**Other ideas, not tested:** a Windows notification, or a banner in the app itself, like the one for payments due. Neither reaches the user away from the computer, and the banner cannot say that the app is down.

**Done when:** a failed save or a stopped app is noticed within minutes on the phone, without opening Grafana.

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

- **A second app** in the same observability stack: what must change is in `infra/observability/README.md` §Adding a second app.
