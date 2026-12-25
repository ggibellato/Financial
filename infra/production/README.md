# Installed app

The app runs closed: it sees four parts of `E:\apps\financial`, cannot change its own files, and has no network connection of its own. Two proxies are its only doors.

```mermaid
flowchart TB
    browser["Browser or phone<br/>http://localhost:8080"]
    sites["Sites in allowed-sites.txt<br/>Google Drive, Calendar, prices, rates"]
    others["Any other site,<br/>the home network"]

    subgraph docker["Docker"]
        subgraph outside["Network: outside"]
            doorin["door-in<br/>Traefik, port 8080"]
            doorout["door-out<br/>Squid, port 3128"]
        end
        subgraph inside["Network: inside (no way out)"]
            app["app<br/>port 8080, not published"]
        end
    end

    browser -- "1. port 8080" --> doorin
    doorin -- "2. routes.yml: every address goes to http://app:8080" --> app
    app -- "3. HTTPS_PROXY: http://door-out:3128" --> doorout
    doorout -- "4. HTTPS" --> sites
    doorout -. "refused and logged" .-x others
```

1. Docker publishes one port, 8080, and gives its requests to `door-in`.
2. `door-in` passes them to the app. The answer goes back the same way.
3. When the app needs a site, it asks `door-out`, because `HTTPS_PROXY` tells it to.
4. `door-out` connects only to the sites on the list.

Both doors are on the two networks, so they can reach the app. The app is only on `inside`, so it cannot go around them. Its telemetry uses a separate closed network; see the [observability README](../observability/README.md).

| Container | Program | Does |
|---|---|---|
| `door-in` | Traefik, `routes.yml` | Passes the requests of port 8080 to the app |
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

**To allow a new site,** for example for a new price source: add its exact address to `allowed-sites.txt`, then restart `door-out`.

The app's settings are in `E:\apps\financial\config\appsettings.Production.json`. The log level applies without a restart, and so do the [switches for traces, metrics and logs](../../README.md#observability).
