# Installed app

The app runs closed: it sees only [its own folders](../../docs/baseline/12-deployment.md#install-folder) of `E:\apps\financial`, cannot change its own files, and has no network connection of its own. Two proxies are its only doors. Why it is built this way: [ADR-004](../../docs/technical/adr/ADR-004-closed-container.md).

```mermaid
flowchart TB
    browser["Your browser or phone"]

    subgraph docker["Docker"]
        subgraph entry["On both networks: outside and inside"]
            doorin["door-in (Traefik)<br/>follows routes.yml"]
        end
        subgraph closed["Only on the inside network: no way out"]
            app["app<br/>no published port"]
        end
        subgraph exit["On both networks: inside and outside"]
            doorout["door-out (Squid)<br/>checks allowed-sites.txt"]
        end
    end

    sites["Google Drive and Calendar,<br/>prices, exchange rates"]
    others["Any other site,<br/>the home network"]

    browser -- "1. localhost:8480" --> doorin
    doorin -- "2. app:8080" --> app
    app -- "3. door-out:3128" --> doorout
    doorout -- "4. HTTPS" --> sites
    doorout -. "refused" .-x others
```

1. Docker publishes one port, 8480, and gives its requests to `door-in`, which listens on 8080 inside Docker.
2. `door-in` passes them to the app. The answer goes back the same way.
3. When the app needs a site, it asks `door-out`, because `HTTPS_PROXY` tells it to.
4. `door-out` connects only to the sites on the list.

Both doors are on the two networks, for different reasons. `door-out` needs `outside` to reach the sites. `door-in` needs it only because Docker cannot publish a port from a closed network: it passes requests to the app and nowhere else, so the app cannot use it to get out. The app itself is only on `inside`. Its telemetry uses a separate closed network; see the [observability README](../observability/README.md).

| Container | Program | Does |
|---|---|---|
| `door-in` | Traefik, `routes.yml` | Passes the requests of port 8480 to the app |
| `app` | The app's image | Reaches only the two doors and the Collector |
| `door-out` | Squid, `squid.conf` | Allows HTTPS to the listed sites, refuses and logs everything else |

`scripts/deploy.ps1` builds and starts it; see [Local deploy](../../docs/baseline/12-deployment.md#local-deploy). Run these from the repo folder:

| Task | Command |
|---|---|
| Status | `docker compose -f infra/production/docker-compose.yml ps` |
| Restart the app | `docker compose -f infra/production/docker-compose.yml restart app` |
| Stop, start | `docker compose -f infra/production/docker-compose.yml stop`, then `start` |
| Messages of the app at start | `docker compose -f infra/production/docker-compose.yml logs app` |
| Traffic of the door out | `docker compose -f infra/production/docker-compose.yml logs door-out`; refused sites say `TCP_DENIED` |

**The addresses that open the app** are listed in `routes.yml`: this computer, the home network (`192.168.1.*`) and the Collector's health check. Any other name gets a 404, so a malicious website cannot reach the app through the browser under its own name. After a change of the home network's range, edit the rule and restart `door-in`.

**To allow a new site,** for example for a new price source: add its exact address to `allowed-sites.txt`, then restart `door-out`.

The app's settings are in `E:\apps\financial\config\appsettings.Production.json`. The log level applies without a restart, and so do the [switches for traces, metrics and logs](../../README.md#observability).
