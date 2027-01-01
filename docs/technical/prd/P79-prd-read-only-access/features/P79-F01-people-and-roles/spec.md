# Technical Spec: P79-F01 People and Roles

Complexity: simple. One layer (`Financial.Api`), one new endpoint, one small file outside the data files.

## 1. Technical Overview

**What:** A check at the front of the API. With its setting on, a request reaches the API or Swagger only when it carries the secret of `door-in` and the email of a person in the access file. The person's role is kept on the request for later features. A new endpoint, `GET /api/v1/financial/access`, tells the web app who the person is and whether they may save.

**Why:** F02 (refused saves), F03 (read-only screens) and F04 (read-only public address) all need to know who sent the request. The check is off by default, so the installed app, development and the tests work as today until step 8 of the [remote access plan](../../../../../completed/remote-access-plan.md).

**Included**
- The access file: format, validation, and reading it again when it changes.
- The check, its refusals and their log lines.
- The setting, off by default, with one warning at startup while it is off.
- The access endpoint, the OpenAPI snapshot and the generated web types.

**Excluded, with the feature that takes it**
- Refusing a viewer's saves: F02. Until then a viewer let in by the check can still save, so the check must not be turned on in the installed app before F02.
- Every screen, the page for an account that isn't on the list included: F03.
- The address header and the public switch: F04.
- Creating the real access file, mounting its folder and turning the setting on: step 8 of the plan.

**Provides:** the person on the request (email and role) to F02 and F04; the access answer to F03; the access file, which F04 extends with its switch.

## 2. Architecture Impact

Everything is in `Financial.Api`, in a new `Access` folder. No bounded context, Domain or Application code changes, and nothing in Infrastructure: the file belongs to the host, like its settings.

**How a request reaches the app.** The browser sends only its cookie. oauth2-proxy unlocks it, reads the email and writes it on the request, replacing one sent by the browser. `door-in` then adds the secret, so the browser never sees it. Google is contacted only to sign in. oauth2-proxy and the `door-in` part belong to the remote access plan; this feature builds the app's part.

```mermaid
flowchart LR
    browser["Browser<br/>sends its cookie"] --> proxy["oauth2-proxy<br/>reads the cookie, adds the email"]
    proxy -. "only to sign in" .-> google["Google"]
    proxy --> doorin["door-in<br/>adds the secret"]
    doorin --> check["AccessMiddleware<br/>checks both"]
    check --> asked["What was asked for:<br/>API data or the Swagger page"]
```

Every request takes this path by itself. Opening the Swagger page is one request, and each Execute on it is another: the browser sends it to the API, with the same cookie and the same checks. So Swagger is no way around the check.

**What `AccessMiddleware` decides, with the check on.** It asks these questions in order and stops at the first refusal. With the check off it asks nothing, and everyone goes in as admin.

```mermaid
flowchart TD
    start["Request arrives"] --> open{"1. Is the address open to anyone?<br/>(health, web app files)"}
    open -- Yes --> pass["Answered, with no check"]
    open -- No --> file{"2. Can the access file be used?"}
    file -- No --> r503["503: can't check access"]
    file -- Yes --> secret{"3. Is the secret right?"}
    secret -- No --> r401["401: sign in"]
    secret -- Yes --> email{"4. Is there exactly one email?"}
    email -- No --> r401
    email -- Yes --> list{"5. Is the email on the list?"}
    list -- No --> r403["403: this account can't open the app"]
    list -- Yes --> enter["Goes in, with the person<br/>and role kept on the request"]
```

`AccessFileReader` answers question 2 and gives the secret and the list for questions 3 and 5.

**Closed by default.** Routing runs first, so the check knows the endpoint of the request. It refuses every endpoint that doesn't carry ASP.NET Core's own `AllowAnonymous` mark, so a new address is protected without anyone remembering it. Two endpoints get the mark: health, and the fallback that serves `index.html`. Swagger is mapped as an endpoint (`MapSwaggerUI`, instead of today's `UseSwaggerUI`), so the same rule closes it. A request with no endpoint can only be a file of the web app and goes on.

## 3. Technical Decisions

| Decision | Chosen approach | Alternative considered | Trade-off |
|---|---|---|---|
| Where the check sits | The first middleware of `Program.cs` | ASP.NET Core authentication handlers and policies | The framework's schemes and policies serve many ways of signing in; here one header decides. Less code, and F02 adds its rule in the same place |
| What is open | A mark on the endpoint; everything else is closed | A list of protected paths | A forgotten path in a list would be open. A forgotten mark is closed |
| Setting | `Access:RequirePerson` (default `false`) and `Access:FilePath`, read once at startup. On without a path, a value that isn't true or false, an empty value or an unknown key: the app doesn't start | Reading the setting again while running | Turning the check off always needs a restart, so an edit can't open the app by accident. A wrong setting shows at the deploy, which then goes back to the previous version |
| When the file is read | On each request the reader compares the file's time and size, and reads it only when they changed | A file watcher; `IOptionsMonitor` | Watchers miss changes in folders shared with Docker on Windows. Configuration reload keeps the old values when the file is broken, which would let people in |
| A file that is locked or half written | Refused, and read again on the next request, even if its time and size are the same | Keeping the last good list | The PRD says a broken file refuses everyone |
| Unknown keys, a repeated email, an unknown role | The file counts as broken | Ignoring them | A misspelt key is noticed at once. A version older than F04 refuses a file that already holds F04's switch, so going back that far means removing the switch |
| Secret | At least 32 characters; compared in constant time | Any length | A short secret in the file counts as no secret |
| Answer for a broken file | 503 with its own code, by the user's decision of 2026-12-29 | 401, as with no email | The user sees that the file is the problem, and the "App is failing" alarm sends an email |
| Delivery | Two PRs: the check, then the access endpoint | One PR | One PR would have 10 code files, over the limit of 8 |

**Secret first.** A wrong secret and a missing email get the same answer, so a stranger learns nothing. Only the log tells them apart.

## 4. Component Overview

**Stage 1, the check** (8 code files)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `src/Financial.Api/Access/AccessOptions.cs` | New | Settings | `RequirePerson`, `FilePath`, section name |
| `src/Financial.Api/Access/SignedInPerson.cs` | New | Who sent the request | Email (none while the check is off) and role, `Admin` or `Viewer`; how it is kept on and read from the request |
| `src/Financial.Api/Access/AccessFile.cs` | New | The content of the file | Reads the JSON into a valid list and secret, or says what is wrong; finds a person by email |
| `src/Financial.Api/Access/AccessFileReader.cs` | New | The file on disk | Keeps the last content, notices a change, reads again, logs a change of state |
| `src/Financial.Api/Access/AccessMiddleware.cs` | New | The check | Order of the checks, refusals, their log line, startup warning |
| `src/Financial.Api/Controllers/DiagnosticsController.cs` | Modified | Health | Gets the mark |
| `src/Financial.Api/Program.cs` | Modified | Wiring | Options, reader, the check as first middleware, Swagger mapped as an endpoint, mark on the fallback |
| `src/Financial.Api/Middleware/DomainExceptionMappingMiddleware.cs` | Modified | Error answers | `WriteProblemAsync` becomes internal, and the check writes its refusals with it. For a client that accepts no JSON it sends the status with no body, instead of failing with a 500 |

Also changed: `appsettings.json` (the two settings, off and empty), `LogRedactionTests` (the two new placeholders of §5), `docs/baseline/06-api.md` §Authentication and the settings in `README.md`.

**Stage 2, the access answer** (4 code files)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `src/Financial.Api/DTOs/AccessDTO.cs` | New | The answer | Email, role, whether saving is allowed, reason |
| `src/Financial.Api/Controllers/AccessController.cs` | New | The endpoint | Builds the answer from the person on the request |
| `src/Financial.Api/Access/SignedInPerson.cs` | Modified | Who sent the request | Whether they may save and why not, for this answer and F02; the names of the roles |
| `src/Financial.Api/Access/AccessFile.cs` | Modified | The content of the file | Reads the roles by the same names |

Also changed: the OpenAPI snapshot, the generated `openapi.ts`, `docs/baseline/06-api.md` §Controllers and §Authentication, and step 9 of the remote access plan (what its ADR covers).

No screen changes in either stage.

## 5. API Contracts

### Headers the check reads

| Header | Set by | Rule |
|---|---|---|
| `X-Door-In-Secret` | `door-in` | Exactly one, equal to the secret in the access file |
| `X-Google-Id-Token` | The sign-in | Exactly one value, a good proof from Google (until 2027-01-01: `X-Forwarded-Email`). How it is checked: `docs/baseline/06-api.md` §Authentication |

### Refusals

Each is a ProblemDetails, like the API's other errors, with a `code`.

| Case | Status | `code` | `detail` | Reason in the log |
|---|---|---|---|---|
| No secret, or a wrong one | 401 | `signInRequired` | "Sign in to open this app." | `NoSecret`, `WrongSecret` |
| No proof, several, or a wrong one | 401 | `signInRequired` | "Sign in to open this app." | `NoProof`, `SeveralProofs`, `InvalidProof`, `ExpiredProof`, `ProofForAnotherClient` |
| Google's public keys not read yet | 503 | `accessUnavailable` | "The app can't check your Google sign-in right now. Try again in a minute." | `GoogleKeysUnavailable` |
| Email not on the list | 403 | `accessDenied` | "This account can't open this app." Also has `email`, for F03's page | `NotOnTheList` |
| Access file missing or broken | 503 | `accessUnavailable` | "The app can't check who may open it. Look at the app's log." | `AccessFileUnusable` |

Example of a 403:

```json
{
  "status": 403,
  "detail": "This account can't open this app.",
  "code": "accessDenied",
  "email": "someone@example.com"
}
```

An address that doesn't exist under `/api` is refused in the same way, so the answers don't tell a stranger which addresses exist.

### `GET /api/v1/financial/access`

| Field | Type | Description |
|---|---|---|
| `email` | `string` or null | The person's email as the access file has it; null while the check is off |
| `role` | `string` | `admin` or `viewer` |
| `canSave` | `bool` | True for an admin |
| `readOnlyReason` | `string` or null | `readOnlyAccess` for a viewer, the code F02 uses; null when saving is allowed |

```json
{ "email": "viewer@example.com", "role": "viewer", "canSave": false, "readOnlyReason": "readOnlyAccess" }
```

While the check is off: `{ "email": null, "role": "admin", "canSave": true, "readOnlyReason": null }`, whatever headers the request has.

### Log lines

| When | Level | What it says |
|---|---|---|
| A refusal | Warning | Method, route pattern, status and `{RefusalReason}` |
| The file becomes unusable, or the problem changes | Error | That the file of `Access:FilePath` can't be used, and `{AccessFileProblem}` |
| The file is usable again | Information | That it was read |
| Startup with the check off | Warning, once | That anyone who reaches the port can read and change the data |

`{AccessFileProblem}` is one of `Missing`, `Unreadable`, `NotValidJson`, `UnknownKey`, `NoSecret`, `InvalidPerson`, `RepeatedEmail`, `NoAdmin`. No line holds an email, the secret, the file's content or an exception message.

Traces stay as they are: the API records three safe request headers and the request body, never these headers or the answer.

## 6. Data Model

The access file is JSON, outside the repository, in a folder the app can read and not write. The app never writes it.

```json
{
  "doorInSecret": "<at least 32 random characters>",
  "people": [
    { "email": "admin@example.com", "role": "admin" },
    { "email": "viewer@example.com", "role": "viewer" }
  ]
}
```

| Key | Type | Required | Rule |
|---|---|---|---|
| `doorInSecret` | string | Yes | At least 32 characters |
| `people` | list | Yes | At least one `admin` |
| `people[].email` | string | Yes | Not blank. Spaces around it and letter case don't matter; the same email twice is an error |
| `people[].role` | string | Yes | `admin` or `viewer`; letter case doesn't matter |

No data file changes, and no migration.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. The host tests use a temporary access file with `example.com` emails, and what exists: `ApiTestFactory` (`webRootFiles` for the web app's files), `ApiEndpointTests.ShouldBeProblemAsync` and `RecordingLoggerProvider`.

| Test File | Type | Target |
|---|---|---|
| `src/Tests/Financial.Api.Tests/Access/AccessFileTests.cs` | Unit | Reading and validating the content |
| `src/Tests/Financial.Api.Tests/Access/AccessFileReaderTests.cs` | Integration (a real file) | Changes on disk, log on a change of state |
| `src/Tests/Financial.Api.Tests/Acceptance/PeopleAndRolesAcceptanceTests.cs` | Integration | The check through the real host |
| `src/Tests/Financial.Api.Tests/Acceptance/AccessAnswerAcceptanceTests.cs` | Integration | The endpoint (stage 2) |
| `src/Tests/Financial.Api.Tests/OpenApiContractTests.cs` | Contract | Wire format (stage 2) |

**Every address, taken from the app.** One helper, extracted from `EmptyBodyEndpointsTests` (which then uses it), lists the endpoints from the running host, fills in their route values and gives a request for each. F02 uses it too. Each test starts one host, sends all the requests to it and reports together every address that failed.

**Stage 1**

| Test Function | Description | Criterion |
|---|---|---|
| `EmailOnTheList_InAnyLetterCase_OpensTheApi` | Admin and viewer read an address, with other case and spaces | 01 |
| `EveryAddress_WithNoEmail_Returns401` | Every endpoint without the mark, `/swagger`, `/swagger/index.html` and the document | 02 |
| `EveryAddress_WithAnEmailNotOnTheList_Returns403` | The same addresses | 02 |
| `SeveralProofs_Return401` | Two headers, and one header with a comma | 02 |
| `Health_AndTheWebApp_AnswerWithNoHeaders` | Health, `/`, a client route and a script file | 03 |
| `OnlyHealthAndTheWebAppFallback_AreOpen` | The marked endpoints are exactly these two | 03 |
| `RemovingAndAddingAnEmail_TakesEffectOnTheNextRequest` | The file changes while the host runs | 04 |
| `AnUnusableFile_Returns503EverywhereExceptHealth_AndRecoversWhenCorrected` | Missing file: every address. Broken, no admin and no secret: one address and health. Then corrected | 05 |
| `WithTheCheckOff_EveryoneOpensTheApi_AndTheLogWarnsOnce` | Default settings, and headers that would be refused | 06 |
| `LogsTracesAndMetrics_HoldNoEmailAndNoSecret` | After an accepted request and each refusal | 07 |
| `EveryAddress_WithAnAdminEmailAndNoOrAWrongSecret_Returns401` | The answer is the same as with no email | 09 |
| `Read_AValidFile_GivesThePeopleAndTheSecret` | Content | 01 |
| `Read_AnInvalidFile_SaysWhatIsWrong` | One case per `AccessFileProblem` that comes from the content | 05 |
| `Current_ReadsAgainOnlyWhenTheFileChanged` | Time or size | 04 |
| `Current_ALockedFile_IsUnusable_ThenReadOnceReleased` | Same time and size | 05 |
| `Current_LogsAProblemOnce_AndTheRecovery` | Several requests on a broken file | 05 |
| `Read_TheSecret_NeedsAtLeast32Characters` | Both sides of the limit | 05 |
| `ARefusal_ToAClientThatTakesNoJson_KeepsItsStatus` | A client that accepts only HTML | - |
| `WrongSettings_StopTheStart` | No path, or a value that isn't true or false | - |
| `AMistypedSetting_StopsTheStart_InsteadOfLeavingTheCheckOff` | An empty value and a misspelt key | - |

**Stage 2**

| Test Function | Description | Criterion |
|---|---|---|
| `Admin_CanSave` and `Viewer_CannotSave_WithTheReason` | The whole answer | 01 |
| `WithTheCheckOff_AnswersAdminWithNoEmail` | Headers are ignored | 06 |
| `ChangingARoleInTheFile_ChangesTheNextAnswer` | Admin to viewer | 04 |

Criterion 08 (nothing private in the repository) is checked in the Definition of Done of each PR: the diff holds only `example.com` emails and no secret. The first part of criterion 06, that every existing test passes unchanged, is the full suite.

P79-CF-01 and P79-CF-02 are tested in F02 and F03, which use the role and the answer.

**By hand, stage 1:** a local API with test data on its own port and the check on, with an access file in a temporary folder. Edit the file while it runs, and call it with and without the headers.
