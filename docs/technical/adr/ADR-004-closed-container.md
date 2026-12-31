# Run the Installed App in a Closed Container

- Status: Accepted
- Date: 2026-12-25
- Deciders: Gleison Gibellato da Silva
- Related: `infra/production/README.md` (how it works today), `docs/baseline/12-deployment.md` §Local deploy, `ADR-003-observability-stack.md` (how the app is measured), `docs/completed/app-instrumentation-and-always-on.md` (the plan and all options), `docs/pending/always-on-next-steps.md` (what is still open)

## Status

Accepted. Live since 2026-12-25. Implemented by pull requests 1784 and 1786 to 1789.

Update, 2026-12-31: the app now has a sign-in, a public address and other ports. See
`ADR-006-public-address-with-google-sign-in.md`.

## Context

The app was started by hand with a script and ran with all the rights of the user's Windows
account. Three things had to change:

- **It had to run by itself**, so it is there when needed and its availability can be measured.
- **An update had to be safe.** The old script killed the app, so a change made in the last seconds
  could be lost, and nothing checked that the new version worked.
- **A hacked app had to reach as little as possible.** The app has no login, reads web pages of
  other companies and holds a Google key. It could read and change everything the user could.

The rule the user set for the last point: everything is closed, and only what the app needs is
opened.

The first plan was a Windows Service with its own account. It was built and tested before this
decision:

- An account of its own can read and change whatever is not blocked. On this computer every signed-in
  account may change files on `D:`, `E:` and in new folders of `C:\`. Blocking `E:` meant writing a rule
  on every file.
- `sc.exe sidtype <name> restricted` refuses all writing except where it is allowed. With it, Windows
  also refused HTTPS to the service ("No credentials are available in the security package"), so the
  app could not reach Google Drive. Without it, the same test passed.

## Decision

1. **The installed app runs in a Linux container**, from the same `Dockerfile` as the test container.
2. **It sees only four folders** of `E:\apps\financial`: `config` and `secrets` read-only, `state` and
   `logs` writable. Its own files are read-only. It runs without administrator rights and with limits
   on memory and processes.
3. **It has no network of its own.** It is only on internal Docker networks. Two proxies are its doors:
   - Traefik (`door-in`) passes the requests of port 8080 to it, only when they use this computer's own
     names or home network addresses.
   - Squid (`door-out`) lets HTTPS out only to the sites in `allowed-sites.txt`, and logs what it
     refuses.
4. **Telemetry has its own internal network**, `telemetry`, shared only by the app and the Collector.
   The app and the observability stack can start without each other.
5. **Every deploy is an image with its own version.** `scripts/deploy.ps1` builds it while the old one
   runs, switches, waits for `/health`, and puts the previous image and settings back when the new
   version crashes or does not answer.
6. **Settings are in one file**, `appsettings.Production.json`. The log level and the switches for
   traces, metrics and logs apply without a restart.
7. **Each Google credential opens as little as possible.** The Drive key opens only the files shared
   with it. The Calendar connection opens only the app's own calendar and the list of calendars.
8. **Every compose file is under `infra/`**, one folder per group of containers, each with its own
   project name.

## Alternatives Considered

- **A Windows Service under a virtual account.** Rejected after testing, for the reasons above. Its
  advantage was real: it starts at boot, before anyone signs in.
- **Task Scheduler with the old start script.** Rejected. It keeps all the user's rights.
- **A container without the proxies.** Rejected. It closes the files, but Docker lets a container
  connect to anything, including the router and other devices at home.
- **A door out that allows the whole internet except the home network.** Rejected. A hacked app could
  send the data anywhere. The app uses about ten sites, so a list is practical.
- **Windows containers.** Rejected. The app needs nothing from Windows, the images are much larger, and
  Docker Desktop runs one kind at a time, so the observability stack could not run beside it.
- **A virtual machine or a second computer.** Rejected for now. Stronger isolation, but more to buy or
  maintain.
- **A secret vault, or encrypting the key with Windows.** Rejected. The app must be able to open its
  secrets, so whoever controls it can too. What helps is point 7.

## Consequences

### Positive

- A hacked app cannot read the user's files, change its own program, or reach other devices. It can
  still use what the app uses.
- A new folder or disk on the computer is closed to the app without doing anything.
- An update costs about 15 to 45 seconds and undoes itself when it fails.
- The app stops normally, so pending changes are saved first.
- Traefik in front makes two versions side by side possible later.

### Negative

- **The app starts only after signing in to Windows**, with Docker Desktop. After a restart, nobody
  reaches it until then.
- A new outside address, for example of a price source, must be added to `allowed-sites.txt`, or it is
  refused.
- Google is on the list, so data could still leave through Google.
- Three containers run instead of one program. Traefik, Squid and the base images must be updated.
- The app still has no login: every device on the home network can open it.
- A hacked Windows account still controls everything, Docker included.

## Review This Decision When

- The app must be reachable before anyone signs in to Windows.
- The app gets a login, or is opened from outside the home.
- The list of sites changes so often that it gets in the way.
- The installed app moves to another computer or to Kubernetes.
