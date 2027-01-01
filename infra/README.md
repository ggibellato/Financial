# Containers

Each folder is one group of containers, started and stopped by itself. The image of the app is built by the `Dockerfile` in the repo folder. Run every command from the repo folder.

| Folder | What it runs | Address |
|---|---|---|
| `production/` | The installed app, closed behind two proxies and the Google sign-in; see its [README](production/README.md). Started by `scripts/deploy.ps1` | `http://127.0.0.1:8480` |
| `test/` | The user's test container, to try a branch beside the installed app. It saves to the files in `data/` | `http://localhost:8081` |
| `test/docker-compose.langfuse.yml` | Adds Langfuse to the test container, for short tests | `http://localhost:3001` |
| `sign-in-test/` | The Google sign-in in front of the app, with test data; see its [README](sign-in-test/README.md) | `http://localhost:8482` |
| `observability/` | Traces, metrics, logs, dashboards and alerts; see its [README](observability/README.md) | `http://localhost:3000/grafana` |

`drive-backup/` is not a container: it is the script that copies the data files on Google Drive every night; see its [README](drive-backup/README.md). Neither is `alert-email/`: it is the script that emails the alerts of Grafana; see its [README](alert-email/README.md). Nor is `onedrive-backup/`: its scripts save an encrypted weekly copy of the data files outside Google; see its [README](onedrive-backup/README.md).

| Task | Command |
|---|---|
| Start the test container with the current code | `docker compose -f infra/test/docker-compose.yml up --build` |
| Start the observability containers | `./scripts/deploy-observability.ps1` |
| Stop the test container | `docker compose -f infra/test/docker-compose.yml down` |
| Stop the observability containers | `docker compose -p observability stop` |
