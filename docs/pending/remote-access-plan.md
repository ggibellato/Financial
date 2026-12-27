# Remote access: plan

Written 2026-12-26, changed on 2026-12-27 after an independent security review. Nothing here is built or tested yet. It replaces items 2 and 3 of [always-on-next-steps.md](always-on-next-steps.md); how the user wants to work is described there.

**Goal:** use the app and Grafana from the phone, away from home, with nothing to install on the phone or on Windows and nothing to pay.

## Decided by the user on 2026-12-26

| Decision | Consequence |
|---|---|
| Nothing installed on the phone or on Windows, and no paid domain | No private network. The address is public, and the sign-in is the main protection |
| Tailscale Funnel, in a Docker container | Free HTTPS address, no router port, home IP hidden. **This ends the rule "never `tailscale funnel`".** Opening a router port stays forbidden |
| Google sign-in in front of the app | Replaces the decision of 2026-12-25 for a login inside the app |
| Only the user's own Google account | One allowed email. The address is private: never write it in a tracked file |
| The computer keeps sleeping when unused, for now | Remote access fails while it sleeps, or before someone signs in to Windows. Accepted |
| A sign-in lasts 7 days | The browser asks again after that |
| Security updates: GitHub emails and a faster Dependabot | GitHub emails the user about releases and security reports of the public-facing programs, and Dependabot checks daily with no wait (step 6). How it runs today: `docs/ci-affected-pipeline.md` §Security scanning. The user still merges and deploys |
| The phone can save, not only read | A flaw in the sign-in would let a stranger change data, not only see it. Accepted, because the nightly backup brings changed data back (first nightly run confirmed on 2026-12-27). Copies are kept 30 days, plus 30 in the trash ([infra/drive-backup](../../infra/drive-backup/README.md)): a small wrong change noticed later is lost |

**The accepted risk:** oauth2-proxy is the only lock on the public address. The rules below make a mistake in it less likely. The backup limits the damage of a change, not of reading: nothing undoes a stranger having seen the finances.

## Proposed design

```mermaid
flowchart LR
    phone["Phone browser"] -- HTTPS --> funnel["Tailscale container<br/>Funnel, port 443"]
    funnel --> signin["oauth2-proxy<br/>Google sign-in, one email"]
    signin -- signed in --> doorin["door-in (Traefik)"]
    doorin --> app["app"]
    doorin -- "/grafana" --> grafana["Grafana<br/>its own login too"]
    pc["This computer"] -- "localhost:8080" --> doorin
```

**The sign-in stands in the path, not beside it.** Traefik could instead ask oauth2-proxy about each request (`ForwardAuth`), but that relies on forwarded headers, the subject of several past reports in both programs. In the path, a public request has no way around it.

**Grafana under `/grafana`** needs one address and one sign-in.

## Rules

1. **Every public address needs the sign-in,** with no exceptions, health check and Swagger included.
2. **oauth2-proxy sets only what this rule lists.** One tracked settings file holds the options. The container's environment and command set none, because oauth2-proxy reads both; only the address, the client id and the secrets come from untracked files (rules 5 and 9). Allowed: the Google provider, the client id and secret, the allowed-emails file, the cookie secret and the cookie options of rule 8 with a life of 7 days, `redirect-url`, `http-address`, one `upstream` for `door-in`, `pass-host-header` and the log options of step 5. This keeps out `skip-auth-route`, `skip-auth-regex`, `trusted-ip`, `ping-user-agent` and `gcp-healthchecks`: its five critical login bypasses between July 2025 and October 2026 each needed one of them, and the next may need another.
3. **The latest oauth2-proxy, never older than 7.15.5.** One fix in the 7.15 line was incomplete and needed a second release. Leave `reverse-proxy` off and give the return address in `redirect-url`: the forwarded-header flaws then do not apply. If it must be on, set `trusted-proxy-ip`: by default it trusts every address.
4. **Allow the exact email, from a file.** Never `email-domain=*`.
5. **One secrets folder per container, and none of them is `E:\apps\financial\secrets`,** because the app can read that folder. They sit beside it, as `alert-secrets` already does, and each container mounts only its own:

   | Container | Its folder holds |
   |---|---|
   | Tailscale | The join key (removed after step 4) and the state folder, with the machine's key and the certificate's private key |
   | oauth2-proxy | The Google client id and secret, the cookie secret and the allowed email, mounted read-only |

   Whoever reads the cookie secret can forge a sign-in without Google, so the Tailscale container, the one the internet talks to first, must not see it.
6. **A Google client of its own,** separate from the Calendar one.
7. **Port 8080 only on this computer.** The phone uses the public address at home too. This closes today's gap, where any device on the home network opens the app without a sign-in.
8. **Other websites must not be able to save through the user's sign-in:** the cookie is `Secure` and `HttpOnly`, and `cookie-samesite` is set to `lax` by hand, because oauth2-proxy sets nothing by default. `lax` still sends the cookie when another site links to a GET, so `door-in` refuses those too: on every route, public and local, it refuses a request under `/api` whose `Sec-Fetch-Site` header says `cross-site` or `same-site`. A browser sets that header on every request another website causes; the Collector and the deploy script send none and still pass. So a GET that saves is no longer a hole, and a website open on this computer cannot call the app on port 8080 either. One exception: the calendar's return address, `/api/v1/financial/integrations/calendar/callback`, which Google's page opens and its own `state` value protects.
9. **The public address is not a secret.** Every HTTPS certificate name is published in a public ledger, so scanners find the address within hours. Give the Tailscale machine a name that says nothing about its use. **This repository is public: never commit the allowed email or any key.** Keep the address out of tracked files too, so the repository does not point at the running app; this is tidiness, not protection.
10. The new containers are closed like the others (ADR-004, point 2), with exact versions.
11. **One network per hop; each new one has two members.** A container joins only the networks of this table and of the files that exist today:

    | Network | Members | Carries |
    |---|---|---|
    | New, public side | Tailscale, oauth2-proxy | Requests from the internet, not signed in yet |
    | New, signed-in side | oauth2-proxy, `door-in` | Signed-in requests |
    | `inside` (exists) | `door-in`, app, `door-out` | As today |
    | New, Grafana side | `door-in`, Grafana | `/grafana` |

    - Tailscale sees only oauth2-proxy, so a wrong line in its settings cannot publish anything that has no sign-in.
    - Grafana stays off `inside`: it can reach the internet, and the app must keep no neighbour that can. Prometheus, Jaeger, Loki and Tempo join none of the new networks.
    - If oauth2-proxy needs a network to reach Google ("To test" below), that is a fifth row, added here first.
12. **Only this computer gets the app without a sign-in.** Today `door-in` answers with no sign-in to every container on a network it shares, whatever host name the request carries, and Grafana becomes one of them. A second path is `host.docker.internal`, which the Collector's health check uses. From Grafana's container, neither path may give app data. How is under "To test", to settle before step 1.

## Steps

**For step 5:** alerts already reach the user by email, through the script in [infra/alert-email](../../infra/alert-email/README.md). Its limit of 20 emails a day is shared by every alert.

Each step ends with something checked. Steps 1 to 5 use test data and their own containers, never the installed app or ports 8080 and 8081.

1. **Sign-in, local only.** Create the Google client and run oauth2-proxy, Traefik and the app with test data on `localhost`, its port open to this computer only. Register the future `ts.net` return address in the Google client as well: if Google refuses it, the design changes before anything else is built.
   *Check:* a container reaches that port through `host.docker.internal`, as the Collector's health check will have to. No sign-in, no data, on the page, API, Swagger and health addresses. Another Google account is refused. A save sent from another website fails, and so does a link from another website to any address under `/api`, on the public route and on the local one; the app's own pages still load and save. The settings file, the environment and the command of oauth2-proxy set nothing outside the list of rule 2. The app cannot read oauth2-proxy's secrets folder, and oauth2-proxy is not on `inside`.
2. **Grafana.** Serve it under `/grafana` behind the same sign-in. Create a viewer account for the phone.
   *Check:* the dashboards open with the viewer account, and the local links and "Related logs" still work. The admin password is not `admin`. From Grafana's container, no request gets app data, by either path of rule 12. Signed in as the viewer, open `/grafana/api/v1/provisioning/contact-points`: if it shows the address and the token of the alert script, decide as "Still open" says.
3. **Expired sign-in.** Let it expire while a form is open.
   *Check:* the web app says so and nothing is saved by half. It may need a small change in `Financial.Web`.
4. **Public, with test data.** Add the Tailscale container and turn on Funnel. Turn off the machine's key expiry: otherwise access stops after 180 days. Do not tag the machine instead: Funnel's default permission covers users, and a tagged machine belongs to none, so it would probably need a permission of its own (from Tailscale's documents, not tested). The join key is needed once: remove it afterwards.
   *Check:* from the phone on mobile data, repeat the browser checks of steps 1 to 3. From inside the Tailscale container, the oauth2-proxy secrets folder does not exist and only oauth2-proxy answers on the network. Test both ways to turn off public access: the command on this computer, and removing the machine in Tailscale's admin console from another browser.
5. **Watching for attacks.** Send the logs of oauth2-proxy and Traefik to Loki; today only the app's logs are there. One Grafana dashboard: refused requests and refused sign-ins per hour, new sign-ins, and the requests and saves that came through the public address, by hour. Two alerts: a request passed on to the app with no user name, and a new sign-in. Refused requests are counted, not alerted: scanners knock all day.
   *Check:* a refused Google account, a new sign-in and a save from the phone each show on the dashboard, and the new sign-in alert arrives on the phone. The logs hold no cookie or key.
6. **Security updates.** The user turns on **Watch → Custom → Releases and Security alerts** on `traefik/traefik`, `oauth2-proxy/oauth2-proxy`, `tailscale/tailscale` and `grafana/grafana`. "Security alerts" alone may not report a project's own advisories to outsiders. Change `/infra/production` and `/infra/observability` in `.github/dependabot.yml` to daily, with the cooldown set to zero days: leaving it out may still wait 3 days.
   *Check:* the four projects show as watched, and Dependabot's next daily run has no error and proposes a version released that day or the day before.
7. **Installed app.** Move the design to `infra/production`, with its `README.md`, and limit port 8080. Ask the user before deploying.
   *Check:* the deploy, the Collector's health check, connecting the calendar from this computer (its return address is `localhost` or must be registered again), and a change saved from the phone.
8. **Documents.** An ADR for the public address; the "no sign-in" text in `README.md`, `docs/baseline/README.md`, `docs/baseline/06-api.md` and `docs/ci-affected-pipeline.md`; ADR-004 gets only a link to the new one.

**Done when:** with home Wi-Fi off, the phone opens the app, saves a change and opens Grafana; without the sign-in, every public address shows no data.

## If something goes wrong

| Problem | Do |
|---|---|
| Anything looks wrong, or a serious flaw in Traefik, oauth2-proxy or Tailscale | Stop the Tailscale container until it is fixed: public access ends, and the app keeps working on this computer |
| Phone lost | Away from home: remove the machine in Tailscale's admin console, from any browser. Public access ends at once. At this computer: change the cookie secret and restart oauth2-proxy, so every sign-in ends. Then remove the phone from the Google account. Changing the Google password does not end a sign-in |
## Still open

- **Google account:** turn on a passkey or two-step verification before step 4.
- **Backup warning email:** never seen for real. Make one backup fail on purpose before step 4.
- **The alert script's address and token inside Grafana:** today only this computer reaches Grafana; from step 2 a stolen sign-in also does. If the check of step 2 shows that the viewer account can read them, whoever steals that sign-in can stop the real alerts for a day, the new sign-in alert of step 5 included ([what a leak allows](../../infra/alert-email/README.md#if-the-address-or-the-token-leaks)). Then the user accepts that, or gives the phone no Grafana account.

To test, not assumed:

- Google accepts a `ts.net` return address (step 1).
- Funnel's bandwidth limit is enough (Funnel is still beta, and no figure is published).
- The Collector still reaches the health check once port 8080 is limited to this computer (step 1).
- How oauth2-proxy reaches Google without opening more sites to the app (step 1).
- oauth2-proxy works with `reverse-proxy` off and an explicit `redirect-url`.
- The address reaches Traefik without a tracked file: with `pass-host-header=false`, oauth2-proxy calls Traefik by its container name, and `routes.yml` needs only that name.
- Traefik can match the `Sec-Fetch-Site` header, and oauth2-proxy passes it on unchanged (step 1). If not, the same rule goes into the app.
- How to keep rule 12 (before step 1, because the first idea changes rule 2 and the table of rule 11). For `door-in`: oauth2-proxy sends `/grafana` straight to Grafana as a second upstream, so `door-in` and Grafana share no network; or `door-in` serves the no-sign-in route only to requests that came through the published port. For `host.docker.internal`: the Collector already shares the `telemetry` network with the app and could check it there; then find out whether Grafana still reaches the port that way, and if it does, the user accepts it or not.
- Browsers keep the cookie away from other people's `ts.net` sites.
- How the logs of oauth2-proxy and Traefik reach Loki on Docker for Windows, without giving a container control of Docker.
- oauth2-proxy's log shows the user of each request, so a passed request with no user can be found.

## Later: wake the computer from the phone

The user will investigate this. The idea is to send a wake-up signal (Wake-on-LAN) over the internet. To find out: whether the router or another always-on device at home can send it without opening a router port, and whether this computer wakes from it. It wakes a sleeping computer; after a restart, someone must still sign in to Windows before Docker starts.

## Later: roles

Google says who the user is; the app decides what they may do. A list of emails and roles (`admin`, `viewer`) in the app, checked by the API on every request. The app must accept the email only from oauth2-proxy, or do its own Google sign-in. Google Groups appear to need a paid Workspace account. This needs a PRD.
