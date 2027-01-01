# Sign-in test

The Google sign-in in front of the app, with test data in the app. It opens on this computer and, only while you start its Tailscale container, on a public address. It is the place to try a new version of oauth2-proxy, Traefik or Tailscale before the [installed app](../production/README.md) gets it: both read the same settings, `docker-compose.shared.yml`, `door-in.yml`, `funnel/`, the files of `door-out` and the oauth2-proxy files of `infra/production`. The rules are in [sign-in-rules.md](../production/sign-in-rules.md).

```mermaid
flowchart LR
    browser["Your browser"] -- "localhost:8482" --> signin["sign-in-local (oauth2-proxy)<br/>Google sign-in, allowed emails only"]
    phone["Phone browser"] -- "https, port 443" --> tailscale["tailscale<br/>Funnel"]
    tailscale --> public["sign-in-public (oauth2-proxy)<br/>the same sign-in"]
    signin -- "signed in" --> doorin["door-in (Traefik)<br/>adds the secret and the address"]
    public -- "signed in" --> doorin
    public -- "/grafana" --> grafana
    doorin --> app["app<br/>checks Google's proof,<br/>looks up the role"]
    app --> doorout["door-out (Squid)<br/>as in the installed app"]
    doorout --> keys["Google's public keys"]
    signin -- "/grafana" --> grafana["grafana<br/>view only, by email"]
    grafana --> monitoring["The real monitoring<br/>infra/observability"]
    health["Health check"] -- "localhost:8483" --> doorin
```

| Container | Reaches | Gets |
|---|---|---|
| `sign-in-local`, `sign-in-public` | Google, `door-in` by its own way in, and `grafana` | The Google client, a cookie secret of its own and the allowed emails |
| `tailscale` | The internet and `sign-in-public`. Like any container with internet access, also the ports this computer publishes | The machine's key and the join key. No secret of the sign-in |
| `door-in` | `app` | The secret it adds to each request |
| `app` | `door-out`, to read Google's public keys | The access file, the id of the Google client and copies of the test data |
| `door-out` | The sites of `allowed-sites.txt` | Nothing |
| `grafana` | The real metrics, logs and traces, to read. Never `door-in` or the app | The dashboards of `infra/observability`, not its alerts: two Grafanas would send each alert twice |

**Each way into `door-in` listens on one network only,** so `sign-in-public` can't use the local one and pass for this computer. The public way in also limits requests (`limit-public` in `door-in.yml`).

**The general log of the sign-in stays off** (`standard_logging`): it writes the Google access token of each sign-in. The log of requests and the log of sign-ins stay on, without the address Google returns to, which holds a one-time code.

**The logs of both sign-ins also go to Grafana,** to the dashboard "Sign-ins", environment `test` ([how](../observability/README.md#how-the-data-flows)). What `door-in` refuses goes there too, without a panel: search for `{service_name="door-in"}`. A new sign-in here sends a real alert email.

**The sign-in removes every cookie and login header** before it passes a request on (`Cookie` and `Authorization` in `oauth2-proxy.yml`). Its own cookie would let a hacked Grafana open the app as you, and a login header would let the Grafana `admin` in from outside.

**Grafana** opens at `http://localhost:8482/grafana` with no second login, for an email that has a user there. It uses the [settings of the real one](../observability/README.md#grafana-behind-the-google-sign-in).

## Run it

1. Write the private files. The script asks for two of your emails and the Google client; the secret is not shown. With `-MadeUp` it asks nothing, which is enough for every check without a sign-in.

   ```powershell
   ./infra/sign-in-test/new-private-files.ps1
   ```

   **A folder made before 2027-01-01** lacks `app/google-client.env`, and the app stops at the start without it. Add it:

   ```powershell
   $private = 'infra/sign-in-test/private'
   New-Item -ItemType Directory "$private/app" | Out-Null
   (Get-Content "$private/oauth2-local/address-and-client.env") -match '^OAUTH2_PROXY_CLIENT_ID=' -replace '^OAUTH2_PROXY_CLIENT_ID', 'GoogleSignIn__ClientId' | Set-Content "$private/app/google-client.env"
   ```

2. Start `infra/observability` if it isn't running, then this, and open `http://localhost:8482`:

   ```powershell
   docker compose -f infra/sign-in-test/docker-compose.yml up --build -d
   ```

3. The first time, give Grafana its viewer. Open `http://localhost:8484/grafana` as `admin`, with the password of `private/grafana/admin-password`; that user works only at this address. In **Administration → Users**, create a user with your Google email and the role Viewer.

4. After a change to the list of allowed emails, restart the sign-in: on Docker for Windows it doesn't notice the change by itself. A person taken off the list is then refused at their next request.

   ```powershell
   docker compose -f infra/sign-in-test/docker-compose.yml restart sign-in-local sign-in-public
   ```

5. Stop it with the same command and `down`. Delete the folder `private` when the test is over: it holds the secrets.

## The public address

**Open it only while you test.** Scanners find it within a minute. Use a Tailscale machine of its own, never the one of the installed app.

The first time:

1. In the [Tailscale admin console](https://login.tailscale.com/admin), turn on **MagicDNS** and **HTTPS Certificates** on the DNS page. In **Access controls → JSON editor**, allow Funnel:

   ```json
   "nodeAttrs": [{ "target": ["autogroup:member"], "attr": ["funnel"] }],
   ```

2. Choose a machine name that says nothing about its use, because it becomes public, and write it in `private/tailscale/machine-name.env`.
3. In **Settings → Keys**, generate a key: not reusable, 1 day, not ephemeral, no tags. Save it without showing it:

   ```powershell
   Set-Content infra/sign-in-test/private/tailscale/secrets/join-key -NoNewline -Value ((Read-Host 'Join key' -MaskInput).Trim())
   ```

4. Open the address (below), read its name on the **Machines** page, and choose **Disable key expiry** there. Delete the file `join-key`: it is used once.
5. Put the address in `private/oauth2-public/address-and-client.env`, add the same return address to the Google client, and run the `up` command of "Run it" again.

Open and close it:

```powershell
docker compose -f infra/sign-in-test/docker-compose.yml up -d --scale tailscale=1
docker compose -f infra/sign-in-test/docker-compose.yml stop tailscale
```

A plain `up` or `down` closes it too. To close it from another place, see [emergency.md](../../docs/emergency.md#close-the-public-address).
