# Emergencies and security check

What to do when something looks wrong with the public address, the sign-in or a phone, and what to check every 3 months. The commands work from any folder of this computer. How the parts work: [infra/production](../infra/production/README.md).

## Close the public address

**When in doubt, close it first.** The app keeps working on this computer.

**At this computer:**

```powershell
docker stop financial-production-tailscale-1
```

**Away from it, from any browser:** open [Tailscale's admin console](https://login.tailscale.com/admin), **Access controls → JSON editor**, delete the whole `"nodeAttrs"` part and save. Removing the machine is not enough: the address kept answering when tried.

**Check:** refresh the app on the phone. It must stop answering, within about half a minute.

**To open it again:** put the `"nodeAttrs"` part back if you deleted it ([text](../infra/sign-in-test/README.md#the-public-address)), then run the [command that opens it](../infra/production/README.md#commands).

## If something goes wrong

| Problem | Do |
|---|---|
| Anything looks wrong, a flood of requests, or a serious flaw in Traefik, oauth2-proxy or Tailscale | Close the public address until it is over or fixed |
| The alert "A request passed the sign-in without a name" or "Something called the app without going through door-in", or a "New sign-in" email that nobody in the house caused | Follow [Somebody got in](#somebody-got-in-or-a-secret-leaked) |
| Somebody took over the Tailscale account | Follow [The Tailscale account was taken over](#the-tailscale-account-was-taken-over) |
| You want to stop changes from the internet and still read | Set `publicAddressReadOnly` to `true` in `E:\apps\financial\secrets\access\access.json`. It counts from the next request, for everyone. It stops nobody from reading |
| Your phone is lost | Follow [Your phone is lost](#your-phone-is-lost) |
| The second person's phone is lost, or their access must end | [Take the access away](../infra/production/README.md#people). To give it back later, first end every sign-in: the old one works again otherwise |
| Everybody sees "The app can't check who may open it" | `access.json` has a typing mistake, or is missing. Correct it: the app reads it again by itself. The data is untouched |
| Everybody sees "The app can't check your Google sign-in right now" | The app has just started and can't read Google's public keys. Check the internet connection and the log of `door-out`; the app tries again by itself. The data is untouched |
| The sign-in fails on this computer | The data is untouched. Check that the address is `127.0.0.1:8480`, not `localhost`. Without internet, wait: a sign-in needs Google, and an open one ends within the hour. After an update of oauth2-proxy, go back to the version before it. Never open a way in without the sign-in |

## Your phone is lost

1. Lock or erase it from another device, with the phone maker's "find my phone" service.
2. [Close the public address](#close-the-public-address).
3. At this computer, [end every sign-in](#end-every-sign-in). Don't count on a new Google password to end one.
4. Remove the phone from the Google account. Only then open the address again.

## The Tailscale account was taken over

Whoever holds it can put a machine of their own under the public address, and your browser would send the sign-in cookie to it. So closing the address on this computer is not enough.

1. Don't open the public address on any device, and [close it](#close-the-public-address) at this computer.
2. [End every sign-in](#end-every-sign-in): a copied cookie stops working.
3. Take the account back. If you sign in to Tailscale with Google, secure the Google account first: change its password, sign out the devices you don't know and check its second step.
4. In Tailscale's admin console, remove every machine and every user you don't know, and the old machine of the app. On **Settings → Keys**, revoke all keys.
5. Empty the folder `secrets\tailscale\state` and [set up the public address](../infra/production/README.md#set-up-the-public-address) again with a **new name**.
6. In the Google client of the sign-in, register the new return address and **remove the old one**: the attacker may still hold that name. Delete the old bookmarks on every device.

## End every sign-in

Everyone has to sign in again, on every device:

```powershell
foreach ($side in 'local', 'public') { [IO.File]::WriteAllBytes("E:\apps\financial\secrets\oauth2-$side\secrets\cookie-secret", [Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) }
docker restart financial-production-sign-in-local-1 financial-production-sign-in-public-1
```

**Away from this computer, one person only:** in that person's [Google account](https://myaccount.google.com/connections), remove the entry with the name of the public address (it ends in `ts.net`). Their sign-ins end at the next renewal, within the hour, on every device. **Leave the entry "Financial"**: it is the calendar. Close the public address meanwhile. Only removing the entry was tried, not removing a device.

## Somebody got in, or a secret leaked

1. Close the public address. If the app itself may have been reached, stop it too: `docker stop financial-production-app-1`.
2. Save the logs of the sign-ins and the app from Grafana: Loki deletes them after 7 days.
3. If the Google account may be the way in, change its password, sign out the devices you don't know, and check its second step and recovery options. The data and its backups are in that account too.
4. Remove the machine in Tailscale's admin console.
5. In Google Cloud, make a new secret for the client of the sign-in and **delete the old one**, which works until then. Write the new one, with no line break after it, in `client-secret` of `secrets\oauth2-local\secrets` and `secrets\oauth2-public\secrets`.
6. [End every sign-in](#end-every-sign-in). Its restart also loads the new secret.
7. Change the secret between `door-in` and the app, which is in two files:

   ```powershell
   $secrets = 'E:\apps\financial\secrets'
   $old = (Get-Content -Raw "$secrets\access\access.json" | ConvertFrom-Json).doorInSecret
   $new = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
   foreach ($file in "$secrets\access\access.json", "$secrets\door-in\secret.yml") { (Get-Content -Raw $file).Replace($old, $new) | Set-Content $file -NoNewline }
   docker restart financial-production-door-in-1
   ```

8. If the app may have been reached:
   - Delete the Drive key in Google Cloud and create a new one ([google-setup.md](google-setup.md#google-drive)).
   - Remove the app's calendar access in the [Google account](https://myaccount.google.com/connections).
   - Make a new secret for the client of the calendar, delete the old one, and write the new one in `secrets\google-calendar\client-secret.txt`.
9. If Grafana may have been reached, change its passwords and make a [new alert token](../infra/alert-email/README.md#if-the-address-or-the-token-leaks).
10. Compare the data with a copy from before it happened, and [restore](../infra/drive-backup/README.md#restore-a-copy) if needed. If the copies on Google Drive are gone too, use one from [OneDrive](../infra/onedrive-backup/README.md#open-a-copy). Skip its step about the Drive key if you already made a new one.
11. Start the app: `docker restart financial-production-app-1`. Connect the calendar again if you removed its access.
12. Only when the way in is known and closed: empty the folder `secrets\tailscale\state`, which holds the keys of the old machine, and [set up the public address](../infra/production/README.md#set-up-the-public-address) again with a new one. If the address changed, register the new return address in Google and write it in `secrets\oauth2-public\address-and-client.env`.

## Security check, every 3 months

- [ ] **Tailscale:** the [Machines page](https://login.tailscale.com/admin/machines) shows only the machine of the app, and the Users page only you. The account you sign in with has a second step.
- [ ] **Google account:** [your devices](https://myaccount.google.com/device-activity) and [connected apps](https://myaccount.google.com/connections) are all known. The same for the second person's account.
- [ ] **People:** `people` in `secrets\access\access.json` and both `allowed-emails` files hold only who should enter ([where](../infra/production/README.md#people)).
- [ ] **Alert emails:** the weekly email "Financial alerts are working" came in the last 9 days, and you know everyone in the "New sign-in" emails since the last check.
- [ ] **Updates:** no Dependabot PR for the proxies waits without a reason, and what was merged is deployed. Squid needs [a command of its own](ci-affected-pipeline.md#security-scanning).
- [ ] **Backup:** the folder "Financial Backups" on Google Drive has a copy from last night, and the one on [onedrive.com](https://onedrive.live.com) has a copy of the last 8 days. The [password](../infra/onedrive-backup/README.md) you wrote down opens it.
- [ ] **Closing works:** close the public address, see on the phone that it stops answering, and open it again.
