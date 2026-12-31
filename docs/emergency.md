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
| Anything looks wrong, or a serious flaw in Traefik, oauth2-proxy or Tailscale | Close the public address until it is fixed |
| The alert "A request passed the sign-in without a name" | Close the public address, then follow [Somebody got in](#somebody-got-in-or-a-secret-leaked) |
| A "New sign-in" email that neither of you caused | The same |
| The address is flooded with requests | Close it: the flood ends for this computer. Open it again later |
| You want to stop changes from the internet and still read | Set `publicAddressReadOnly` to `true` in `E:\apps\financial\secrets\access\access.json`. It counts from the next request, for everyone. It stops nobody from reading |
| Your phone is lost | Lock or erase it from another device, with the phone maker's "find my phone" service, and close the public address. At this computer, [end every sign-in](#end-every-sign-in). Then remove the phone from the Google account. Changing the Google password does not end a sign-in |
| The second person's phone is lost, or their access must end | [Take the access away](../infra/production/README.md#people). To give it back later, first end every sign-in: the old one works again otherwise |
| The sign-in fails on this computer | The data is untouched. Check that the address is `127.0.0.1:8480`, not `localhost`. Without internet, wait: a new sign-in needs Google. After an update of oauth2-proxy, go back to the version before it. Never open a way in without the sign-in |

## End every sign-in

Everyone has to sign in again, on every device:

```powershell
foreach ($side in 'local', 'public') { [IO.File]::WriteAllBytes("E:\apps\financial\secrets\oauth2-$side\secrets\cookie-secret", [Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) }
docker restart financial-production-sign-in-local-1 financial-production-sign-in-public-1
```

## Somebody got in, or a secret leaked

1. Close the public address. If the app itself may have been reached, stop it too: `docker stop financial-production-app-1`.
2. Save the logs of the sign-ins and the app from Grafana: Loki deletes them after 7 days.
3. If the Google account may be the way in, change its password, sign out the devices you don't know, and check its second step and recovery options. The data and its backups are in that account too.
4. Remove the machine in Tailscale's admin console.
5. [End every sign-in](#end-every-sign-in). In Google Cloud, make a new secret for the client of the sign-in, write it in `client-secret` of `secrets\oauth2-local\secrets` and `secrets\oauth2-public\secrets`, and restart both sign-ins.
6. Change the secret between `door-in` and the app, which is in two files:

   ```powershell
   $secrets = 'E:\apps\financial\secrets'
   $old = (Get-Content -Raw "$secrets\access\access.json" | ConvertFrom-Json).doorInSecret
   $new = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
   foreach ($file in "$secrets\access\access.json", "$secrets\door-in\secret.yml") { (Get-Content -Raw $file).Replace($old, $new) | Set-Content $file -NoNewline }
   docker restart financial-production-door-in-1
   ```

7. If the app may have been reached, delete the Drive key in Google Cloud and create a new one ([google-setup.md](google-setup.md#google-drive)), and remove the app's calendar access in the [Google account](https://myaccount.google.com/connections).
8. If Grafana may have been reached, change its passwords and make a [new alert token](../infra/alert-email/README.md#if-the-address-or-the-token-leaks).
9. Compare the data with a copy from before it happened, and [restore](../infra/drive-backup/README.md#restore-a-copy) if needed; its step 2 is step 7 here. Start the app if you stopped it, and connect the calendar again if you removed its access.
10. Only when the way in is known and closed, [set up the public address](../infra/production/README.md#set-up-the-public-address) with a new machine. If the address changed, register the new return address in Google and write it in `secrets\oauth2-public\address-and-client.env`.

## Security check, every 3 months

- [ ] **Tailscale:** the [Machines page](https://login.tailscale.com/admin/machines) shows only the machine of the app, and the Users page only you.
- [ ] **Google account:** [your devices](https://myaccount.google.com/device-activity) and [connected apps](https://myaccount.google.com/connections) are all known. The same for the second person's account.
- [ ] **People:** `people` in `secrets\access\access.json` and both `allowed-emails` files hold only who should enter ([where](../infra/production/README.md#people)).
- [ ] **Sign-ins:** in the Grafana dashboard "Sign-ins", you know everyone who signed in, and "Let through without a name" is 0. It goes back 7 days; for older ones, look for "New sign-in" in your email.
- [ ] **Updates:** no Dependabot PR for the proxies waits without a reason, and what was merged is deployed. Squid needs [a command of its own](ci-affected-pipeline.md#security-scanning).
- [ ] **Backup:** the folder "Financial Backups" on Google Drive has a copy from last night.
- [ ] **Closing works:** close the public address, see on the phone that it stops answering, and open it again.
