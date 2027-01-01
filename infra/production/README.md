# Installed app

The app runs closed: it sees only [its own folders](../../docs/baseline/12-deployment.md#install-folder) of `E:\apps\financial`, cannot change its own files, and has no network connection of its own. Two proxies are its only doors, and a Google sign-in stands in front of the way in. **When something goes wrong: [emergency.md](../../docs/emergency.md).** Why it is closed: [ADR-004](../../docs/technical/adr/ADR-004-closed-container.md). Why it has a public address: [ADR-006](../../docs/technical/adr/ADR-006-public-address-with-google-sign-in.md). The rules of the sign-in: [sign-in-rules.md](sign-in-rules.md).

```mermaid
flowchart LR
    browser["Browser on this computer"] -- "127.0.0.1:8480" --> local["sign-in-local (oauth2-proxy)<br/>Google sign-in, allowed emails only"]
    phone["Phone browser"] -- "https, port 443" --> tailscale["tailscale<br/>Funnel, closed until you open it"]
    tailscale --> public["sign-in-public (oauth2-proxy)<br/>the same sign-in"]
    local -- "signed in" --> doorin["door-in (Traefik)<br/>adds the secret and the address"]
    public -- "signed in" --> doorin
    local -- "/grafana" --> grafana["Grafana<br/>infra/observability"]
    public -- "/grafana" --> grafana
    health["Health check"] -- "localhost:8481" --> doorin
    doorin --> app["app<br/>checks Google's proof,<br/>looks up the role"]
    app --> doorout["door-out (Squid)<br/>checks allowed-sites.txt"]
    doorout -- HTTPS --> sites["Google Drive, Calendar and public keys,<br/>prices, exchange rates"]
```

| Container | Program and settings | Does |
|---|---|---|
| `sign-in-local`, `sign-in-public` | oauth2-proxy, `oauth2-proxy.cfg` and `oauth2-proxy.yml` | Ask for the Google sign-in, one for each address. Pass on the proof Google signed and renew it every 50 minutes |
| `tailscale` | Tailscale Funnel, `funnel/funnel.json` | Gives the public address, only while it runs |
| `door-in` | Traefik, `door-in.yml` | Passes signed-in requests to the app, and says which address they came from. Port 8481 answers only the health check |
| `app` | The app's image | Reaches only the two doors and the Collector. Checks Google's proof itself and refuses who is not in the access file |
| `door-out` | Squid, `squid.conf` | Allows HTTPS to the listed sites, refuses and logs everything else |

Both ports open to this computer only. **Open the app at `127.0.0.1`, never at `localhost`:** browsers share the cookies of `localhost` between all its ports, so the sign-in cookie would also reach Grafana on port 3000 and the development servers. At `localhost:8480` the sign-in fails.

The settings that the [sign-in test](../sign-in-test/README.md) also uses are in `docker-compose.shared.yml`, `door-in.yml` and the oauth2-proxy files, so a new version is tried with the settings of the installed app.

**How long a sign-in lasts:** 7 days after its last use, because each renewal starts them again. If Google can't be reached when a renewal is due, the person is signed out.

**Each network carries one hop.** `sign-in-public` can't reach the way in of this computer, and Grafana can't reach `door-in` or the app. The app's telemetry uses a separate closed network, `telemetry`, and the sign-ins reach Grafana through `grafana-sign-in`; see the [observability README](../observability/README.md).

## Commands

`scripts/deploy.ps1` builds and starts it; see [Local deploy](../../docs/baseline/12-deployment.md#local-deploy). These commands work from any folder without a compose file of its own, such as the repo folder.

**The running containers read their settings from `E:\apps\financial\infra`,** the copy of this folder that each deploy makes. A change here counts from the next deploy, so switching branches never changes the installed app. Don't edit the copy: a deploy overwrites it.

| Task | Command |
|---|---|
| Status | `docker compose -p financial-production ps` |
| Restart the app | `docker compose -p financial-production restart app` |
| Stop, start | `docker compose -p financial-production stop`, then `start`. `start` opens the public address too if its container still exists |
| Messages of the app at start | `docker compose -p financial-production logs app` |
| Traffic of the door out | `docker compose -p financial-production logs door-out`; refused sites say `TCP_DENIED` |
| Sign-ins and refused visits | The dashboard "Sign-ins" in Grafana, environment `production` |
| **Close the public address** | `docker compose -p financial-production stop tailscale` |
| Open the public address | `docker compose -f E:/apps/financial/infra/docker-compose.yml up -d --no-deps --scale tailscale=1 tailscale` |

A deploy or a restart of the computer leaves the public address open or closed, as it was. To close it from another place, see [emergency.md](../../docs/emergency.md#close-the-public-address).

**Close the public address before you put a copy of the real data in `data/`,** and open it again when the copy is gone. The test container (8081) and the development servers have no sign-in, and a container with internet access can reach them.

**To allow a new site,** for example for a new price source: add its exact address to `allowed-sites.txt`, then deploy.

The app's settings are in `E:\apps\financial\config\appsettings.Production.json`. The log level applies without a restart, and so do the [switches for traces, metrics and logs](../../README.md#observability).

## Set up the sign-in

1. In the Google client of the sign-in, add the return address `http://127.0.0.1:8480/oauth2/callback`. In the Google client of the calendar, add `http://127.0.0.1:8480/api/v1/financial/integrations/calendar/callback` and write the same address in `scripts/deploy.local.json`: with `localhost` there, connecting the calendar would come back without the sign-in.
2. Write the private files. The script asks for your email and the Google client. It changes nothing if one of its folders exists:

   ```powershell
   ./infra/production/new-sign-in-files.ps1
   ```

3. Run `./scripts/deploy.ps1`, then restart the monitoring, which now shares a network with the sign-in:

   ```powershell
   docker compose -f infra/observability/docker-compose.yml up -d
   docker compose -f infra/observability/docker-compose.yml restart otel-collector
   ```

4. Give Grafana its viewer: open `http://localhost:3000/grafana` as `admin` and create a user in **Administration → Users** with your Google email and the role Viewer.

## Set up the public address

Follow "[The public address](../sign-in-test/README.md#the-public-address)" of the test, with the files of `E:\apps\financial\secrets` and the commands above. To take over the machine of the test instead, so the address stays the same: stop the test, copy its `private/tailscale` over `secrets\tailscale` and its `private/oauth2-public/address-and-client.env` over the one in `secrets\oauth2-public`, then open the address. **Never run both with the same machine.**

## People

| To | Do |
|---|---|
| Add a person who can only read | Add `{ "email": "…", "role": "viewer" }` to `people` in `secrets\access\access.json` and check that the app still opens. Only then add the email to `secrets\oauth2-local\secrets\allowed-emails` and `secrets\oauth2-public\secrets\allowed-emails`, and restart both sign-ins |
| Take the access away | Remove the email from `access.json`: the next request is refused. Then remove it from both `allowed-emails` files and restart both sign-ins |
| Make the public address read-only for everyone | Set `publicAddressReadOnly` to `true` in `access.json`. It counts from the next request |

```powershell
docker compose -p financial-production restart sign-in-local sign-in-public
```

**Before you go back to a version older than the sign-in, take away everyone who can only read.** Those versions don't know roles, so any signed-in person could save.
