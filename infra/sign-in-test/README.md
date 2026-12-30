# Sign-in test

The Google sign-in in front of the app, on this computer only and with test data. It is steps 2 and 3 of the [remote access plan](../../docs/pending/remote-access-plan.md), whose rules it follows. Later it is the place to try a new version of oauth2-proxy or Traefik before the installed app gets it.

```mermaid
flowchart LR
    browser["Your browser"] -- "localhost:8482" --> signin["sign-in-local (oauth2-proxy)<br/>Google sign-in, allowed emails only"]
    signin -- "signed in" --> doorin["door-in (Traefik)<br/>adds the secret and the address"]
    doorin --> app["app<br/>looks up the role"]
    signin -- "/grafana" --> grafana["grafana<br/>its own login too"]
    grafana --> monitoring["The real monitoring<br/>infra/observability"]
    health["Health check"] -- "localhost:8483" --> doorin
```

| Container | Reaches | Gets |
|---|---|---|
| `sign-in-local` | Google, `door-in` and `grafana` | The Google client, the cookie secret and the allowed emails |
| `door-in` | `app` | The secret it adds to each request |
| `app` | Nothing | The access file and copies of the test data |
| `grafana` | The real metrics, logs and traces, to read. Never `door-in` or the app | The dashboards of `infra/observability`, not its alerts: two Grafanas would send each alert twice |

**Its general log stays off** (`standard_logging`): it writes the Google access token of each sign-in. The log of requests and the log of sign-ins stay on, without the address Google returns to, which holds a one-time code.

**Grafana** opens at `http://localhost:8482/grafana`, and without the Google sign-in at `http://localhost:8484/grafana`. It needs `infra/observability` running. The user `admin` has the password of `private/grafana/admin-password`. For the phone, create a user with the role Viewer in **Administration → Users**. `GF_USERS_VIEWERS_CAN_EDIT` lets it follow a log line to its trace; it still changes nothing. Grafana marks this setting as outdated: without it the buttons "Open in Tempo" disappear.

## Run it

1. Write the private files. The script asks for two of your emails and the Google client; the secret is not shown. With `-MadeUp` it asks nothing, which is enough for every check without a sign-in.

   ```powershell
   ./infra/sign-in-test/new-private-files.ps1
   ```

2. Start it, then open `http://localhost:8482`:

   ```powershell
   docker compose -f infra/sign-in-test/docker-compose.yml up --build -d
   ```

3. After a change to the list of allowed emails, restart the sign-in: on Docker for Windows it doesn't notice the change by itself. A person taken off the list is then refused at their next request.

   ```powershell
   docker compose -f infra/sign-in-test/docker-compose.yml restart sign-in-local
   ```

4. Stop it with the same command and `down`. Delete the folder `private` when the test is over: it holds the secrets.
