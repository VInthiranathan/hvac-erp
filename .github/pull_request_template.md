<!--
The one layout for HVAC ERP pull requests (see "Pull requests" in CLAUDE.md). Keep every heading;
write "n/a" where a section does not apply. Never put a customer's name, address, host, project id,
key or data here.
-->

## Summary

What changes and why, in a few lines. Name the roadmap item it delivers (`docs/ROADMAP.md` §n).

## Changes

**API / backend**

-

**SPA / frontend**

-

**Docs**

-

## Deployment

- Migrations to apply to the database: none
- New or changed configuration (environment variables, secrets, hosts): none
- Anything else to do by hand after the deploy: none

## Tests

- [ ] `dotnet test HvacErp.sln`, with `POSTGRES_TEST_CONNECTION` when queries or migrations change
- [ ] `dotnet-ef migrations has-pending-model-changes` reports no changes
- [ ] `npx ng test --watch=false`
- [ ] `npm run build`
- [ ] Screens checked in a browser, wide and phone (for UI changes)

Results and anything checked by hand (timings, `EXPLAIN`, screenshots):

## Checklist

- [ ] New table: owner decided (store / tenant / everyone), tenant reference, composite keys, RLS
      policies (`TenancySql`) and coverage test entries
- [ ] New mutating endpoint: role policy, XML docs, API test
- [ ] New list: paging contract, sort whitelist, index for the default order, `hvac-data-table`
- [ ] Stored file: path on the row, `HasX` in the DTO, signed link from an endpoint that loads the
      owning record
- [ ] Pricing change: `QuotePricingService` and `quote-price-estimate.ts` in step, with tests
- [ ] README, `docs/ARCHITECTURE.md` and `docs/ROADMAP.md` updated;
      `node docs/dashboard/build.mjs` run
- [ ] A line under *Unreleased* in `CHANGELOG.md`; Markdown links checked
      (`node .github/scripts/check-links.mjs`)
- [ ] After the merge, if `docs/ROADMAP.md` changed: the "HVAC ERP roadmap dashboard" artifact
      updated from `main` (CLAUDE.md, *Pull requests*)
- [ ] No customer names, hosts, project ids, keys or data in code, commits or this description
