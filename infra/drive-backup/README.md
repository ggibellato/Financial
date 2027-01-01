# Daily backup of the data files

`backup.gs` is a Google Apps Script that runs in the owner's Google account. Between 3 and 4 every morning (London time) it copies the three data files on Drive to the folder "Financial Backups". The computer can be off.

The app signs in to Google as a service account, which sees only what is shared with it. The backup folder is not shared, so the app and its key cannot read, change or delete a copy.

| | |
|---|---|
| Name of a copy | `data-cashflow_2027-01-10_0312.json.gz` |
| Kept for | 30 days, then moved to the trash. Google deletes it for good 30 days later |
| Checked | Each file opens, has data in it, and is not over 20% smaller than the last good copy |
| When something is wrong | The copy is marked `_SUSPECT`, no older copy of that file is deleted, and an email says why |
| When the script itself fails | Google emails a "Summary of failures for Apps Script" |

**It does not protect against:**

- **Somebody inside the owner's Google account.** Originals and copies are both there. Keep two-step verification on. The [weekly backup to OneDrive](../onedrive-backup/README.md) is outside it.
- **A small wrong change.** The checks do not see one wrong amount. There are 30 days to notice it, plus 30 in the trash.
- **Changes since the last copy,** up to a day.
- **The daily run being removed or turned off.** Nothing warns about that: look in the folder now and then.

## Set it up

1. Open [script.google.com](https://script.google.com) with the account that owns the data files, and create a project named "Financial Backup". Never share this project: whoever edits it can reach the whole Drive.
2. Replace the content of `Code.gs` with `backup.gs`, and save.
3. Choose `setUp` in the list of functions and press **Run**. Google asks for access to Drive, to send email as you, to your email address and to run when you are away. It also warns that the app is not verified, because you wrote it: **Advanced → Go to Financial Backup**.
4. In Drive, check that "Financial Backups" has three files and that only you have access.
5. In the project, open **Triggers** (the clock). There is one, for `backUpDataFiles`. Edit it and set the failure notification to **Notify me immediately**.

`setUp` finds the files by name, remembers their Drive IDs, creates the folder and the daily run, and makes the first copies. Running it again is safe, but it recreates the daily run, so repeat step 5 afterwards. The folder can be moved, but never into a shared folder.

After a change to `backup.gs`, paste it into the project again. Nothing deploys it.

## When a warning arrives

| Email says | Do |
|---|---|
| Shrank, and you know why | Rename that copy without `_SUSPECT`. It becomes the new normal size |
| Shrank, empty or cannot be read, and you don't know why | Stop the app and restore (below) |
| Renamed, in the trash or not backed up | Find out who did it. If the file was replaced on purpose, run `setUp` again so the script follows the new file |
| The folder is shared | Remove everyone else |

If the folder was deleted for good, Google emails a failure and `setUp` alone does not repair it: in the project, open **Project Settings → Script properties**, delete `backupFolderId`, save, and run `setUp`. It creates a new folder.

## Restore a copy

1. Stop the app: `docker compose -p financial-production stop app`.
2. **After an attack,** first delete the service account's key in Google Cloud and create a new one ([google-setup.md](../../docs/google-setup.md#google-drive)). Otherwise the data can be destroyed again.
3. Download the last good copy and rename it to the original name, for example `data-cashflow.json.gz`. If a release changed the version of that data file after the copy was made, migrate the copy first, or the app will not start ([12-deployment.md](../../docs/baseline/12-deployment.md#when-a-release-changes-the-cashflow-data-version)).
4. Upload it as a new version of the original ([google-setup.md](../../docs/google-setup.md#edit-a-drive-file-by-hand), step 4). If the original is gone, upload the copy as a new file, share it with the service account as editor and run `setUp` again.
5. Start the app: `docker compose -p financial-production start app`. Check a few recent entries.

## Test a copy without touching the real data

Download one copy of each file into an empty folder, such as `E:\restore-test`, and run from the repo folder:

```powershell
Get-ChildItem E:\restore-test\*.gz | ForEach-Object { ./scripts/gzip-data-file.ps1 -Path $_.FullName -Expand }
$env:Investment__DataJsonFile = (Get-Item E:\restore-test\data-investment_*.json).FullName
$env:CashFlow__DataJsonFile = (Get-Item E:\restore-test\data-cashflow_*.json).FullName
$env:FxRates__DataJsonFile = (Get-Item E:\restore-test\data-fx-rates_*.json).FullName
dotnet run --project src/Financial.Api
```

Run `npm run dev` in `src/Financial.Web` and compare `http://localhost:5173` with the installed app. Then close that terminal, so the three settings go away, and delete the folder.

## Change the script

`node --test infra/drive-backup/backup.test.mjs` runs it against a fake Drive. CI runs it too.
