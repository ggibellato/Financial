# Alert emails

`alert.gs` is a Google Apps Script that runs in the owner's Google account. Grafana calls its web address when an alert starts or ends, and the script emails the owner. No password is stored. Why it was built this way: [ADR-005](../../docs/technical/adr/ADR-005-alert-emails.md).

| | |
|---|---|
| What Grafana sends | The token, the name of the alert, and whether it started or ended. For "New sign-in", also the email that signed in. No amounts, account names or links |
| Who gets the email | Only the owner of the script; the message cannot change it |
| Daily limit | 20 emails. The last one says that no more come that day. Google allows 100 a day for the whole account, and the backup's warnings share them |
| Wrong token, or the script fails | Nothing is sent. Google still answers with status 200, so Grafana does not show a problem. See [If the weekly email stops](#if-the-weekly-email-stops) |

**Proof that it still works:** an email "Financial alerts are working" about once a week, from the alert "Alerts are working" ([Dashboards and alerts](../observability/README.md#dashboards-and-alerts)).

**To test it at any time,** open Grafana, **Alerting → Contact points → email → Test**. An email arrives within a minute.

**It does not report** that the computer is off, asleep or offline: nothing calls the script then.

## Set it up

1. Open [script.google.com](https://script.google.com) and create a project named "Financial Alerts". **Never add this code to the backup project,** which can reach the whole Drive: this one has a public address.
2. Replace the content of `Code.gs` with `alert.gs`, and save.
3. Choose `setUp` in the list of functions and press **Run**. Google asks for access to send email as you and to see your email address, and warns that the app is not verified: **Advanced → Go to Financial Alerts**. **Tick every box** in the list of permissions: without the one to send email, the script accepts alerts and emails nothing. If it asks for Drive or for reading email, stop.
4. A test email arrives, and the **Execution log** shows the token.
5. Press **Deploy → New deployment**, choose the type **Web app**, **Execute as: Me** and **Who has access: Anyone**. If Google asks for permissions again, tick every box again. Copy the web app address, which ends in `/exec`.
6. Save both on the computer, one value in each file, outside the repository. Grafana does not start without them:
   - `E:\apps\financial\secrets\alert-email\address.txt`
   - `E:\apps\financial\secrets\alert-email\token.txt`
7. Start Grafana, or restart it if it is running ([commands](../observability/README.md#start-stop-and-change)), then send a test as above. This checks the address and the token.

**The script knows the alert "Alerts are working" by its name.** Change that name in both places.

**After a change to `alert.gs`,** paste it again, then **Deploy → Manage deployments → Edit → Version: New version**. A new deployment instead would change the address.

## If the weekly email stops

Wait until 9 days have passed with the computer in use. Then:

1. Send a test from Grafana: **Alerting → Contact points → email → Test**.
2. If the test arrives, the emails work: check under **Alerting → Alert rules** that "Alerts are working" is firing.
3. If it does not, open the Google project and read the error under **Executions**. "Refused: wrong token" means that `token.txt` is not the script's token.
4. If a permission is missing, run `askForPermissions`, tick every box and publish a new version.

## If the address or the token leaks

Keep the address as secret as the token. Neither lets anybody email someone else or reach other Google data, but each can stop real alerts from arriving:

| Leaked | What a stranger can do | Do |
|---|---|---|
| The address and the token | Send the owner false alerts, up to the daily limit. The real ones are then not emailed until the next day | Run `setUp` again: it makes a new token and the old one stops working. Put the new one in `token.txt` and restart Grafana |
| The address alone | Call the script so often that Google's daily limits for the account are used up. Real alerts then fail without a sign | **Deploy → New deployment** gives a new address. Put it in `address.txt`, restart Grafana, then **Manage deployments → Archive** the old one |

To stop everything, archive the deployment.

Any Grafana account, a viewer included, can read both through Grafana's API. Give no account to anybody who should not send alerts.

## Test the script

`node --test infra/alert-email/alert.test.mjs` runs it against a fake Google. CI runs it too.
