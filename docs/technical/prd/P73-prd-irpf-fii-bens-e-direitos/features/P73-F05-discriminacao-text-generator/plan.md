# Implementation Plan: Discriminação Text Generator

**Prerequisites:**
- P73 PRD update merged (#1578) and this spec merged.
- Two PRs, each on its own branch off `origin/main`; PR 2 starts after PR 1 is merged.
- Each PR regenerates the OpenAPI snapshot and the generated web types. Tests never read the data file.

### Stage 1: FII flag on Tax rows (PR 1, `feat/p73-f05-fii-flag`)

**1. Asset rule** - Add the FII check to the asset entity: country BR and class RealEstate (spec §3).

**2. Workbook rows** - Add the FII flag to each Tax workbook asset row and set it from the asset; regenerate the
contract snapshot and web types.

**3. Acceptance test** - Add the acceptance test class with criterion `-12` through the host.

### Stage 2: Text generator and endpoint (PR 2, `feat/p73-f05-text-generator`)

**4. Text rule** - Add the Domain rule that builds the variation A or C text from its parts, with the base ticker,
upper case without accents, Brazilian number format and CNPJ masks (spec §3), and the variation enum.

**5. Port and response** - Declare the service interface and the response record in the Application layer.

**6. Service** - Implement the service that validates the request, reads the asset and its broker record, calls the
fund position service and the CVM lookup, builds the text and the warnings, and register it in the container.

**7. Endpoint** - Add the read-only endpoint to the Tax workbook controller; regenerate the contract snapshot and web
types.

**8. Acceptance tests and PRD** - Add the acceptance tests for criteria `-01` to `-11` and cross-feature `-01` to
`-03`, and tick the PRD's boxes in their own commit.
