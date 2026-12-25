# Installed app

The app runs closed: it sees four parts of `E:\apps\financial`, cannot change its own files, and has no network connection of its own. Two proxies are its only doors.

```
browser ──8080──▶ door-in ──▶ app ──▶ door-out ──▶ the sites in allowed-sites.txt
                               │
                               └──▶ OpenTelemetry Collector
```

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

The app's settings are in `E:\apps\financial\config\appsettings.Production.json`. The log level and the switches for traces, metrics and logs apply without a restart; the next deploy replaces the file.
