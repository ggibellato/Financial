# Weekly backup to OneDrive

The [daily backup](../drive-backup/README.md) and the original files are in the same Google account, so losing that account could lose both. This one keeps a second set outside Google: every week this computer reads the three data files on Google Drive, encrypts them and saves them in the OneDrive folder, which uploads them to Microsoft.

| | |
|---|---|
| When | Sundays at 10:00, or as soon as you are signed in to Windows after that |
| Where | `Financial Backups` in the personal OneDrive folder |
| Name of a copy | `data-cashflow_2027-01-10_1000.json.gz.enc` |
| Kept | The last 12, and the first of each month for 12 months. Deleted ones stay in the recycle bin of OneDrive for a while |
| Checked | Each file opens, has data in it, and is not over 20% smaller than the last good copy. Each copy is opened again after it is saved |
| When something is wrong | The copy is marked `_SUSPECT`, no older copy of that file is deleted, and an email "Financial alert: OneDrive backup needs attention" comes through the [alert script](../alert-email/README.md). The reason is in `last-run.txt` |

It runs from its own copy in `E:\apps\financial\onedrive-backup`, signs in to Google with the key of the app and asks for read access only.

**The password is the only way to open the copies. Keep it outside Google, OneDrive and this computer**, for example on paper: you need it exactly when those are lost. This computer keeps it too, readable only by your Windows user, so that the backup can run alone.

**It does not protect against:**

- **Somebody inside this computer.** They can read the data and delete the copies. OneDrive keeps deleted files in its recycle bin for a while.
- **A backup that never runs,** because the task was removed or the computer stayed off. Nothing warns about that, so the [security check](../../docs/emergency.md#security-check-every-3-months) looks at the date of the last copy.
- **Changes since the last copy,** up to a week. The daily backup covers those.

## Set it up

OneDrive must be signed in on this computer, and the [alert emails](../alert-email/README.md#set-it-up) set up.

1. Choose a password of at least 16 characters and write it down in a safe place.
2. From the repo folder, run this. It asks for the password twice, copies the scripts and creates the scheduled task. It makes no backup:

   ```powershell
   ./infra/onedrive-backup/set-up.ps1
   ```

3. Make the first copy. It must end with "All files backed up.":

   ```powershell
   & 'E:\apps\financial\onedrive-backup\backup.ps1'
   ```

4. Check on [onedrive.com](https://onedrive.live.com) that the three files are there.
5. Prove that the password you wrote down opens a copy: do "Open a copy" below.

After a change to these scripts, run `set-up.ps1` again. It keeps the password.

**To change the password,** delete `E:\apps\financial\secrets\onedrive-backup\password.xml` and run `set-up.ps1`. Older copies still need the old password, so keep it for a year.

## Open a copy

```powershell
& 'E:\apps\financial\onedrive-backup\restore.ps1' -Path "$env:OneDriveConsumer\Financial Backups\<copy>.json.gz.enc" -ToFolder <empty folder outside OneDrive>
```

It asks for the password and writes `<copy>.json.gz`, not encrypted. Delete that file when you are done. Without this computer, follow `HOW-TO-OPEN.txt`, which is beside the copies: it needs only OpenSSL.

To put the data back in the app, or to look at it without touching the real data, continue with [Restore a copy](../drive-backup/README.md#restore-a-copy) or [Test a copy](../drive-backup/README.md#test-a-copy-without-touching-the-real-data) of the daily backup.

## When the warning arrives

Read `E:\apps\financial\onedrive-backup\last-run.txt`, correct the cause and run `backup.ps1` again. If a file shrank and you know why, rename its copy without `_SUSPECT`: it becomes the new normal size. If you don't know why, stop the app and [restore](../drive-backup/README.md#restore-a-copy).

## Change the scripts

`pwsh infra/onedrive-backup/backup.test.ps1` runs the backup against a fake Google Drive with made-up data. CI runs it too. `backup.ps1` and `set-up.ps1` are not covered by it: try them by hand.
