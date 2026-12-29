# Implementation Plan: People and Roles

**Prerequisites:**
- The P79 PRD (#1829) and this spec merged.
- Each stage is one PR off the updated `origin/main`. Stage 2 starts after stage 1 is merged.
- Only test data, on a local port. The check is never turned on in the installed app before F02 is merged.
- No comments in any code, except the XML comments Swagger reads.

### Stage 1: The check (PR 1)

**1. Access file** - Read the access file's content into the people, their roles and the secret, or say what is wrong with it (spec §3, §6).

**2. File on disk** - Keep the last content, read it again when the file changes, and log when it stops or starts being usable (spec §3, §5).

**3. The check** - Refuse every request to the API and Swagger that has no right secret or known person, keep the person on the request, and leave health and the web app's files open through their mark (spec §2, §5).

**4. Setting and wiring** - Add the two settings, off by default, put the check first in the pipeline, refuse to start on wrong settings, and warn once at startup while it is off (spec §3, §5).

**5. Tests from the app's own addresses** - List every address from the running host and prove each refusal on all of them, with the changes of the file while the app runs (spec §7).

**6. Docs and PRD boxes** - Describe the check, its setting and the file in the API baseline, and tick the criteria this stage completes in their own commit.

### Stage 2: The access answer (PR 2)

**7. Endpoint** - Answer who the person is, their role, and whether and why they can't save (spec §5).

**8. Contract and web types** - Regenerate the OpenAPI snapshot and the web types (spec §4).

**9. Docs and PRD boxes** - Add the endpoint to the API baseline, and tick the remaining F01 criteria in their own commit.
