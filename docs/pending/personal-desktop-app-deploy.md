# Personal app on the Windows 11 desktop: deployment and private remote access

Written 2026-12-17 from a planning conversation. This file is self-contained, so a session with no other context can continue from it.

> **Status.** This file is a plan. No step was run. Every command is **(unverified)** on the target machine.

> **For the session that reads this file.** Ask the user for the values in Part A before any step. Ask before each step that needs an elevated PowerShell. Run the check at the end of each step and report the result.

<details open>

<summary><strong>Part A. Context, decisions and values to fill in</strong></summary>

<dl><dd>

**The app:** C# on .NET 10 with a TypeScript frontend. It runs on the user's personal Windows 11 desktop. Only the user uses it, on the user's own devices, including a mobile outside the home network.

**Decisions and their reasons**

| Decision | Reason |
|---|---|
| Deploy directly on Windows 11, not on WSL2 Ubuntu. | The app stays on the desktop. WSL2 adds a virtual machine, a second network layer and start-up problems. |
| WSL2 is not used for isolation. | WSL2 is not a security boundary. By default it mounts the Windows drives and can start Windows programs as the Windows user. |
| Remote access through Tailscale with `tailscale serve`. | Only the user's devices reach the app. Nothing is open to the internet. The router needs no change. |
| Never use `tailscale funnel` or router port forwarding. | Both publish the app to the public internet. |
| The app runs as a Windows Service under the virtual service account `NT SERVICE\<ServiceName>`. | The service starts at boot with no login. A compromised app gets only that account's rights. |
| The service account reads and runs the release folders and writes only in `data`. | A compromised app cannot replace its own binaries or read the user's files. |
| Development runs apart from the service, with `dotnet watch` on another port and its own data. | The deployed app keeps working while the code changes. |
| One script deploys: publish to a new release folder, then switch the `current` junction. | A failed build changes nothing. Rollback is a junction switch. |

**Values to fill in** (the commands below use the placeholder)

| Placeholder | Meaning |
|---|---|
| `MyApp` | The service name and the executable name. |
| `.\src\MyApp` | The path of the C# project to publish. |
| `5000` | The local port the deployed app listens on. |
| `C:\apps\myapp` | The deployment root. It holds `releases\`, `current` and `data\`. |

**Stronger isolation, if the desktop holds data the user cannot afford to expose** (not chosen): a Hyper-V virtual machine with Ubuntu, or a separate small machine.

</dd></dl>

</details>

<details open>

<summary><strong>Part B. One-time setup on the desktop</strong></summary>

<dl><dd>

<details open>

<summary>B1. Prepare the app</summary>

1. Add the package `Microsoft.Extensions.Hosting.WindowsServices` and call `builder.Services.AddWindowsService()`.
2. Make the TypeScript build a step of `dotnet publish` (a target in the `.csproj` that runs `npm run build`).
3. Move everything the app writes (database, logs, uploaded files) and the production settings to `C:\apps\myapp\data`.
4. Keep Kestrel on `localhost` and port `5000`. `tailscale serve` forwards to it.
5. Keep a login in the app if it holds sensitive data.

✅ `dotnet publish .\src\MyApp -c Release -o <temp folder>` produces `MyApp.exe` and the built frontend.

</details>

<details open>

<summary>B2. Create the folders and the first release</summary>

1. Create `C:\apps\myapp\releases` and `C:\apps\myapp\data`.
2. Publish a first release and create the `current` junction with the script in Part C, without the `Stop-Service` and `Start-Service` lines.

✅ `C:\apps\myapp\current\MyApp.exe` exists.

</details>

<details open>

<summary>B3. Create the service under the virtual account (elevated PowerShell)</summary>

```powershell
sc.exe create MyApp binPath= "C:\apps\myapp\current\MyApp.exe" start= auto
```

```powershell
sc.exe config MyApp obj= "NT SERVICE\MyApp"
```

```powershell
[System.Diagnostics.EventLog]::CreateEventSource('MyApp','Application')
```

   > **Why the event source.** `AddWindowsService()` writes to the Windows event log, and only an administrator can create the log source.

</details>

<details open>

<summary>B4. Set the folder permissions (elevated PowerShell)</summary>

```powershell
icacls C:\apps\myapp /inheritance:r /grant "Administrators:(OI)(CI)F" "SYSTEM:(OI)(CI)F" "${env:USERNAME}:(OI)(CI)M" "NT SERVICE\MyApp:(OI)(CI)RX"
```

```powershell
icacls C:\apps\myapp\data /grant "NT SERVICE\MyApp:(OI)(CI)M"
```

   > **Run as the right user.** `${env:USERNAME}` must be the user who deploys. In an elevated PowerShell of another account, write that user's name instead.

Then start the service and check the account:

```powershell
Start-Service MyApp
```

```powershell
Get-CimInstance Win32_Service -Filter "Name='MyApp'" | Select-Object Name, StartName, State
```

✅ `StartName` is `NT SERVICE\MyApp` and `State` is `Running`. `http://localhost:5000` opens the app, and a feature that writes data works.

</details>

<details open>

<summary>B5. Optional: stop and start the service without elevation</summary>

1. Get the deploying user's SID with `whoami /user`.
2. Read the current rule with `sc.exe sdshow MyApp`.
3. Add `(A;;RPWPLOCRRC;;;<SID>)` to the `D:` part, before `S:`.
4. Apply it with `sc.exe sdset MyApp "<new string>"`.

✅ `Restart-Service MyApp` works in a normal PowerShell.

</details>

<details open>

<summary>B6. Tailscale</summary>

1. Install Tailscale on the desktop and on the mobile. Sign in with the same account on both.
2. Turn on multi-factor authentication for that account.
3. In the admin console, turn on **MagicDNS** and **HTTPS Certificates**.
4. In the admin console, disable key expiry for the desktop.
5. In the Tailscale tray menu on the desktop, turn on "Run unattended".
6. Publish the local port to the user's devices:

```powershell
tailscale serve --bg 5000
```

7. Turn off sleep on the desktop.

✅ With mobile data (not the home Wi-Fi) and Tailscale connected, the mobile opens `https://<desktop-name>.<tailnet>.ts.net`.

</details>

</dd></dl>

</details>

<details open>

<summary><strong>Part C. Daily workflow</strong></summary>

<dl><dd>

**Development:** run `dotnet watch` on another port with development data. Do not touch the service.

**Deployment:** run this script from the repo root (`deploy.ps1`). It needs the right to stop the service (B5, or an elevated PowerShell).

```powershell
$ErrorActionPreference = 'Stop'
$root    = 'C:\apps\myapp'
$release = Join-Path $root "releases\$(Get-Date -Format yyyyMMdd-HHmmss)"

dotnet publish .\src\MyApp -c Release -o $release
if ($LASTEXITCODE) { throw 'Publish failed. The service was not changed.' }

Stop-Service MyApp
if (Test-Path "$root\current") { (Get-Item "$root\current").Delete() }
New-Item -ItemType Junction -Path "$root\current" -Target $release | Out-Null
Start-Service MyApp

Get-ChildItem "$root\releases" | Sort-Object Name -Descending |
    Select-Object -Skip 5 | Remove-Item -Recurse -Force
```

✅ The service is `Running` and the app shows the change.

**Rollback:** stop the service, point `current` at the previous release folder, start the service.

**Database changes:** copy the database file before each deployment. Apply migrations at start-up.

**Later, optional:** a git `post-merge` hook on `main`, or a self-hosted GitHub Actions runner on the desktop, runs the script.

</dd></dl>

</details>
