# What is still open for the always-on app

Written 2026-12-25, when the app went live in its closed container. A session with no other context can start here.

**How to use it:** pick one item, read its part, and answer its open questions first. Each item is its own piece of work, with its own branch and pull request. When an item is done, delete it here. When the last one is gone, delete this file.

## Order

| # | Item | Why | When |
|---|---|---|---|
| 4 | [Review after two weeks](#4-review-after-two-weeks) | Jaeger or Tempo, the targets, the memory limit | **Scheduled: Friday 8 January 2027, 10:00** |
| 6 | [Two versions side by side](#6-two-versions-side-by-side-then-kubernetes) | Updates without downtime. For learning | **Postponed** by the user on 2027-01-01, no date |
| 7 | [Small things](#7-small-things) | | Any time |

## Where things are today

- The app runs in Docker behind two proxies, Traefik (`door-in`) and Squid (`door-out`), and a Google sign-in, on this computer and on a public address. How it works and the daily commands: `infra/production/README.md`. Why: `docs/technical/adr/ADR-004-closed-container.md` and `ADR-006-public-address-with-google-sign-in.md`. When something goes wrong: `docs/emergency.md`.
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

## 4. Review after two weeks

Scheduled in the Claude app as "Jaeger or Tempo, and review the targets" for 8 January 2027 at 10:00. It only reads and reports. If it did not run, do this by hand:

- **Jaeger or Tempo.** Both hold the same traces. Choose one, then remove the other with its button, data source, exporter and volume, and write the choice in ADR-003. Compared so far: Jaeger has its own page and finds a new trace at once. Tempo lives inside Grafana, links to the logs both ways and uses less memory, but a new trace takes up to a minute to show in a search.
- **Targets** (`context.md` §Observability). Compare them with the data. Decide whether price reads stay in "95% of reads under 300 ms": they wait for other websites, and one price check lowers the figure.
- **Memory.** The app used about 230 MiB on 2026-12-25, and its container may use 1 GiB. Check the usual and highest use, then the limit and the memory alert.

## 6. Two versions side by side, then Kubernetes

**Postponed by the user on 2027-01-01, with no date.** Nothing depends on it. Start it only when the user asks.

**Goal:** learn updates without downtime. Not needed for daily use.

**Decided by the user on 2026-12-29:** a blue-green update, not load balancing. One version serves everything until the other is ready to replace it.

**Why it is hard here:** each running copy holds the whole data in memory and saves whole files. Two copies at once overwrite each other. So the old one must stop accepting changes and save, then the new one loads, and only then does the traffic move. The old one keeps answering reads meanwhile. If the new one fails its check, the old one accepts changes again: nothing changed since it stopped, so nothing is lost.

**What it gains, measured on 2026-12-29:** a normal update costs about 15 seconds, so 40 in 28 days use about 10 of the 27 minutes the 99.9% target allows. The 99.00% shown that day comes mostly from the go-live and the days before it. The 7 minutes of 2026-12-28 were the import of the assets spreadsheet, the last one the user has, so no more imports are expected.

**What is missing:**

- a read-only mode in the API, and a message for it in the web app. P79 built the rule that refuses saves; the handover can reuse it;
- proof that the old version's last save reached Google Drive before the new one loads. Today's flush at shutdown gives up after 8 seconds without an error;
- a second app container, and Traefik switching between the two (it already stands in front);
- a deploy script that does these steps in order.

A release that migrates a data file can also keep reads running, but going back then means restoring the backup: plan §13. The update steps: plan §8 (ladder, step 3).

**The Kubernetes lab (k3d)** comes after it, with test data only. The installed app stays on Docker Compose.

**Done when:** an update during constant reading shows no failed request in Grafana, and no change is lost.

## 7. Small things

- **Nothing reports that the computer is off or offline.** The alert script could expect a regular signal and email when it stops. Left out because the computer sleeps by design for now, and each sleep would look like a failure.
- **"App is down" after the computer sleeps: not tested.** It fires when the health check has no data for 2 minutes, so waking the computer could send a false alarm. If one arrives while the app is fine, change the rule in `infra/observability/grafana/alerts.yaml`.
- **A second app** in the same observability stack: what must change is in `infra/observability/README.md` §Adding a second app.
- **Wake the computer from the phone.** While it sleeps, remote access fails. The user will investigate Wake-on-LAN: whether the router or another always-on device at home can send the signal without opening a router port, and whether this computer wakes from it. After a restart, someone must still sign in to Windows before Docker starts.
- **The flood test with the real data.** The limits on the public address were tried with test data only ([rule 16](../../infra/production/sign-in-rules.md)).
- **The monitoring still reads its settings from the repo folder.** The containers of `infra/observability` mount their files from there, so switching a branch can change the alerts and dashboards at their next restart. The installed app no longer has this problem: each deploy gives it its own copy.
- **A way out with a list of sites for the public containers.** Tailscale and the sign-ins can connect to the whole internet and to what this computer offers. A door out with a list of allowed sites, as the app has, would close that. Not known: whether Funnel works through one.
- **Grafana shares the address of the app.** A flaw that runs a stranger's script inside Grafana could act in the app as the person signed in, because a browser treats `/grafana` and the app as one website. The way to close it is a public address of its own for Grafana, which needs a second Tailscale machine and a third sign-in.
- **A copy of the backups outside Google.** The data and its backups are in the same Google account, so whoever takes it over can delete both. The user decides whether to keep a copy elsewhere, and how often.
- **An attack-style test of the API.** OWASP ZAP sends bad requests to a running app and looks for holes; the scans of today only read the code, the packages and the container. Run it on a local copy with test data, never on the installed app or its public address. Not decided: by hand now and then, or in the nightly run.
- **Sort the open code scanning alerts.** Only High and Critical ones block a pull request, so the Medium and Low ones of CodeQL and Trivy pile up unread. Go through them once: fix, or dismiss with a reason ([how](../ci-affected-pipeline.md#security-scanning)). Keep what they say out of this public repository.
