# Remote access: plan

Written 2026-12-26, changed on 2026-12-27 after two independent security reviews and on 2026-12-28 after a third. Reordered on 2026-12-29: the read-only role comes first. **Finished on 2026-12-31: live for both people.** This is the record of what was decided, tried and found. The rules that still hold are in [sign-in-rules.md](../../infra/production/sign-in-rules.md). How it works today: [infra/production](../../infra/production/README.md). The decision in short: [ADR-006](../technical/adr/ADR-006-public-address-with-google-sign-in.md). When something goes wrong: [emergency.md](../emergency.md).

**Goal:** use the app and Grafana from the phone, away from home, with nothing to install on the phone or on Windows and nothing to pay.

## Decided by the user on 2026-12-26 and 2026-12-27

| Decision | Consequence |
|---|---|
| Nothing installed on the phone or on Windows, and no paid domain | No private network. The address is public, and the sign-in is the main protection |
| Tailscale Funnel, in a Docker container | Free HTTPS address, no router port, home IP hidden. **This ends the rule "never `tailscale funnel`".** Opening a router port stays forbidden |
| Google sign-in in front of the app | Replaces the decision of 2026-12-25 for a login inside the app |
| Only the user's own Google account, and later a second one that can only read (2026-12-27) | One allowed email until her access is live (step 8), then two. The addresses are private: never write them in a tracked file |
| Nobody on the home network opens the app without the sign-in (2026-12-27) | Guests use the same Wi-Fi. A phone at home uses the public address (rule 7). Google gives no sign-in to a home network address such as `192.168.1.x` |
| The second user opens the app through the public address, at home too, from her laptop and phone (2026-12-29) | A name that points to this computer's home address was considered: it keeps the app off the internet, but the router removes such answers (tested), so each device would need a DNS change. Rejected |
| The read-only role comes first, and both people get access on the same day (2026-12-29) | Until step 8, any device on the home Wi-Fi still opens the installed app without a sign-in |
| A switch makes the public address read-only for everyone, off by default (2026-12-29) | A quick brake that keeps the data readable. Part of P79 |
| The app refuses requests that don't carry the secret of `door-in` (2026-12-29) | Another container that is hacked can't act as the admin by calling the app directly (rule 15) |
| The computer keeps sleeping when unused, for now | Remote access fails while it sleeps, or before someone signs in to Windows. Accepted |
| A sign-in lasts 7 days | The browser asks again after that |
| Security updates: GitHub emails and a faster Dependabot | GitHub emails the user about releases and security reports of the public-facing programs, and Dependabot checks daily with no wait (step 7). How it runs today: `docs/ci-affected-pipeline.md` §Security scanning. The user still merges and deploys |
| The phone can save, not only read | A flaw in the sign-in would let a stranger change data, not only see it. Accepted, because the nightly backup brings changed data back (first nightly run confirmed on 2026-12-27). Copies are kept 30 days, plus 30 in the trash ([infra/drive-backup](../../infra/drive-backup/README.md)): a small wrong change noticed later is lost |
| The sign-in on this computer too (2026-12-27) | No path to the app's data skips it. A new sign-in needs the internet; one already made keeps working until it expires |
| The Grafana viewer can read the alert script's address and token (2026-12-27, tested) | Whoever gets into Grafana can stop the alert emails for a day ([what a leak allows](../../infra/alert-email/README.md#if-the-address-or-the-token-leaks)). Accepted: that person has passed the Google sign-in, or on this computer Grafana's own login |
| Grafana (3000), Prometheus (9090) and Jaeger (16686) stay published to this computer (2026-12-27) | The user keeps their pages. A wrong Tailscale setting could publish one. Grafana would still ask for its login. Prometheus and Jaeger would show metrics and request traces with no login. None shows the data files. Accepted |
| Grafana recognises the signed-in email, with no login of its own behind the sign-in (2026-12-30) | One password fewer. Its login is no longer a second lock on the public address. Accepted: that email can only view. The `admin` user works only on this computer, on port 3000 |
| The public address closes while `data/` holds a copy of the real data (2026-12-31) | The test container (8081) and the development servers have no sign-in, and a container with internet access can reach them. The user closes it by hand ([commands](../../infra/production/README.md#commands)) |
| On this computer the app opens at `127.0.0.1`, not `localhost` (2026-12-31) | Browsers send a cookie of `localhost` to all its ports, so the sign-in cookie would reach Grafana on port 3000 and the development servers, against rule 17. The calendar comes back to `127.0.0.1` too |
| The installed app leaves port 8080 (2026-12-27) | Other web tools ask for 8080 first, so another service on this computer would collide with it. This is convenience, not protection. Below, "the app's port" is the one this computer publishes. The user chose 8480 on 2026-12-29, with 8481 for the health port, and moves the app to 8480 before step 1, in a change of its own. Inside the container the app stays on 8080 |

**The accepted risk:** oauth2-proxy is the only lock on the public address (until 2027-01-01: the app now checks Google's proof too, rule 18). The [rules](../../infra/production/sign-in-rules.md) make a mistake in it less likely. The backup limits the damage of a change, not of reading: nothing undoes a stranger having seen the finances.

## Design

```mermaid
flowchart LR
    phone["Phone browser<br/>away, or on the home Wi-Fi"] -- HTTPS --> funnel["Tailscale container<br/>Funnel, port 443"]
    funnel --> signin["oauth2-proxy<br/>Google sign-in, allowed emails only"]
    pc["This computer"] -- "localhost, the app's port" --> local["oauth2-proxy<br/>the same sign-in"]
    signin -- signed in --> doorin["door-in (Traefik)"]
    local -- signed in --> doorin
    doorin --> app["app"]
    signin -- "/grafana" --> grafana["Grafana<br/>view only"]
    local -- "/grafana" --> grafana
```

**The sign-in stands in the path, not beside it.** Traefik could instead ask oauth2-proxy about each request (`ForwardAuth`), but that relies on forwarded headers, the subject of several past reports in both programs. In the path, a request has no way around it.

**Two sign-in containers, one for each address.** Each address needs its own return address, and oauth2-proxy takes one. They differ only in that address, their cookie secret and their way into `door-in` (rule 14). `door-in` no longer publishes the app's port, which belongs to the local sign-in. It publishes only the health port (rule 1).

**Grafana under `/grafana`** asks for no login of its own: it recognises the signed-in email (rule 17). On this computer, port 3000 still opens it too, with its own login. Each sign-in container sends `/grafana` straight to Grafana (rule 11).

## Rules

Moved to [sign-in-rules.md](../../infra/production/sign-in-rules.md), with the same numbers.

## Steps

**For step 6:** alerts already reach the user by email, through the script in [infra/alert-email](../../infra/alert-email/README.md). Its limit of 20 emails a day is shared by every alert.

Each step ends with something checked. Steps 2 to 6 use test data and their own containers, never the installed app or its port, nor 8081.

1. **Roles in the app. Done.** Build [P79 Read-only access](../technical/prd/P79-prd-read-only-access/prd-read-only-access.md): who may open the app, what a viewer can't do, and a switch that makes the public address read-only for everyone. The app's check stays off until step 8, so the installed app works as today.
   *Check:* the acceptance criteria of P79. The main one: every address of the API called directly as a viewer, without the web app, saves nothing.
2. **Sign-in, local only. Done, in [infra/sign-in-test](../../infra/sign-in-test/README.md).** Create the Google client and run the local oauth2-proxy, Traefik and the app with test data on `localhost`, its port open to this computer only. Register in the Google client the future `ts.net` return address and the local one with the app's new port: if Google refuses it, the design changes before anything else is built.
   *Check:* no sign-in, no data, on the page, API and Swagger addresses. From a container with internet access, each port of this test reached through `host.docker.internal` gives the sign-in page or the health answer, nothing else. Another Google account is refused. A save sent from another website fails, and so does a link from another website to any address under `/api`, except the calendar's return address; the app's own pages still load and save. The settings file, the environment and the command of oauth2-proxy set nothing outside the list of rule 2. The app cannot read oauth2-proxy's secrets folder, and oauth2-proxy is not on `inside`. The browser keeps the `Secure` cookie on `http://localhost`. The app receives the signed-in email, and an email header sent by the browser is replaced, not passed on. A request sent straight to `door-in` with no email header, from a container on its network, does not reach the app (rule 13). With two test accounts, `admin` can save and `viewer` can't, not even with a save sent by hand. The address header sent by a browser is replaced (rule 14). A request from the Collector's and from `door-out`'s network straight to the app, with the admin's email and no secret, is refused (rule 15).
   *Result:* the checks passed, with two real Google accounts. Not tried: a third account that was never on a list; the second one was refused when taken off either list. What it showed:
   - Google accepts a `ts.net` return address.
   - A save started by another website arrives with no sign-in and is refused. A link from another website to the data gets a 404, also when the address is written in another way. A normal link to the app opens it.
   - Taken off the access file, an open window is refused at its next request. Taken off the allowed-emails file, only after a restart of oauth2-proxy.
   - Signing out of the app doesn't sign out of Google: the next sign-in may ask no password.
   - The Google client has a project of its own, type External. "Personal" would allow only its owner.
3. **Grafana. Done, in [infra/sign-in-test](../../infra/sign-in-test/README.md).** Serve it under `/grafana` behind the same sign-in. Create a viewer for the user's email.
   *Check:* the dashboards open for that email with no second login, and the links between dashboards and "Related logs" still work, under `/grafana` and on port 3000. The admin password is not `admin`. From Grafana's container, `door-in` and the app do not answer. A cookie or an `Authorization` header sent through the sign-in does not reach Grafana, and Grafana refuses an email sent from any other address.
   *Result:* the checks passed, with a second Grafana that reads the real monitoring and has no alerts. Step 8 lists what the installed one needs.
4. **Expired sign-in. Done.** Let it expire while a form is open.
   *Check:* the web app says so and nothing is saved by half.
   *Result:* the sign-in refuses the save before it reaches the app. The web app now shows a bar that opens the sign-in in a new tab, and keeps the form ([06-api.md](../baseline/06-api.md#authentication)).
5. **Public, with test data. Built and tried from the phone, in [infra/sign-in-test](../../infra/sign-in-test/README.md#the-public-address).** Do these first:

   - **Google account:** turn on a passkey or two-step verification.
   - **Getting in without the phone:** if the passkey or second step is only on the phone, losing it also locks the user out of the Google account and perhaps Tailscale's admin console. Keep Google backup codes or a second security key away from the phone. *Check:* with the phone switched off, sign in to both from another browser.
   - **The phone itself:** a short automatic screen lock, and "find my phone" turned on and tried once. A shorter sign-in would not replace this, because the phone is probably still signed in to Google.
   - **Backup warning email:** never seen for real. Make one backup fail on purpose.

   Then add the public oauth2-proxy and the Tailscale container, and turn on Funnel. In `door-in`, keep the rule about the email and other websites in one router for both ways in, and add only the address header per way in, so a later correction can't miss one of them. Turn off the machine's key expiry: otherwise access stops after 180 days. Do not tag the machine instead: Funnel's default permission covers users, and a tagged machine belongs to none, so it would probably need a permission of its own (from Tailscale's documents, not tested). The join key is needed once: remove it afterwards. Until step 8 the installed app still answers on its port with no sign-in, and the Tailscale container can reach it: stop that container as soon as the checks are done.
   *Check:* from the phone on mobile data, repeat the sign-in, other-website and Grafana checks. With the switch of P79 on, a save from the phone is refused and one from this computer works; from the public oauth2-proxy's container, the local way into `door-in` does not answer (rule 14). The two oauth2-proxies differ only in address, cookie secret and networks. Tailscale's settings name the public oauth2-proxy and nothing else. From inside its container, no oauth2-proxy secrets folder exists and only the public oauth2-proxy answers on its network. Test both ways to turn off public access: the command on this computer, and Tailscale's admin console from another browser. Opening the heaviest page from the phone never gets a 429. Only then flood the public address, first with no cookie and then signed in, on both the app and `/grafana`: no container passes its limits, the app answers on this computer at its usual speed, and `door-in` answers 429 to signed-in requests to the app above its limit (rule 16).
   *Result (2026-12-30):* from a phone on mobile data, the sign-in, a save and Grafana work, and without a sign-in every address is refused. With the switch on, the phone shows no save controls and this computer still saves. What it showed:
   - Funnel passes requests to another container by its name, although Tailscale's documents mention only `127.0.0.1`.
   - Scanners came within a minute.
   - The container needs no special rights and no writable files besides its state. It sends its own logs to Tailscale unless `--no-logs-no-support` is set.
   - The busiest second of the phone had 75 requests. The limit is 50 a second with bursts of 200.
   - 20,000 requests each to the sign-in and to Grafana, sent inside this computer to spare Tailscale's servers: both stayed within their limits, and this computer answered as fast as before.
   - **Removing the machine in Tailscale's admin console doesn't close the address,** which still answered more than 3 minutes later. Taking away its Funnel permission does, within half a minute ([steps](../emergency.md#close-the-public-address)).

   *Not tried, by the user's choice:* signing in to Google with the phone off, and "find my phone".
6. **Watching for attacks. Done, for the test setup.** Send the logs of oauth2-proxy and Traefik to Loki; today only the app's logs are there. One Grafana dashboard: refused requests and refused sign-ins per hour, new sign-ins, and the requests and saves that came through the public address, by hour. Two alerts: a request that oauth2-proxy passed on with no user name, even when `door-in` then refused it (rule 13), and a new sign-in, with the email that signed in. Refused requests are counted, not alerted: scanners knock all day.
   *Check:* a refused Google account, a new sign-in and a save from the phone each show on the dashboard, and the new sign-in alert arrives on the phone. The logs hold no cookie or key.
   *Result (2026-12-30):* a refused account, a sign-in and a save show on the dashboard, both alerts fire, and the logs hold no cookie, key or one-time code. From the phone, on mobile data, the sign-in and the save were recorded, and the email that names the person arrived. The second alert was tried only with a made-up line. What was decided or learned:
   - Docker sends the log lines to the Collector (its `fluentd` log driver), decided by the user on 2026-12-30: no new program, and no container gets control of Docker.
   - The email about a new sign-in names the person without a change to the Google script.
   - Traefik logs only what it refuses: the rest would repeat the lines of oauth2-proxy.
   - The logs don't show where a refused visit came from: oauth2-proxy doesn't trust the address that Tailscale passes on (rule 3).
7. **Security updates.** The user turns on **Watch → Custom → Releases and Security alerts** on `traefik/traefik`, `oauth2-proxy/oauth2-proxy`, `tailscale/tailscale` and `grafana/grafana`. "Security alerts" alone may not report a project's own advisories to outsiders. Dependabot checks the images in `infra/` daily, with no wait ([how, and what it does not cover](../ci-affected-pipeline.md#security-scanning)). Daily means Monday to Friday; the GitHub emails cover the weekend, and the Grafana security fixes that Dependabot can't see.
   *Check:* the four projects show as watched, and Dependabot's next daily run has no error and proposes a version released that day or the day before.
   *Result (2026-12-30):* the first run had no error and proposed the updates of Tailscale and Jaeger. Not seen yet: a version proposed within a day of its release, because no program had one.
8. **Installed app. Done.** Move the design to `infra/production`, with its `README.md`. `infra/sign-in-test` then uses production's `door-in.yml`, `oauth2-proxy.cfg` and `oauth2-proxy.yml`, so a new version is tried with the settings of the installed app. Ask the user before deploying.
   - **It goes live in three stages (decided on 2026-12-31),** each checked before the next: the sign-in on this computer with only the user's email; then the public address; then the second user. She is last because a failed deploy puts the previous image back, and the image from before P79 knows no roles.
   - Deploy soon after the merge, in the order of [infra/production](../../infra/production/README.md#set-up-the-sign-in): the running containers read their settings from the repo folder. `routes.yml` stays until that deploy, because the running `door-in` reads it (deleted in step 9). If the Collector restarts between the merge and the deploy, "App is down" fires with the app running.
   - The production compose file also needs `funnel.json`, and in `door-in`'s command the middlewares of each way in (`address-local`, `address-public`, `limit-public`). Without them the read-only switch and the request limit don't work, with no error.
   - The local sign-in takes the app's port, 8480, from `door-in`. The health port is 8481, and the Collector and `deploy.ps1` change to it.
   - The `logging` settings and `door-in`'s access log options move to a file that both setups read, so the two can't drift apart. Only the tag differs: `production`.
   - Grafana stays in `infra/observability` and gets the settings tried in step 3. Its common ones go in one tracked file that the test Grafana reads too, so the two can't drift apart. Besides those:
     - The browser's host name is passed on (`passHostHeader`, on by default). With it off, Grafana refuses its own charts ("origin not allowed").
     - `root_url` keeps `http://localhost:3000/grafana/`: Grafana sends whoever opens port 3000 without `/grafana` to the address written there.
     - `viewers_can_edit` on, decided by the user on 2026-12-30: without it the viewer has no buttons from a log line to its trace. It can't save or silence anything. The setting is deprecated.
     - `csrf_always_check` on: without a Grafana cookie, Grafana skips its check that a request comes from its own pages.
     - A limit of 1000 processes. With 200, its data helpers crash when a dashboard loads, and the charts show "no data".
     - A network shared with the two oauth2-proxies, with a range other than the test's: Docker refuses two networks with the same one. Each oauth2-proxy has a fixed address there, and Grafana accepts the email from both.
     - The viewer again: the test Grafana has its own users.
   - Inside the container the app stays on 8080: the `Dockerfile`, `door-in.yml`, the test container and CI rely on it.
   - Create the access file of P79 with the two emails and the secret of `door-in` (rule 15), in its folder of rule 5, and turn on the app's check. Its switch `publicAddressReadOnly` stays off, and works as meant only once `door-in` sets the address header (rule 14).
   - The second user: her Google account needs a passkey or two-step verification. Her email joins the allowed-emails file only when the app's check works. She gets no Grafana user: `/grafana` shows her the login page and nothing more.
   - Taking her access away: remove her from the access file, and her open sign-in stops working at once. Then remove her from the allowed-emails file and restart both oauth2-proxies.
   *Check:* from a container with internet access, no port of the installed app gives data without the sign-in (rule 12). From another device on the home Wi-Fi, neither the app's port nor the health port answers on this computer's home address (rule 7). The deploy, the Collector's health check, the sign-in on this computer, connecting the calendar from it, and a change saved from the phone. Signed in as the second user, every page of her menu opens and no save works, not even one sent by hand. A third Google account is refused. After her email is removed, her open sign-in stops working. The new sign-in alert names who signed in.
   *Result (2026-12-31):* all three stages went live that day, and the deploy cost 11 seconds without the app. Passed: the deploy and the Collector's health check; the sign-in on this computer and connecting the calendar from it; no answer from another device on the home Wi-Fi; from another container, 403 on the app's port, and on the health port only health; from the phone on mobile data, the sign-in and two saves; the "New sign-in" email. The second user signed in on her phone and saw no buttons that save. What it showed:
   - The sign-in fails when it starts at `localhost:8480`: its cookie belongs to one of the two names. Each try counts twice as a failed sign-in on the dashboard.
   - The home router remembered for a few minutes that the public address didn't exist.
   - Not tried again on the installed app, because they passed in the test: a save sent by hand as the second user, a third Google account, her email removed, and the flood of rule 16. The user chose not to check the second step of her Google account.
9. **Documents. Done.** An ADR for the public address, the two roles, the secret of `door-in` and what changed since ADR-004 (port 8480, one folder per secret); the "no sign-in" text in `README.md`, `docs/baseline/README.md`, `docs/baseline/06-api.md` and `docs/ci-affected-pipeline.md`; ADR-004 gets only a link to the new one. The texts that say "single user" change to one admin and one viewer.

**Done when:** with home Wi-Fi off, the phone opens the app, saves a change and opens Grafana; without the sign-in, no address of the app shows data, public or on this computer. The second user opens every page from her laptop and phone, and no save of hers works.

## If something goes wrong

Moved to [emergency.md](../emergency.md), with a security check for every 3 months.

## Not answered

- The numbers of rule 16 with the real data. The result goes in [rule 16](../../infra/production/sign-in-rules.md); until then it is open in [pending-work.md](../pending/pending-work.md) (W17).
- Whether the oauth2-proxies could reach Google through `door-out` and its list of sites. Today each has a network of its own with a way out.
- Whether browsers keep the cookie away from other people's `ts.net` sites.

## Later: more roles

P79 adds two roles from a file. Anything more (more people, rights per page, Google Groups, which appear to need a paid Workspace account) is a new decision.
