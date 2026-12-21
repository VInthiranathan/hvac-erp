# Try-it demo

[The demo](https://tironiluca.github.io/hvac-erp/demo/) is the SPA built with `ng build
--configuration demo`. That configuration swaps `src/app/demo/demo.ts` (empty in every other build)
for `demo.on.ts`, which signs the visitor in as an administrator, answers every call to the API in
the browser and switches to hash routing so that GitHub Pages can serve any screen. The in-browser
API (`src/app/demo/demo-api.ts`) keeps the real list contract (paging, sorting, search, filters),
adds up the dashboard and the search, prices quotes with the wizard's own estimate and records edits
in the audit log; edits last until the page is reloaded. PDFs, uploads, the ERP, sign-in e-mails and
the calendar's live updates need the server, and say so.

It starts from `frontend/demo/data.json`: the API's own answers over the demo seed
(`seed` + `seed-demo`, invented names only), recorded by a test, with every date moved forward by
whole weeks to the visit. Record it again after a change to the seed or to a DTO:

```bash
# Needs a Postgres the test can create a scratch database in
cd backend && DEMO_DATA_OUT=../frontend/demo/data.json \
  POSTGRES_TEST_CONNECTION="Host=localhost;Username=postgres;Password=postgres" \
  dotnet test tests/HvacErp.Api.Tests --filter "FullyQualifiedName~DemoDataExport"

# Build and serve it locally under the same path as on Pages
cd frontend && npx ng build --configuration demo --base-href /hvac-erp/demo/
```
