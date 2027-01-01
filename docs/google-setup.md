# Google Setup

Everything needed to connect the app to Google Drive (data storage) and Google Calendar (card due dates). Both are optional: without them the app uses local JSON files and has no calendar.

| | Google Drive | Google Calendar |
|---|---|---|
| Used for | Storing the three data files | One event per card with something to pay, on its due date |
| Google Cloud credential | **Service account** key file (JSON) | **OAuth 2.0 client**, type "Web application" |
| API to enable | Google Drive API | Google Calendar API |
| `CredentialsPath` means | The key file **you download** from Google | The file **the app writes** with the connection's tokens |
| Turned on by | `Provider` = `GoogleDriveJson` | Client id, secret and redirect URI, then Connect in the app |

Never put credentials in a tracked file.

## Google Drive

1. In [Google Cloud Console](https://console.cloud.google.com/apis/credentials), enable the Drive API, create a service account and download its JSON key.
2. Upload the data files to Drive. The app only updates files; it never creates them.
3. Share each file with the service account's email address, with edit rights.
4. Set these for each document (`Investment`, `CashFlow`, `FxRates`):

| Setting | Value |
|---|---|
| `<Section>:Repository:Provider` | `GoogleDriveJson` (default `LocalJson`; any other value stops the app at startup) |
| `<Section>:GoogleDrive:CredentialsPath` | Path of the service-account key file. All three can use the same one |
| `<Section>:GoogleDrive:FilePath` | Name of the file on Drive |

**The app finds the file by name only.** It ignores folders in `FilePath` and does not accept a Drive file ID. Two files with the same name are an error. Files in the trash do not count, and a Drive shortcut is followed.

**If CashFlow looks empty, check the file's name and sharing, and enter no data.** When the file is not found, the app does not start for Investment, but CashFlow and FX rates start empty without an error.

**A name ending in `.gz` is stored gzipped**, about a tenth of the size. Any other name is plain JSON. `appsettings.Production.json` uses `data-investment.json.gz`, `data-cashflow.json.gz` and `data-fx-rates.json.gz`. Every save replaces the whole file in one upload.

**Daily copies** of these files are made by a script in your Google account, in a folder the app cannot reach: [infra/drive-backup](../infra/drive-backup/README.md). A weekly one goes outside Google: [infra/onedrive-backup](../infra/onedrive-backup/README.md).

### Edit a Drive file by hand

1. Stop the app, so it can't save over your edit.
2. Download the file and keep that download as the backup.
3. Unzip a copy, edit it and zip it again:

   ```powershell
   ./scripts/gzip-data-file.ps1 -Path <copy>.json.gz -Expand   # writes <copy>.json
   ./scripts/gzip-data-file.ps1 -Path <edited>.json            # writes <edited>.json.gz
   ```

   The script stops if the target file already exists.
4. Give the result the name of the original. In Drive, right-click the original, **File information → Manage versions → Upload new version**, then start the app. Never delete the original and upload a new file: that loses its sharing and its ID, which the [daily backup](../infra/drive-backup/README.md) follows.

### Move from plain to gzipped files

Stop the app, download the plain files, gzip each one, upload the `.json.gz` files, then deploy and start. Keep the plain files as a backup, but rename them on Drive (for example `data-cashflow.json.pre-gzip`): the app no longer updates them, and an older build would load them without warning.

## Google Calendar

1. In Google Cloud Console, enable the Calendar API and create an OAuth client of type "Web application".
2. Add the redirect URI: `{base address of the app}/api/v1/financial/integrations/calendar/callback`. It must match `RedirectUri` exactly.
3. Set these:

| Setting | Value |
|---|---|
| `CashFlow:GoogleCalendar:ClientId` | From the OAuth client |
| `CashFlow:GoogleCalendar:ClientSecretPath` | Path of a text file that holds only the client's secret. Without it, the app takes the secret from `CashFlow:GoogleCalendar:ClientSecret` |
| `CashFlow:GoogleCalendar:RedirectUri` | The address of step 2 |
| `CashFlow:GoogleCalendar:CredentialsPath` | Where the app keeps the tokens. Default `data/google-calendar-credentials.json` in the app folder; the repo's `data/` in Development. The deployed install keeps it in `secrets\google-calendar-connection`, which a deploy does not touch |

4. Connect in **Settings → Integrations**. The same page shows each card's sync status, retries a failed sync and disconnects.

While these are not set, the integration is off: trying to connect returns an error and the rest of the app is unaffected.

**The app asks Google only for what it uses:** `calendar.app.created` (create its own calendar and manage the events there), `calendar.calendarlist.readonly` (read the list of calendars, to find its own again after a reconnect) and `userinfo.email`. It cannot read or change events in your other calendars. If the consent page shows checkboxes, tick them all.

**A connection keeps the access it was given.** One made when the app still asked for the whole Google Calendar must be replaced:

1. Disconnect in **Settings → Integrations**.
2. In your [Google Account's third-party connections](https://myaccount.google.com/connections), check that the app is gone, and remove it if not.
3. Connect again. The app creates "Financial Calendar" and fills it from your cards.
4. Delete the old calendar, "Financial - Credit Card Due Dates", in Google Calendar. The app no longer uses it.

What it does once connected:

- Each active card with a due date and an amount to pay has one event on that date, from 10:00 to 11:00, with reminders one day and one hour before. When nothing is due, the event is removed. For a card with calculated due dates, it is the oldest closed statement still owing, or else the next to close; for typed due dates, the latest one. The events live in a calendar of their own, "Financial Calendar".
- Any change to what the card owes or to its due dates updates the event in the background. It never blocks or fails the save.
- API: `POST integrations/calendar/credit-cards/{id}/resync`, `POST integrations/calendar/resync-all` and `GET integrations/calendar/credit-cards/sync-status`.

## Where the values go

| Install | Drive | Calendar |
|---|---|---|
| Deployed (`scripts/deploy.ps1`) | The key file is `secrets\google-drive\google-drive-key.json` in the [install folder](baseline/12-deployment.md#install-folder). The provider and file names come from `appsettings.Production.json` | The secret is in `secrets\google-calendar\client-secret.txt`. `scripts/deploy.local.json` has `GoogleCalendarClientId` and `GoogleCalendarRedirectUri`. The app keeps the tokens in `secrets\google-calendar-connection\connection.json` |
| Local run (`dotnet run`) | Off: Development uses `LocalJson` | Environment variables, for example `CashFlow__GoogleCalendar__ClientId`. The redirect URI uses port 5190 |
| Compose test container | Off: always `LocalJson` | Always off: `infra/test/docker-compose.yml` sets none of the values, so test data never reaches the real calendar |
| Google Sheets import tool | `GoogleDrive:CredentialsPath` in `src/Tools/ImportGoogleSpreadSheets/appsettings.json` | — |

The first deploy creates `scripts/deploy.local.json` (ignored by git) from `scripts/deploy.local.example.json`. The deploy script copies its values into the deployed `appsettings.Production.json`, so edit them there and deploy again.
