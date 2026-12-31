# Technical Spec: P79-F04 Read-Only Public Address

Complexity: simple. `Financial.Api` and `Financial.Web`. No new endpoint and no change to the data files.

## 1. Technical Overview

**What:** A switch in the access file. While it is on, nobody can save through the public address, the admin included. Saving on this computer works as before.

**Why:** A quick brake. If a flaw is found in the sign-in, or something looks wrong, the owner stops changes from the internet and can still look at the data from the phone.

**Included**
- The switch, off by default.
- Which address a request used, read from a header that `door-in` will set.
- The refusal, with its own code and message, and the read-only screens with the label "Read only: public address".

**Excluded**
- `door-in` setting the header: steps 2 and 8 of the [remote access plan](../../../../../completed/remote-access-plan.md), rule 14.
- A button in the app for the switch. Nobody who gets in can turn it off.

**Consumes:** the access file and the person (F01), the read-only rule (F02), the read-only screens (F03).

## 2. Architecture Impact

```mermaid
flowchart TD
    request["Request with a known person"] --> viewer{"Is it a viewer?"}
    viewer -- Yes --> own["Read only: readOnlyAccess"]
    viewer -- "No, the admin" --> on{"Is the switch on?"}
    on -- No --> save["May save"]
    on -- Yes --> address{"Does the header say local?"}
    address -- Yes --> save
    address -- "No, missing or anything else" --> public["Read only: publicReadOnly"]
```

**Design checks** (`docs/rules/design.md`)

1. *Where it belongs:* the host, beside the rest of the access check. The web app only shows the answer.
2. *Layers and direction:* no Domain, Application or Infrastructure code changes. The four places of F02 keep asking `ISavePermission`.
3. *What keeps Domain clean:* it knows neither the address nor the switch.
4. *SOLID:* open/closed. This is a second reason in the one property that F02 and F03 already use.

## 3. Technical Decisions

| Decision | Chosen approach | Alternative considered | Trade-off |
|---|---|---|---|
| The switch | `"publicAddressReadOnly": true` in the access file. Missing means off | A setting of the app | Settings are read only at startup. The access file applies from the next request |
| A value that isn't true or false, `null` included | The file can't be used, so everyone is refused (F01) | Treating it as off | A typing mistake never leaves the owner thinking the brake is on |
| The header | `X-Door-In-Address`, with `local` or `public` | The host name of the request | The caller chooses the host name. `door-in` replaces this header, and the secret proves that the request came from `door-in` |
| What counts as this computer | Exactly one header with exactly `local` | Refusing an unknown value | Missing, repeated or unknown counts as public, as the PRD says |
| A viewer on the public address, with the switch on | Keeps `readOnlyAccess` and the label "Read only" | The public reason | Her access is read-only at every address, so the other text would suggest that she can save elsewhere |
| Where the reason lives | `SignedInPerson`, which gets the fact that saving is turned off for this request | A second object on the request | `ReadOnlyReason` and `CanSave` stay the only answer, for the refusal, the four places and the access answer |
| The label's text | The web app chooses it from `readOnlyReason`. An unknown reason shows "Read only" | The server sends the text | Texts of the screen stay in the web app |
| The longer label on a phone | The label and the colour button take a second line of the top bar. "Read only" stays on one line | Shortening it | The phone is where this label matters most |
| Browser test | None | A Playwright test | The switch is one for the whole app, so turning it on would refuse the saves of the other tests that run at the same time. The API and Vitest tests cover both sides |

**Before `door-in` sends the header,** turning the switch on also stops saves on this computer, because a missing header counts as public. It is the safe side, and it only matters between turning on the check and step 8 of the plan, which do both together.

**A page that is already open** keeps its buttons until the app is opened again, as with a changed role (F03). A save gets the refusal at once, and the form keeps what was typed. After turning the switch off, reload the page to get the buttons back.

**A save accepted before the switch** ends normally, with the work it started.

## 4. Component Overview

| File Path | New/Modified | Purpose |
|---|---|---|
| `src/Financial.Api/Access/AccessFile.cs` | Modified | Reads the switch |
| `src/Financial.Api/Access/SignedInPerson.cs` | Modified | The second reason |
| `src/Financial.Api/Access/AccessMiddleware.cs` | Modified | Reads the address, sets the reason, answers with its message |
| `src/Financial.Web/src/context/AccessContext.tsx` | Modified | Keeps beside `canSave` whether the public address is the reason |
| `src/Financial.Web/src/components/ReadOnlyLabel.tsx` | Modified | The label's text by reason |
| `src/Financial.Web/src/components/ChangesOnlyPage.tsx` | Modified | The page of an address made for changing data says why by reason |
| `src/Financial.Web/src/App.tsx`, `App.css` | Modified | The label's place on a phone |

Documents: `docs/baseline/06-api.md` §Authentication (header, switch, code, example file); `docs/ui/react.md` (the reason); `docs/completed/remote-access-plan.md` (the names of the header and the switch in rule 14 and step 8, and the switch in "If something goes wrong").

## 5. API Contracts

No address or shape changes, so the OpenAPI snapshot stays as it is.

| Case | Status | `code` | `detail` | Reason in the log |
|---|---|---|---|---|
| The admin asks for anything but a plain read, through the public address with the switch on | 403 | `publicReadOnly` | "Saving from the public address is turned off. Nothing was saved." | `PublicReadOnly` |

The checks of F01 come first. The access answer then is:

```json
{ "email": "admin@example.com", "role": "admin", "canSave": false, "readOnlyReason": "publicReadOnly" }
```

**Screens**

| `readOnlyReason` | Label | Text on a page made for changing data |
|---|---|---|
| `readOnlyAccess` | Read only | Your access is read-only. |
| `publicReadOnly` | Read only: public address | Saving from the public address is turned off. |

With the check off (F01), the switch and the header do nothing.

## 6. Data Model

The access file gains one optional key. Existing files stay valid:

```json
{
  "doorInSecret": "<at least 32 random characters>",
  "publicAddressReadOnly": true,
  "people": [ { "email": "admin@example.com", "role": "admin" } ]
}
```

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. `TemporaryAccessFile` gains a file with the switch on and one with it off. The list of what isn't a plain read moves from the F02 tests to `EndpointRequests`, for both.

| Test | File | Criterion |
|---|---|---|
| Every address that isn't a plain read, as the admin through the public address with the switch on: 403 `publicReadOnly`, and the data files stay the same. The list of addresses is the one used for a viewer | `PublicAddressReadOnlyAcceptanceTests` (new) | 01, CF-04 |
| The same expense: refused with its message through the public address, stored through this computer's | same | 01 |
| Switch off, and missing: the admin saves through both addresses, a viewer through neither | same | 02 |
| Header missing, unknown, in another case or repeated: public | same | 03 |
| The switch turned on and then off in the file, while the host runs: the next save follows it | same | 04 |
| The access answer: the admin at each address with the switch on, and a viewer, who keeps `readOnlyAccess` | `PublicAddressReadOnlyAcceptanceTests` | CF-03 |
| Every read as the admin, public with the switch on: the files and the memory stay the same | `ReadsThatSaveNothingAcceptanceTests`, the existing check with one more case | 05 |
| `true`, `false`, missing, and a text, a number or `null`, which make the file unusable | `AccessFileTests` | 02 |
| The refusal is logged with `PublicReadOnly`, and no email | `PublicAddressReadOnlyAcceptanceTests` | - |
| With the check off, the switch and the header change nothing | same | - |
| As the admin with `publicReadOnly`: no Admin menu, the longer label, and the page's text | `App.test.tsx` | CF-03 |
| The label for each reason and for an unknown one | `App.test.tsx` | CF-03 |

**By hand:** a local app with test data and the check on, opened as the admin with each address. Look at the label at 1280, 390 and 320 pixels, light and dark. Turn the switch on with a filled form open and save: the message shows and the typed values stay.
