# Technical Spec: P79-F02 Saves Refused by the Server

Complexity: medium. `Financial.Api`, the Infrastructure of both contexts and the two shared projects. No new endpoint, no screen, no data file change.

## 1. Technical Overview

**What:** With the access check on, a viewer can change nothing. Two independent parts do it:

1. **At the door.** Every request of a viewer that isn't a plain read is refused with a 403, before the code of the address runs.
2. **At the data.** Some reads save something as a side effect, such as today's price. For a viewer the read still answers, and the change isn't made, in memory or on disk.

**Why:** Hiding buttons (F03) protects nothing from a direct call to the API. The first part alone isn't enough either: opening some pages records data. After this feature the access check may be turned on in the installed app.

**Included**
- The rule for each address, with one mark for the exceptions.
- One question, "may this work save?", asked in the four places that write the user's data.
- The permission following the work that a request starts and that ends after the answer.

**Excluded, with the feature that takes it**
- Hiding controls, and showing the refusal in the forms: F03.
- The public address switch: F04. It adds a second reason to `SignedInPerson` and touches none of the four places.
- Turning the check on in the installed app: step 8 of the [remote access plan](../../../../../completed/remote-access-plan.md).

**Consumes:** the person on the request (F01). **Provides:** the read-only rule to F03 and F04.

## 2. Architecture Impact

```mermaid
flowchart TD
    request["Request with a known person"] --> may{"May the person save?"}
    may -- "Yes (admin, or the check is off)" --> run["The address runs and saves as today"]
    may -- "No (viewer)" --> reads{"Is it a plain read?<br/>GET or HEAD, or marked as only reading"}
    reads -- No --> refused["403 readOnlyAccess<br/>nothing ran"]
    reads -- Yes --> runs["The address runs"]
    runs --> asks{"It tries to change data"}
    asks --> skipped["The change isn't made.<br/>The figure is still shown"]
```

**Design checks** (`docs/rules/design.md`)

1. *Where it belongs:* who may save is a matter of the host, so the decision is in `Financial.Api`. The four writes are in Infrastructure.
2. *Layers and direction:* `Financial.Shared.Abstractions` declares `ISavePermission`. Both Infrastructure projects and `Financial.Shared.Infrastructure` ask it, and `Financial.Api` answers. No Domain or Application code changes.
3. *What keeps Domain clean:* the interface is used only in Infrastructure and the host. The word "role" never leaves `Financial.Api`.
4. *SOLID:* dependency inversion at `ISavePermission`; open/closed, because a new reason to refuse (F04) changes only the host.

**The four places.** A search for every write to disk in `src/` confirms the PRD: all of the user's data goes through these.

| Data | Place | For work that may not save |
|---|---|---|
| CashFlow file | `CashFlowJsonRepository.ApplyAndSaveAsync` | Returns false without running the change |
| Investment file | `InvestmentJsonRepository.ApplyAndSaveAsync` | The same |
| Exchange rates file | `FxRateJsonStore.SetRateAsync` | Returns without keeping the rate |
| Calendar connection | `CalendarConnectionStore.Save` and `Delete` | Return without touching the file |

"False" already means "nothing changed" to the callers. The only other files written are the CVM download cache, which isn't the user's data, and the logs.

**Reads that save today**, and what a viewer gets:

| Read | What it saves for the admin | For a viewer |
|---|---|---|
| Current price of a holding | The price of the day | The live price |
| Tithe of a month or a year | The month the carry-forward starts, when none is stored | The same figures, with the current month as the start |
| Any figure in another currency | The rate of a past day | The fetched rate |
| Calendar connection status | A renewed Google pass, or that Google withdrew it | The same status |

## 3. Technical Decisions

| Decision | Chosen approach | Alternative considered | Trade-off |
|---|---|---|---|
| Where requests are refused | `AccessMiddleware`, after the person is known | An MVC filter | The middleware runs before the body is read, so the answer is the same for a valid, invalid or missing body. A filter also misses addresses outside MVC |
| Which addresses are refused | All but GET and HEAD, unless marked | A list of addresses that save | A forgotten address in a list would be open. Here it is refused |
| The exceptions | One attribute, `[Saves(true)]` or `[Saves(false)]`, on the action | Two attributes | One thing to look for. `false`: the account transactions search. `true`: the calendar's `connect` and `callback` |
| How the permission reaches the four places | An `AsyncLocal` value that the middleware sets for the request | `IHttpContextAccessor` | The accessor is empty once the answer is sent, so work that a viewer started would then count as work of nobody, which may save. The `AsyncLocal` value follows the work it started |
| Work that no request started | May save | Refused | Loading and the last save at shutdown need it |
| A request with the check on and no known person (health) | May not save | May save | It never saves today. Closed by default costs nothing |
| When a change isn't allowed | It is skipped, with no error | An exception | An error would turn a page into a failure for the viewer. A real save never gets this far, because it is refused at the door |
| Before or after the save queue | Before | At the write to Drive | The queue holds only allowed changes, so an admin's change is written whoever sends the next request |
| Passing the permission | Required by the factories, `FxRateJsonStore` and `CalendarConnectionStore`. An optional last parameter of the two repositories | Required everywhere | The import tools and most tests create the repositories themselves and have no requests. A forgotten argument in a factory would leave a repository open, so the API tests of each stage prove it through the real host |
| Missing registration | The app doesn't start | A default that allows | A mistake in the wiring shows at once |
| Log | A refusal is logged as F01's are, with the reason `ReadOnlyAccess`. A skipped change isn't logged | Logging both | A viewer's page would write a line on each opening, with nothing to do about it |
| Delivery | Two PRs: stage 1, then stages 2 and 3 together | Three PRs, one per stage | The user chose it on 2026-12-29, accepting 14 code files in the second PR, over the limit of 8 |

**A known side effect.** The app keeps exchange rates in memory until it restarts. A rate first fetched for a viewer is used for the admin too, and so isn't stored until the app restarts and fetches it again. The figures are the same and nothing is lost.

**A refusal doesn't depend on the address existing.** An unknown address under `/api`, or a method that an address doesn't have, gets the same 403 for a viewer.

## 4. Component Overview

**Stage 1, refused at the door** (4 code files)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `src/Financial.Api/Access/SavesAttribute.cs` | New | The mark | Whether an address saves, when its method doesn't say so |
| `src/Financial.Api/Access/AccessMiddleware.cs` | Modified | The check | Refuses what a person who may not save asks, with the person's own reason as the code |
| `src/Financial.Api/Controllers/AccountsController.cs` | Modified | Transactions search | Marked as not saving |
| `src/Financial.Api/Controllers/CalendarIntegrationController.cs` | Modified | `connect`, `callback` | Marked as saving |

**Stage 2, the permission and the exchange rates** (7 code files)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `src/Financial.Shared.Abstractions/Persistence/ISavePermission.cs` | New | The question | `CanSave`, for the work that is running now |
| `src/Financial.Api/Access/RequestSavePermission.cs` | New | The answer | Holds the permission of the request and follows the work it starts |
| `src/Financial.Api/Access/AccessMiddleware.cs` | Modified | The check | Sets the permission for each request |
| `src/Financial.Api/Program.cs` | Modified | Wiring | Registers it |
| `src/Financial.Shared.Infrastructure/Persistence/FxRates/FxRateJsonStore.cs` | Modified | Exchange rates | Asks before keeping a rate |
| `src/Financial.Shared.Infrastructure/Repositories/FxRates/FxRateStoreFactory.cs` | Modified | Creation | Passes it on |
| `src/Financial.Shared.Infrastructure/DependencyInjection/FxRateInfrastructureServiceCollectionExtensions.cs` | Modified | Wiring | Passes it on |

**Stage 3, CashFlow, Investments and the calendar connection** (7 code files)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `src/Financial.CashFlow.Infrastructure/Repositories/CashFlowJsonRepository.cs` | Modified | CashFlow data | Asks before running a change |
| `src/Financial.CashFlow.Infrastructure/Repositories/CashFlowRepositoryFactory.cs` | Modified | Creation | Passes it on |
| `src/Financial.CashFlow.Infrastructure/Persistence/CalendarConnectionStore.cs` | Modified | Calendar connection | Asks before saving or deleting |
| `src/Financial.CashFlow.Infrastructure/DependencyInjection/CashFlowInfrastructureServiceCollectionExtensions.cs` | Modified | Wiring | Passes it on |
| `src/Financial.Investment.Infrastructure/Repositories/InvestmentJsonRepository.cs` | Modified | Investment data | Asks before running a change |
| `src/Financial.Investment.Infrastructure/Repositories/InvestmentRepositoryFactory.cs` | Modified | Creation | Passes it on |
| `src/Financial.Investment.Infrastructure/DependencyInjection/InvestmentInfrastructureServiceCollectionExtensions.cs` | Modified | Wiring | Passes it on |

Documents: `docs/baseline/06-api.md` §Authentication in each stage. Its warning that a viewer can still save changes in stage 1 to say what is still missing, and goes away in the second PR.

## 5. API Contracts

No address, request or answer changes, so the OpenAPI snapshot stays as it is. One refusal joins those of F01:

| Case | Status | `code` | `detail` | Reason in the log |
|---|---|---|---|---|
| A viewer asks for anything but a plain read | 403 | `readOnlyAccess` | "This account can only read. Nothing was saved." | `ReadOnlyAccess` |

The body has the shape of F01's refusals, without `email`. The `code` is the `readOnlyReason` of the access answer, taken from the same property, so the two can't disagree. The checks of F01 come first: with no email the answer is still 401.

## 6. Data Model

No change and no migration.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. The host tests extend what F01 left: `AccessTestHost` (which gains the fake calendar, price and dividend services that `ApiTestFactory` already takes, so nothing reaches the internet), `EndpointRequests` and `TemporaryAccessFile`. `Financial.TestUtilities` gains `StubSavePermission`. For exchange rates, `AccessTestHost` can also run the real rate store over a fake rate source.

What exists is extended, not copied:
- The loop of `ShouldRefuseEveryAddressAsync` moves out of `PeopleAndRolesAcceptanceTests` to `AccessRefusals`, which takes the requests to send.
- `EndpointRequests.RequestFor` takes optional values by parameter name, for the reads that need real data.
- `ApiTestFactory` gains one reader for all four data files, and `AccessTestHost` gives access to it.

| Test File | Type | Target |
|---|---|---|
| `src/Tests/Financial.Api.Tests/Acceptance/SavesRefusedAcceptanceTests.cs` | Integration | The refusals (stage 1) |
| `src/Tests/Financial.Api.Tests/Acceptance/ReadsThatSaveNothingAcceptanceTests.cs` | Integration | Data unchanged by a viewer (stages 2 and 3) |
| `src/Tests/Financial.Api.Tests/Access/RequestSavePermissionTests.cs` | Integration (real access file) | Who may save, and the work that goes on after the answer (stage 2) |
| `FxRateJsonStoreTests`, `CashFlowJsonRepositoryTests`, `InvestmentJsonRepositoryTests`, `CalendarConnectionStoreTests` | Unit and Integration | Each of the four places |
| `CashFlowRepositoryFactoryTests`, `InvestmentRepositoryFactoryTests` | Integration | A change still queued |

The tests that create a factory, a store or a service collection get the permission too.

**Stage 1**

| Test Function | Description | Criterion |
|---|---|---|
| `EveryAddressThatIsNotAPlainRead_AsAViewer_Returns403` | The addresses come from the running host, with the calendar's `connect` and `callback` among them. The data files stay the same | 01, 03 |
| `OnlyTheSearchAndTheCalendarConnection_AreMarked` | The marked addresses are exactly these three | 01, 03 |
| `WhatOnlyReads_AsAViewer_Answers` | The search marked as not saving, a GET and a HEAD | 01 |
| `ASave_WithAValidAnInvalidAndNoBody_GetsTheSameRefusal` | An expense | 02 |
| `EveryAddress_AsTheAdmin_IsNotRefused` | No 401 or 403 at any address | 07 |
| `AnExpenseSavedByTheAdmin_WithTheCheckOn_IsStored` | Through the host and the file | 07 |
| `AnAdminMadeViewer_HasTheNextSaveRefused` | The file changes while the host runs | CF-01 |
| `TheAccessAnswerAndTheRefusal_GiveTheSameReason` | The server's part; F03 adds the screens | CF-02 |
| `ARefusedSave_IsLoggedWithNoEmailAndNoContent` | The new reason | - |

**Stage 2**

| Test Function | Description | Criterion |
|---|---|---|
| `CanSave_FollowsTheRequest` | Admin, viewer, check off, health with the check on, and no request | 04 |
| `CanSave_StaysTheSame_ForWorkThatEndsAfterTheRequest` | Started by an admin and by a viewer, with a request of the other in between | 08 |
| `SetRate_WhenSavingIsNotAllowed_KeepsNothing` | Memory and file | 04 |
| `AViewer_GetsAFigureWithARateNotStored_AndTheRateIsNotKept` | Through the host. The admin's next rate is stored without it | 05 |

**Stage 3**

| Test Function | Description | Criterion |
|---|---|---|
| `ApplyAndSave_WhenSavingIsNotAllowed_DoesNotRunTheChange` | Both repositories | 04 |
| `AnAllowedChangeStillQueued_IsSaved_WhenTheNextCallMayNotSave` | Both repositories, with the setup of `Create_WithGoogleDriveProvider_QueuedMutationIsUploadedOnFlush`: queue, a call that may not save, then `FlushAsync` | 06 |
| `SaveAndDelete_WhenSavingIsNotAllowed_LeaveTheFile` | Calendar connection | 04 |
| `EveryRead_AsAViewer_LeavesTheDataUnchanged` | See below | 04 |
| `TheSameReads_AsTheAdmin_ChangeTheData` | Proves that the test above can fail | 04 |
| `AViewer_GetsThePriceAndTheTithe_AndTheAdminsNextSaveHasNeither` | A holding with no price today, and no start month stored | 05 |
| `ACalendarSyncOfTheAdmin_RecordsItsResult_AfterTheAnswerAndAViewersRead` | The fake calendar holds the sync until the viewer has read | 08 |

**`EveryRead_AsAViewer_LeavesTheDataUnchanged`.** It calls every GET of the running host and the search, with values from the test data for the broker, portfolio, asset, account and month, so the addresses really run. An address that doesn't answer with success fails the test, unless it is in the short list of reads of something the test data doesn't have. Then it compares the files, and the data in memory: a save with no change, sent through both repositories and the rate store before and after, must write the same content.

**By hand, stage 3:** a local API with copies of the example data and the check on. As a viewer: open the reads of §2 and try some saves; the files stay the same. As the admin: save, and restart the app to see the change.
