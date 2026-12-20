# HVAC ERP

[![CI](https://github.com/tironiluca/hvac-erp/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/tironiluca/hvac-erp/actions/workflows/ci.yml)
[![Security](https://github.com/tironiluca/hvac-erp/actions/workflows/security.yml/badge.svg?branch=main)](https://github.com/tironiluca/hvac-erp/actions/workflows/security.yml)
[![Release](https://img.shields.io/github/v/release/tironiluca/hvac-erp?sort=date&display_name=release)](https://github.com/tironiluca/hvac-erp/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Angular 21](https://img.shields.io/badge/Angular-21-DD0031?logo=angular&logoColor=white)
![Supabase](https://img.shields.io/badge/Supabase-Postgres%20%C2%B7%20Auth%20%C2%B7%20Storage-3ECF8E?logo=supabase&logoColor=white)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg)](CONTRIBUTING.md)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/tironiluca/hvac-erp/badge)](https://scorecard.dev/viewer/?uri=github.com/tironiluca/hvac-erp)

**An open-source management portal for HVAC installers.** It covers clients, quotes priced by a pricing engine,
repairs and yearly revisions, a real-time installation calendar for crews, F-Gas records and generated PDFs.
It runs on a **C# (.NET) API + Angular** stack backed by **Supabase**. One installation serves several
companies (tenants), each with one or more stores, and the database keeps them apart.

The product carries no customer identity: a deployment's company name, colours, logo, PDF footer,
storage bucket and hosts are configuration and data (see [Configuration](#configuration)), never code.

![The installation calendar: crews as rows, days as columns, bookings in morning, afternoon and full-day bands](docs/screenshots/installation-calendar.png)

**[Try the demo](https://tironiluca.github.io/hvac-erp/demo/)**: the whole app in your browser, over
invented data, with nothing to install or sign up for (see [Try-it demo](#try-it-demo)).

**Project site**: [tironiluca.github.io/hvac-erp](https://tironiluca.github.io/hvac-erp/), with the
[API reference](https://tironiluca.github.io/hvac-erp/api/) and the
[roadmap dashboard](https://tironiluca.github.io/hvac-erp/roadmap/).

**Documentation**: [roadmap and status](docs/ROADMAP.md) ([dashboard](docs/dashboard/index.html)) · [architecture and conventions](docs/ARCHITECTURE.md) ·
[contributing](CONTRIBUTING.md) and its [rules](CLAUDE.md) · [security policy](SECURITY.md) ·
[changelog](CHANGELOG.md) · [support](SUPPORT.md)

## Features

- **Quotes with a pricing engine**: outdoor and indoor units from the catalogue, price lists with
  discount ladders, ducted systems, extras, VAT schemes and incentive schemes (tax deductions,
  invoice discounts). A live preview in the browser mirrors the server's calculation, and a quote
  can be printed as a PDF.
- **Repairs and revisions**: a status workflow with history, service items, urgent flags, status
  changes in bulk and work-order PDFs.
- **Real-time installation calendar**: crews × days with morning, afternoon and full-day bands.
  Drag to reschedule; every viewer sees the change live (SignalR) and knows who else is looking.
- **Clients**: global search (`Ctrl+K`), import from a legacy system's CSV, and a full export for a
  data-access request.
- **Lists that scale**: server-side paging, sorting and filters, saved views, a column chooser,
  CSV and Excel exports, bulk actions and a layout for phones.
- **Multi-company by design**: companies and stores, roles per company (Admin, Sales,
  Warehouse), Postgres row-level security as a second line behind the API, and an audit log.
- **White-label and multilingual**: colours, logos, titles and PDF texts are data edited in the
  app. The UI ships in English and Italian.
- **Integrations**: confirmed orders go to a company's main ERP through an outbox, with retries.
  Sign-in and two-step sign-in (TOTP) come from Supabase Auth.
- **Held to a bar**: WCAG 2.1 AA as axe checks it, 750+ backend tests (including Postgres
  integration and a performance budget), a migration safety check and a secret scan in CI.

What is planned next, and the questions still open, are on the [roadmap](docs/ROADMAP.md).

## Screenshots

| | |
|---|---|
| ![Dashboard: quotes awaiting action, this week's installations and open repairs](docs/screenshots/dashboard.png) | ![Quotes list with status chips, saved views, columns and export](docs/screenshots/quotes.png) |
| **Dashboard**: what needs attention today | **Quotes**: filter, sort, save views, export |
| ![Repairs list with two rows ticked and the bulk-actions bar](docs/screenshots/repairs-bulk-actions.png) | ![Settings, Deployment, Lookups: the repair statuses with their colours and order](docs/screenshots/settings-lookups.png) |
| **Repairs**: bulk status changes and exports | **Settings**: the lookups a platform administrator edits |
| ![The dashboard in dark mode](docs/screenshots/dashboard-dark.png) | ![The repairs list on a phone](docs/screenshots/phone-repairs.png) |
| **Dark mode** | **On a phone** |

The screenshots use invented demo data; `frontend/scripts/screenshots.mjs` takes them again.

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org/) 22
and a [Supabase](https://supabase.com/) project for Postgres, Auth and Storage.

```bash
git clone https://github.com/tironiluca/hvac-erp.git && cd hvac-erp

# API: point it at your Supabase project (README → Local development), then
cd backend/src/HvacErp.Api
dotnet run -- migrate      # create the schema
dotnet run -- seed-demo    # optional: a large, interlinked demo dataset
dotnet run                 # http://localhost:5299, Swagger at /swagger

# SPA, in another terminal
cd frontend && npm install && npm start    # http://localhost:4200
```

[Local development](#local-development) has the secrets to set and the first administrator's
sign-in; [Deployment](#deployment) covers Render, Vercel and Supabase.

**Deploy your own**: create a Supabase project first (see [Deployment](#deployment)), then

[![Deploy to Render](https://render.com/images/deploy-to-render-button.svg)](https://render.com/deploy?repo=https://github.com/tironiluca/hvac-erp)
[![Deploy with Vercel](https://vercel.com/button)](https://vercel.com/new/clone?repository-url=https%3A%2F%2Fgithub.com%2Ftironiluca%2Fhvac-erp&root-directory=frontend&project-name=hvac-erp&env=HVAC_API_URL,HVAC_SUPABASE_URL,HVAC_SUPABASE_PUBLISHABLE_KEY&envDescription=The%20API%20base%20URL%20and%20your%20Supabase%20project%27s%20URL%20and%20publishable%20key&envLink=https%3A%2F%2Fgithub.com%2Ftironiluca%2Fhvac-erp%23configuration)

The Render button reads [`render.yaml`](render.yaml) (the API, with its pre-deploy migration); the
Vercel button builds the SPA from `frontend/` and asks for its three `HVAC_*` settings. Each release
also publishes the API image as `ghcr.io/tironiluca/hvac-erp-api:<version>` (and `:latest`), for any
other Docker host.

## Community

- **Questions and ideas**: ask in [Discussions](https://github.com/tironiluca/hvac-erp/discussions); [SUPPORT.md](SUPPORT.md) says where
  everything else goes. Bugs and feature requests go in
  [issues](https://github.com/tironiluca/hvac-erp/issues/new/choose), which offer a form for each.
- **Contributing**: [CONTRIBUTING.md](CONTRIBUTING.md) explains the workflow, and the
  [roadmap](docs/ROADMAP.md) lists what to pick up. Everyone taking part follows the
  [code of conduct](CODE_OF_CONDUCT.md).
- **Security**: report vulnerabilities privately, as [SECURITY.md](SECURITY.md) describes.

## Architecture

```
Angular SPA (Vercel)  ──HTTPS──►  .NET API (Render)  ──────►  Supabase Postgres
        │                                                        │
        └───────────────────HTTPS (Auth + Storage)───────────────┘
```

- **Frontend** (`frontend/`) — Angular 21, standalone components, Angular Material, [Transloco](https://jsverse.gitbook.io/transloco) for i18n (`en` default, `it` available; `HVAC_DEFAULT_LANGUAGE` picks a deployment's default). Talks to the API for business data and directly to Supabase for authentication (sign-in/session).
- **Backend** (`backend/`) — .NET 10, Clean Architecture across 4 projects:
  - `HvacErp.Domain` — entities, enums, no dependencies.
  - `HvacErp.Application` — DTOs, service interfaces, business logic (pricing, quote numbering, workflows).
  - `HvacErp.Infrastructure` — EF Core (Npgsql, snake_case naming) against Postgres, a Supabase Storage client for file uploads, QuestPDF document generators.
  - `HvacErp.Api` — controllers, DI composition root, JWT bearer auth, role policies, SignalR hub, health checks and request logging.
- **Supabase** — Postgres database, Auth, and Storage: a **private** bucket (`documents` by default) for generated PDFs and photo attachments, and a **public** one (`public-assets`) for the logo, favicon and login background.

**Auth** is delegated entirely to Supabase Auth — there's no custom password/JWT issuing code in the API. The Angular app authenticates directly against Supabase and attaches the resulting access token as a Bearer header on API calls; the API validates the Supabase-issued JWT (ES256, verified via Supabase's JWKS discovery endpoint, no shared secret) and keeps an `AppUser` profile row keyed by the Supabase user id. A profile grants nothing: what a person may do comes from their memberships (see *Tenants and stores*).

**Dates** are always stored and handled in UTC. All timestamp columns are Postgres `timestamp with time zone`, and `AppDbContext.ConfigureConventions` (`AppDbContext.cs`) applies a value converter to every `DateTime`/`DateTime?` property so anything written is normalized to `Kind=Utc` — Npgsql otherwise throws or silently misbehaves on mismatched `DateTimeKind`. Use `DateTime.UtcNow` for server-generated timestamps; only convert to local time at the presentation layer. The one deliberate exception is date-only inputs (e.g. an installation day picked from a datepicker): the frontend serializes those via `toLocalDateTimeIso` (`frontend/src/app/core/utils/date.util.ts`) using the picked calendar date's local Y/M/D rather than `Date.prototype.toISOString()`, because a UTC conversion can shift a date-only value to the previous/next day depending on the browser's offset — the EF Core converter then normalizes that naive string to `Kind=Utc` on save without altering the calendar date.

**Branding** is white-label and editable at runtime — there are no compile-time brand constants. There are two looks. The **deployment's** — a single-row `PortalBranding` record: three Material 3 colour seeds, portal title, and logo / favicon / login-background images — is served by `GET /api/branding` (anonymous, so it applies on first paint and on the login page) and edited by a platform administrator under **Settings → Deployment → Portal look** (`/settings/deployment/look`). A **company's own** look (`tenant_brandings`: seeds, title, logo, dark logo, favicon) is edited by its Admin under **Settings → Company → Branding** (`/settings/company/look`, `GET/PUT/DELETE /api/admin/branding`, images through `POST/DELETE /api/admin/branding/assets/{logo|logo-dark|favicon}`; PNG, JPEG, WebP or ICO up to 5 MB, recognised by their bytes). The login page cannot know the company before sign-in, so it always shows the deployment's look; once someone signs in, the app asks `GET /api/branding/current` and switches to their company's look if it has one, and back on sign-out. *Use the standard look* drops a company's look. The Angular app maps the seeds onto the full `--mat-sys-*` Material 3 token set; the company's title and logo (else the deployment's) are rendered into its PDF headers.

**Incentive schemes** — tax incentives, fees, invoice discounts and per-line options (an energy-efficiency deduction, equipment take-back, a 50% invoice discount, an extended warranty for the whole quote) are rows in `incentive_schemes`, not code. Each row picks one of two built-in calculations and stores its parameters, so a rate, threshold or rounding change is a row edit:

| `kind` | Calculation | Parameters |
|---|---|---|
| `QuoteAmount` | One amount per quote, as the salesperson picks on the quote: a fixed € amount or a % of the equipment list total (list unit price × quantity, all units). A newly ticked scheme starts from the row's `percent` when set, else its `default_amount`; the quote stores the mode and value it was priced with. | `add_to_price` (charged, else shown only), `charge_before_vat` (charged on the machines side before the VAT blend, e.g. the extended warranty; else after VAT), `include_in_invoice_discount_basis` |
| `InvoiceDiscount` | Basis = final price − manual discount + flagged quote amounts; × `rate_below_threshold` below `threshold`, else × `rate_above_threshold`; raised to the next `rounding_step` (a full step even on an exact multiple, as legacy did). The customer pays `percent` %. | `requires_vat`, `requires_confirmation` (accepted per quote via `POST /api/quotes/{id}/incentives/{schemeId}/confirmation`) |

`pdf_label` is printed in the quote PDF's pricing summary (the block title, for an invoice discount) and `pdf_invoice_discount_note` inside the invoice-discount block. Check constraints require each kind's parameters. `quote_incentives` / `quote_product_incentives` keep the amounts each quote was priced with, and the wizard's live preview (`quote-price-estimate.ts`) mirrors the same calculations from `GET /api/lookups/incentive-schemes`. There is no admin screen for the schemes yet: edit the rows in SQL.

**Main-ERP integration** — confirming a quote queues its order for the company's main ERP in the same transaction (`erp_order_exports`, an outbox). Each company has its own ERP connection, set by its Admin under **Settings → Company → ERP connection** (`GET/PUT/DELETE /api/admin/erp-connection`): on or off, the order API's address, the header that carries the key (`X-Api-Key` unless set; the key is sent as typed, so for `Authorization` type `Bearer …`) and the API key. The key is write-only: it is encrypted at rest with AES-256-GCM under a key derived from `Secrets:EncryptionKey`, bound to its company, and never sent back — the screen only says whether one is stored. If `Secrets:EncryptionKey` changes, stored keys can no longer be read: the company's orders wait and the screen asks for the key again. The address must be `https` and reach only public addresses: it is checked when saved and again on every connection, after DNS, so a host that later resolves to a private or loopback address is refused; redirects are not followed, no proxy is used and responses are capped at 1 MB. A background worker sends due orders through their company's connection and retries temporary failures with back-off: 1, 2, 4… minutes, capped at an hour, giving up after 8 attempts. Each push first locks its row (`FOR UPDATE SKIP LOCKED`, for the length of the push), so several API instances share the work without sending an order twice, and *Send to ERP* answers 409 while the worker is sending that quote. The order is an ERP-neutral JSON document (`ErpOrder`): customer, installation site, every priced line (units, services, extras, incentive amounts) and the totals, with `externalReference = quote-{id}` so the ERP can deduplicate a retried push. The `Http` connector POSTs it to `{address}/orders` with the API-key header and reads `{ "orderNumber": … }` back. **Test connection** on the same screen (`POST /api/admin/erp-connection/test`, Admin) checks the saved connection, switched on or not, without touching any order: the `Http` connector calls `GET {address}/ping` with the key, which the ERP (or its middleware) answers 2xx when the key is accepted; the screen says whether the ERP answered, refused the key (401/403), has no check at that address (404) or could not be reached, and how long it took. Another ERP is another `IErpConnector`, picked by the connection's provider. While a company's connection is switched off or missing, or the company is suspended, its orders wait in the queue without spending attempts. Once an order is in the ERP, the worker reads back where it stands through the same port: right after the push, then every `Erp:StatusPollMinutes` (default 15; 0 turns it off) for `Erp:StatusPollDays` (default 180), until the order is invoiced or cancelled. States are ERP-neutral (Open, In progress, Fulfilled, Invoiced, Cancelled); the ERP's own wording is kept as a label, and the invoice number is kept once invoiced. The `Http` connector reads `GET {address}/orders/{orderNumber}` → `{ "status": "Open|InProgress|Fulfilled|Invoiced|Cancelled", "statusLabel": …, "invoiceNumber": … }`. Status reads are claimed like pushes, so API instances share them. A failed read is logged as a warning (ids only) and retried at the next interval. A cancellation in the ERP is only shown, it does not change the quote. On the quote page, a confirmed quote shows its ERP status and order number, with *Send to ERP* / *Retry* (`GET/POST /api/quotes/{id}/erp-export`); once sent, it also shows the order's state in the ERP, the invoice number and when they last changed, with *Check ERP status* (`POST /api/quotes/{id}/erp-export/status`, Sales/Admin). Admins review every order under **Settings → Company → ERP exports** (`GET /api/erp-exports`): failed, queued and sent, with the ERP's error, and put failed ones back in the queue in bulk (`POST /api/erp-exports/retry`). While any order failed, the dashboard shows Admins an alert tile; the API also logs each failure as an error (export and quote ids only), which Sentry raises when `Sentry:Dsn` is set. For development and demos, `MockErp:Enabled` serves a **mock ERP** at `/mock-erp` (API key required): point a company's ERP connection at `<api>/mock-erp/api` with `MockErp:ApiKey` as its key. It accepts orders like a real ERP, numbers them `ERP-yyyy-nnnnnn`, and lists them at `/mock-erp?key=…`. `MockErp:FailureRate` makes it fail on purpose to exercise retries. Its orders move through the states with the page's *Advance* / *Cancel* buttons (invoicing assigns `FT-yyyy-nnnnnn`), or on their own with `MockErp:AdvanceMinutes` (one state per interval, checked when the status is read).

**Floor-plan sketches** — the quote, repair and installation forms embed a hand-rolled HTML5-canvas drawing tool (`shared/floor-plan-sketch/`, a `ControlValueAccessor`) replacing the legacy Windows-Ink form. Strokes are stored as resolution-independent **vector JSON** in a `jsonb` column (`FloorPlanSketchJson` on each entity), validated server-side by `FloorPlanSketchValidator`, and rendered into the generated PDFs as SVG via QuestPDF's `.Svg()` element — no image files are stored.

**Real-time installation calendar** — `/installations` is a drag-and-drop scheduling calendar with a **week** view (a crew resource grid: crews as rows, days as columns; the **Morning** and **Afternoon** bands collapse to a single **Full day** row when that crew is booked all day — the day slots are lookup codes, labelled in the UI language) and a **month** view; both support drag-to-reschedule. It live-syncs across every connected user over a **SignalR** hub (`/hubs/installations`) — server→client fan-out of appointment changes, plus a presence roster so each viewer sees who else has the page open. A dead hub degrades to REST-only. Drags are optimistic and guarded by a per-row `ConcurrencyToken`; a racing edit surfaces as a 409 and refetches. Crews come from `Installer.Crew` (a `GET /api/lookups/installers` field); `DevDataSeeder` seeds eight of them.

**Lists and paging** — a list endpoint returns one page at a time: `page` (from 1), `size` (1–100, default 25), `sort` (`field`, `field:asc` or `field:desc`, from the list's own whitelist — anything else is a 400), `search`, and the list's own filters; the answer is `{ items, total, page, size }`, with `total` counting every matching row. Rows without a value in the sorted column come last either way. The lists on it:

| Endpoint | Sort (default first) | Filters | Search |
| --- | --- | --- | --- |
| `GET /api/clients` | `fullName`, `code`, `city`, `source` | `sourceId`, `city` | name, code, phone, mobile |
| `GET /api/quotes` | `createdAt` (newest first), `number`, `client`, `department`, `status`, `finalPrice` | `clientId`, `status`, `department` | number, client name or code |
| `GET /api/repairs` | `insertedAt` (newest first), `type`, `client`, `brand`, `status`, `total` | `clientId`, `status`, `type`, `urgent` | number, client, brand, description |
| `GET /api/installations` | `date` (latest first), `client` | `from`, `to` (inclusive days, `yyyy-MM-dd`), `hasReportPdf` | quote number, client name or code |
| `GET /api/audit-entries` | `at` (newest first), `entity`, `action`, `user` | `entity`, `entityKey`, `action` (`Created`, `Updated`, `Deleted`, `Exported`) | person (contains), record key (exact) |
| `GET /api/admin/installers` | `name`, `crew`, `department` | `active` | name, e-mail, mobile |
| `GET /api/admin/operators` | `name`, `code` | `active` | name, code, e-mail |
| `GET /api/admin/client-sources` | `description` | `active` | description |
| `GET /api/admin/product-types` | `name` | — | name, description |
| `GET /api/admin/service-items` | `name`, `price`, `code` | `active` | name, code, description |
| `GET /api/admin/extra-types` | `sortOrder`, `label`, `code`, `defaultPrice` | `active` | label, code |
| `GET /api/admin/price-lists` | `description` | — | description |

The catalogue is not a list screen but is searched the same way: the quote wizard's outdoor and indoor unit fields are type-ahead pickers that ask `GET /api/lookups/products?category=&search=&limit=` for the first 20 matches (each word of the search must match the brand, the model or the EAN; active units only; `limit` 1–200, default 50, ordered by brand and model), and a saved quote loads just its own units with `?ids=…` (retired ones included).

The installation calendar needs every appointment of the weeks it shows rather than a page: it reads `GET /api/installations/calendar?from=…&to=…` (both required, at most 93 days apart). In the app each list is an `hvac-data-table`: click a header to sort, page 25 / 50 / 100 rows at a time, search as you type, filter above the table (clients: source, and city as a whole name; quotes: status and department; repairs: status, type and priority; installations: from / to day and work order). Where you are is in the address (`/clients?page=2&sort=code:desc&sourceId=3`), so a view can be bookmarked, shared, reloaded and gone back to with the browser's Back button.

**Columns** — on the full table, open *Columns* to show or hide columns and move the visible ones earlier or later; at least one remains visible. *Reset columns* restores the original order and all columns. The URL also keeps a customised layout (`/clients?columns=fullName,code,city`), so the same bookmark restores it. Column changes leave the page, search, filters and server sort alone (even if the sorted column is hidden). The compact phone layout is unchanged.

**Saved views** — open *Saved views* on a shared table, enter a name and choose *Save view*. Select
a name to restore the page, page size, search, filters, sort and column layout together. Remove a
name with its delete button. *Reset view* returns to the list defaults and keeps named views.
Named views, including search text, stay in this browser profile until removed. Avoid saving
sensitive searches on a shared device. The last view is remembered automatically in this tab
for each user, company, store selection and list. A link with query parameters takes precedence.

**Table exports** — choose *Export* → *CSV* or *Excel (.xlsx)* to download every row matching
the current search and filters in the list’s sort order. Both formats use the selected wide
columns, including on phones. The screen stays on its current page. You can cancel while rows
load. Changing the view or leaving the list also cancels the download. If the count changes or
the server returns a repeated row, refresh the list and retry. Each page is read separately, so
edits made during the export can appear in the file. Keep downloaded data on a trusted device.

**Bulk actions** — the clients, quotes, repairs and installations lists have a checkbox before
each row and one in the header for the whole page. Ticked rows stay ticked while you page or
sort (up to 500) and are cleared when the search or a filter changes. A bar above the table shows
how many are ticked and offers *Export selected* (CSV or Excel of those rows, in the chosen
columns, written in the browser), *Clear selection*, and the list's own actions. On repairs, Sales
and Admin can *Change status*: every ticked repair moves to the chosen status in one request
(`POST /api/repairs/status` with `{ "ids": […], "status": "InProgress" }`), each that changes gets
an entry in its status history, and those already in that status are counted as unchanged. It is
all or nothing: if any repair is gone or belongs to a store you cannot see, or the status is
unknown or retired, nothing changes.

**Lists on phones** — below 720 px wide, the clients, quotes, repairs, installations, stores and members lists swap their columns for two: a summary (the name in bold, then code, number, date or role in small type) and a trailing cell (status and amount, or the client's number as a tap-to-call link). The table then fits the screen instead of scrolling sideways; wider screens keep the full columns (`core/layout/compact-layout.ts`).

**Accessibility** — the screens meet WCAG 2.1 AA as axe-core checks it (`frontend/scripts/a11y-audit.mjs`: the dashboard, the four lists, the quote, repair and installation forms, the calendar's week and month views, the search and client dialogs, the settings screens, the security page and the sign-in pages, in light and dark and on a phone; no violations). The shell has a *Skip to content* link as the first Tab stop, one banner (the toolbar), one labelled navigation and one `main`; the menu is a labelled dialog on phones. Every icon-only control is named (a tooltip is not a name), every spinner says *Loading*, the floor-plan colours are named and announce which is selected, and form pages step headings one level at a time. Contrast comes from the Material 3 roles; the calendar's days of other months are muted by colour, not by fading the cell. `npm run check:a11y` holds the template part in CI; run the audit after a layout change.

**Tenants and stores** — a **tenant** is a company using the product; a **store** is one of its branches. A user works in a tenant because an administrator made them a **member** of it, with a role (`Admin` / `Sales` / `Warehouse`) and either every store or a list of stores. A person can belong to several tenants, with a different role in each. Someone who signs in without a membership gets a profile and nothing else — the app shows them a "no access yet" page.

- Quotes, repairs, installations, F-Gas records and ERP exports live in **one store**; quote numbers run per store and are claimed under a per-store lock so simultaneous quotes never collide. Clients, the catalogue, incentive schemes and PDF templates belong to the **tenant** and are shared by its stores. The structural lookups (statuses, VAT options, day slots, departments) and the deployment's look are shared by every tenant; a tenant can have its own look and has its own ERP connection.
- The SPA sends the tenant and store being worked in as `X-Tenant-Id` / `X-Store-Id` (remembered per browser; a switcher appears in the toolbar when there is more than one to choose from). Both are optional — without them a user works in their first tenant, across every store they may use — and the API checks them against the memberships on every request. With several stores open and none selected, lists show all of them and creating a quote or repair asks for a store.
- Isolation does not depend on any one layer: the database context filters every query and stamps every new row; composite foreign keys make a reference to another tenant's row impossible; and row-level security applies the same rules to the Supabase Data API. See [ARCHITECTURE.md](docs/ARCHITECTURE.md#tenancy).
- A **platform administrator** creates tenants and edits what every tenant shares (the deployment's look and the structural lookups). That role opens no tenant's data: it takes a membership like anyone else's.
- **Settings follow the hierarchy**: one **Settings** entry in the side menu (for Admins and platform administrators) opens a drill-down from the **deployment** (portal look, companies, lookups — platform administrators) to the current **company** (details, branding, PDF templates, members, reference lists, catalogue, ERP connection and exports, audit log — its Admins) to each of its **stores** (`/settings/company/stores/{id}`: details, who works there, and the company settings it uses, since a store has no overrides yet). A breadcrumb trail shows the level; the overview at `/settings` shows every level the user may open. The addresses from before the tree (`/settings/branding`, `/settings/members`, …) redirect to their new place.
- A tenant's Admin manages its company data (name, legal name, VAT number), stores and members through `/api/admin/company`, `/api/admin/stores` and `/api/admin/members`: a company's name is required and unique across companies, and only a platform administrator suspends a company. A member is added by e-mail with a role and stores, and someone who has no account yet is invited through Supabase Auth and chooses a password from the link in the e-mail, on the SPA's **set-password** page; **Forgot password?** on the login page e-mails a recovery link to the same page. That page shows its form only when this browser tab was signed in by such a link: a refused or expired link leaves any earlier session in place, and that is not the account the link was for. Ops: the SPA's `/auth/set-password` (e.g. `https://<your-spa-host>/auth/set-password`) must be in Supabase Auth's **Redirect URLs**, or Supabase sends people to the Site URL instead. A tenant always keeps one active store and one Admin. A platform administrator creates a tenant through `/api/platform/tenants` — its first store, the defaults its quotes need and its first Admin in one go — and can suspend or resume one. An Admin does this under **Settings → Company** (company details, stores, members), and a platform administrator under **Settings → Deployment → Companies** — which, with the rest of the deployment level, they can open even when they are not a member of any company (they land there instead of on the no-access page). An existing single-company database becomes tenant 1 / store 1 when the `MultiTenancy` migration runs, with every user's role carried over and every Admin made a platform administrator. On a fresh database, set `Bootstrap:AdminEmail`: the first sign-in with that e-mail becomes platform administrator and Admin of the first tenant.
- **Two-step sign-in (TOTP)**, optional: anyone can set up an authenticator app under **Security** in the user menu (`/account/security`, Supabase Auth MFA). From then on the password alone opens nothing: the API answers a password-only session (`aal1`) with 403 `{ "mfa": "verify" }` on every endpoint except the anonymous ones, and the SPA asks for the 6-digit code at `/auth/mfa` before going on. With `Auth:RequireMfaForAdmins`, tenant Admins and platform administrators must set one up (`{ "mfa": "enrol" }`, the same page walks them through it). The API reads who has a factor from Supabase's `auth.mfa_factors` table in the same database (the default `postgres` role can); a database without the `auth` schema has no factors. Ops: **TOTP** must be enabled under Supabase Auth → Multi-Factor (it is by default).

**Global search** — the toolbar's search button, `Ctrl+K` (`⌘K` on a Mac) or `/` outside a field opens one box over clients (name, code, phone, mobile, tax code), quotes (by number: `12`, `12/1` or `12/1.2`) and repairs and revisions (by number or words of the description), up to five of each, within the company and the stores the person works in (`GET /api/search?q=&limit=`, any signed-in role). The arrow keys move through the results, Enter opens one: a quote or a repair on its page, a client in the client list narrowed to its code; *Show all in the list* opens that list searched with the same words. Text needs two characters; a single digit still finds a quote or repair by number. Matching is a case-insensitive substring, served by `pg_trgm` trigram indexes on `lower(column)` (migration `GlobalSearchIndexes`, which enables the extension, in the `extensions` schema where there is one, as on Supabase).

**Reference lists** — a company's Admin keeps its **installers** (name, crew, department, mobile, e-mail), **operators** (code, name, extension, e-mail) and **client sources** under **Settings → Company → Reference lists** (`/api/admin/installers`, `/api/admin/operators`, `/api/admin/client-sources`: paged `GET`, `POST`, `PUT /{id}`, `DELETE /{id}`, all `AdminOnly`). Names, operator codes and source descriptions are unique within the company, ignoring case. An entry a record names — an installer on a repair visit, an installation or a member; an operator on a quote; a source on a client — cannot be deleted (409, with the count): switch **Active** off instead. A retired entry stays on those records and in `GET /api/lookups/*` (with `active` false), but the pickers (quote, repair, installation and client forms, the member dialog, the calendar's installer filter) offer only active entries plus the one a record already names, and the calendar shows no row for a crew of retired installers. The API holds the same line whoever calls it: creating or editing a client, quote, installation, repair visit or member with a retired entry it did not already name is refused (400); one it already names may stay. Deleting an operator checks every store's quotes, so it needs every store in view. Every change is in the audit log.

**Catalogue** — under **Settings → Company → Catalogue** the Admin keeps the company's **product types**, **service items** (name, price, product type), **extra types** (code, label, default price, order, priced per quantity, excluded from VAT) and **price lists** (VAT, markup, initial discount, transport / waste-disposal / deposit fees, whether it covers products with an external code, and the discount ladder: up to 10 steps of 0–100%, applied in order) (`/api/admin/product-types`, `/service-items`, `/extra-types`, `/price-lists`: paged `GET`, `POST`, `PUT /{id}`, `DELETE /{id}`, all `AdminOnly`). Names, labels and descriptions are unique within the company, ignoring case. An extra type's code (capitals, digits and `_`) is fixed once added. Service items and extra types are retired like the reference lists: one a quote or repair names cannot be deleted (409), and `GET /api/lookups/service-items` and `/extra-types` return retired entries with `active` false — the quote and repair forms offer them only where a record already has them, and saving a quote or repair with one it did not already have is refused (400). A service item with a `code` is read by the quote pricing (`BASE_SYSTEM_n`, `DUCTED_*`): its name and price can change, but it can be neither retired nor deleted (400). Product types and price lists have no active flag: one a service item or product names cannot be deleted (409). Products themselves are not edited here yet ([roadmap §12](docs/ROADMAP.md#12-administration--users-catalogue-and-reference-data-in-app)). Every change is in the audit log.

**Structural lookups** — the six lists every company shares and the code branches on (repair statuses, quote statuses, VAT options, day slots, quote departments, duct system types) are edited by a platform administrator under **Settings → Deployment → Lookups** (`/settings/deployment/lookups?kind=…`; `GET /api/platform/lookups` lists the kinds, `GET /api/platform/lookups/{kind}` every row, `PUT /api/platform/lookups/{kind}/{code}` edits one). A row's code never changes: records and the application name rows by code, and screens show each code through its translation, so the **label** is what PDFs and the ERP export print, the **order** sorts pickers, the repairs and quotes lists' status sort and the dashboard's slots, and the **colour** (`#RRGGBB`) and description are kept with the row (served by `GET /api/lookups/*`; the screens colour status chips by code). A row can be retired (**Offered** off) except the codes the application relies on (`StructuralLookupService.RequiredCodes`, e.g. repair status `New`, VAT `Standard22`, slot `Morning`), 400 otherwise. A retired row stays in `GET /api/lookups/*` with `active` false and on the records that use it: the quote, repair and installation forms offer it only to those records, the repairs list's bulk status menu not at all, and the API refuses it as a newly chosen VAT option, quote department, repair status or day slot (400). Screens read the lookups each time they open, so an edit shows from the next one. The lookups are not in a company's audit log.

**Audit log** — every change a person makes to a company's access (stores, members, their stores), settings (company details, look, PDF templates, ERP connection), catalogue (products, price lists and discount tiers, services, extras, incentive schemes, product types, installers, operators, client sources) and clients is recorded in `audit_entries`, and so is every deleted quote, repair, installation or F-Gas record (their own status history covers the rest). An entry keeps when, who (e-mail, else the user id), the kind of record and its key, *Created* / *Updated* / *Deleted*, and the changed properties with their old and new values (a deleted record keeps its last values; text is cut at 500 characters). The ERP API key and document columns are recorded only as changed, never their value. Entries are written in the same transaction as the change, so a change never commits without its entry; seeding, migrations and background workers record nothing. A company's Admin reads its log under **Settings → Company → Audit log** (`GET /api/audit-entries`, `AdminOnly`), newest first, filtered by kind of record, action and key and searched by person or key. Nobody can change or delete an entry through the API or Supabase's Data API (RLS lets the company's Admin read, nothing else).

**Client data export** — for a data-access request, a company's Admin exports everything held about a client from the client dialog (*Export data*, `GET /api/clients/{id}/export`, `AdminOnly`): the registry entry and every quote (with its lines, status history and attachment names), order sent to the ERP (with the payload as sent), repair, installation and F-Gas record naming them, as one JSON file. Documents are listed by name; no link is included. Store-owned records are filtered to the caller's stores, so the export is refused (400, with the reason) while some of the company's stores are outside the Admin's own; the SPA asks for it without the selected store. Each export is logged as an *Exported* entry. Anonymising a client on an erasure request is not built yet (roadmap §11 and §22).

**Authorization** — every endpoint except the caller's own profile (`GET /api/me`), the look to show once signed in (`GET /api/branding/current`) and the anonymous ones (branding for the login page, health checks) requires a membership in the tenant of the request. Reads of business data are open to any member. Creating, editing and deleting clients, quotes, repairs, installations and F-Gas records requires `SalesOrAdmin`. PDF templates, the company's look, its ERP connection and deleting a client require `AdminOnly`; the deployment's look and the structural lookups require a platform administrator (see `Api/Authorization/Policies.cs`). Confirming a quote is checked again in the Application layer. A quote cannot be deleted while it has a scheduled installation or once its order is in the ERP. The same matrix is enforced in the database by **Postgres row-level security**, so the Supabase Data API cannot bypass it: `anon` gets no access, and an `authenticated` identity gets exactly what its memberships give — nothing, without one. The ERP connections (`tenant_erp_connections`) are server-only: no grant at all, whatever the membership. The API connects as the table owner and is unaffected.

**Documents** — generated PDFs (quotes, repair and installation work orders) and the photos or PDFs attached to a quote (20 MB max) are private files. The database keeps each one's path in the documents bucket, not a URL; when someone opens a document, the API checks they can read the record it belongs to and issues a signed link that works for ten minutes (`GET /api/quotes/{id}/pdf-url`, `…/attachments/{attachmentId}/url`, and the same for repairs and installations). A link copied elsewhere stops working; nothing is reachable by guessing an address. What an uploaded file is comes from its first bytes, not from the content type the browser sends — anything but a photo or a PDF is refused. Deleting an attachment, or the quote, repair or installation a file belongs to, deletes the file. The branding images are the exception: the deployment's are shown on the login page before anyone signs in, and a company's are as public as its logo on a quote, so they live in the public bucket (a company's under `branding/tenants/{id}/`).

**Observability** — `GET /health/live` (process up; use it as the Render health-check path) and `GET /health` (database + Storage readiness, 503 when either is down), both anonymous. Each request gets an `X-Correlation-Id` (taken from the SPA's header or minted). It is echoed on the response, stamped on every log line via a logging scope, and returned as `correlationId` in error responses. Outside Development, logs are one JSON object per line. Errors go to Sentry on both the API and the SPA when a DSN is configured; nothing is sent otherwise, and no PII is included. With `OTEL_EXPORTER_OTLP_ENDPOINT` set, the API also sends OpenTelemetry **traces** (incoming requests except `/health`, outgoing HTTP, SQL statements without their values; query strings redacted) and **metrics** (requests, outgoing HTTP, .NET runtime, and its own: `hvac.jobs.runs` / `hvac.jobs.duration` by `job` and `outcome`, `hvac.erp.outbox.pending`, `hvac.erp.outbox.failed`, `hvac.erp.outbox.oldest_pending_age` in seconds, across every company) to any OTLP collector. Suggested alerts: `hvac.erp.outbox.failed` above 0; `hvac.erp.outbox.oldest_pending_age` above an hour while a connection is on; `hvac.jobs.runs{outcome="failure"}` rising for 15 minutes. The outbox is only queried while a collector reads it.

**Module switches** — a deployment whose companies do not use a part of the product switches it off with `Modules:Disabled` (e.g. `Erp,FGas`); the core — clients, quotes, repairs, installations — is always on. The switchable modules today are **`Erp`** (the ERP connection and exports screens, the ERP panel on a confirmed quote, the outbox worker and the dashboard's failed-orders tile; confirming a quote queues no order while it is off) and **`FGas`** (the F-Gas records on quotes and repairs, and the F-Gas entry of the navigation). A switched-off module's endpoints answer 404 with `"module": "<name>"` in the problem body, after sign-in and the role check (`RequiresModuleAttribute`, `ModuleSwitchFilter`); `GET /api/me` lists the modules that are on (`modules`), and the SPA hides the navigation entries, settings screens and form sections of the others and sends old links to the dashboard. Orders already queued wait while `Erp` is off and are sent when it comes back. The switch is per deployment; per company comes with plans (roadmap §6). The warehouse and field app will be switchable when they are built.

**Scale-out** — the calendar's SignalR fan-out and presence roster are in-process by default, which is exact for the single Render instance. Setting `Redis:ConnectionString` switches on the SignalR Redis backplane plus a Redis presence store, with heartbeats and crash expiry. Do this before running more than one API instance. The ERP worker needs nothing extra: it already claims each order with a row lock.

## Repository layout

```
backend/                         .NET 10 solution (HvacErp.sln)
  src/HvacErp.Api
  src/HvacErp.Application
  src/HvacErp.Domain
  src/HvacErp.Infrastructure
  tests/HvacErp.Application.Tests   xUnit: pricing, numbering, workflows, validators, tenant isolation, Postgres integration
  tests/HvacErp.Api.Tests           xUnit + WebApplicationFactory: role matrix, tenancy over HTTP, health, presence, doc coverage
  dotnet-tools.json              pins dotnet-ef (run `dotnet tool restore`)
frontend/                        Angular 21 app (see frontend/README.md)
.github/workflows/ci.yml         CI: build, tests, migration drift, Docker image, Angular build + tests, docs checks
.github/workflows/security.yml   NuGet / npm advisories and a gitleaks secret scan (also weekly)
.github/workflows/release.yml    after CI on main: the newest dated CHANGELOG section becomes a GitHub release
.github/workflows/codeql.yml     CodeQL static analysis of the C#, the TypeScript and the workflows (also weekly)
.github/workflows/labeler.yml    path labels on pull requests (rules in .github/labeler.yml)
.github/workflows/welcome.yml    a welcome comment on someone's first issue or pull request
.github/workflows/pr-intake.yml  records which pull request fired, for labeler.yml and welcome.yml (no permissions)
.github/workflows/pages.yml      the project site on GitHub Pages: docs/site/, the roadmap dashboard, the API reference, the demo
.github/workflows/scorecard.yml  OpenSSF Scorecard (the README badge; also weekly)
.github/pull_request_template.md the layout of every pull request (see CLAUDE.md, Pull requests)
.github/scripts/check-links.mjs  CI: every relative link and #anchor in the Markdown files resolves
docs/dashboard/                  roadmap dashboard, generated from docs/ROADMAP.md (build.mjs)
.github/ISSUE_TEMPLATE/          the bug report and feature request forms
.github/dependabot.yml           weekly, grouped dependency updates (NuGet, npm, GitHub Actions)
docs/site/                       the project site's landing page (published by pages.yml)
render.yaml                      Render Blueprint for the API (the README's Deploy to Render button)
docs/screenshots/                the README's screenshots, from invented data (frontend/scripts/screenshots.mjs)
CONTRIBUTING.md, SECURITY.md, CHANGELOG.md  workflow, vulnerability reporting, what changed
CODE_OF_CONDUCT.md, SUPPORT.md   how we treat each other, where to ask
frontend/scripts/write-env.mjs   writes the SPA's deployment settings from HVAC_* env vars at build time
frontend/src/app/demo/           the try-it demo's in-browser API (the `demo` build only); its data in frontend/demo/
```

## Local development

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 20+ and npm
- A Supabase project (Postgres + Auth + Storage) — see [Configuration](#configuration) below

### Backend

```bash
cd backend/src/HvacErp.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=...;Database=...;Username=...;Password=..."
dotnet user-secrets set "Supabase:Url" "https://<project-ref>.supabase.co"
dotnet user-secrets set "Supabase:ServiceRoleKey" "<service-role-key>"
dotnet user-secrets set "Secrets:EncryptionKey" "<32+ random characters>"   # optional: to save ERP API keys
dotnet run
```

The API listens on `http://localhost:5299` (Swagger UI at `/swagger` in Development). To seed lookup data needed to exercise the UI (installers — eight crews — operators, product types, price lists, sample products), run:

```bash
dotnet run -- seed
```

For a large, interlinked demo dataset to exercise the UI at volume — ~130 clients, an expanded product catalogue, ~220 quotes across every status (with line items, extras, ducted systems and status history), ~160 repairs/revisions across all states, a dense installation calendar (whole-crew assignments plus a packed band of ~400 appointments spanning ±6 weeks around today, to fill the week/month views), and F-Gas records — run:

```bash
dotnet run -- seed-demo
```

`seed-demo --scale N` (1–20) multiplies clients, quotes, repairs, F-Gas records and the catalogue (numbered copies of each model) for a load test; `--scale 10` is the dataset of the performance budget below.

Both write to one tenant and its first store: the first tenant (the one the migrations create) unless `--tenant <id>` names another, e.g. `dotnet run -- seed --tenant 2` to give a new tenant its catalogue. Both are idempotent — safe to re-run against a partially-seeded database. `seed-demo` runs the lookup seed first, then skips itself if it has already run (every generated client's code is `DEMO####`; remove them with `DELETE FROM clients WHERE code LIKE 'DEMO%'`, dropping the referencing `scheduled_installations` rows first).

### Importing from a previous system

A new deployment usually starts from another system's clients and catalogue. Export them as CSV (`;`, `,` or tab separated, UTF-8, header row first) and run, from `backend/src/HvacErp.Api`:

```bash
dotnet run -- import price-lists lists.csv products units.csv clients clients.csv            # dry run
dotnet run -- import price-lists lists.csv products units.csv clients clients.csv --apply    # write
```

| Kind | Matched on | Columns |
| --- | --- | --- |
| `clients` | `code` | `full_name` (required for a new client), `address`, `city`, `phone`, `mobile`, `email`, `tax_code`, `shipping_address`, `shipping_city`, `source` (a client source, created if new), `referred_by` (another client's code, in the file or already stored) |
| `price-lists` | `description` | `vat`, `markup`, `initial_discount`, `transport_fee`, `waste_disposal_fee`, `deposit_fee`, `covers_external_code`, `discount_tiers` (e.g. `10\|5` or `10+5`; replaces the list's tiers) |
| `products` | `price_list` + `brand` + `model` | `price` (required for a new unit), `category` (`Outdoor` / `Indoor`), `accessories`, `cooling_class`, `heating_class`, `cover_code`, `color`, `dimensions`, `ean`, `extra_price`, `filters`, `ref_warranty`, `stock`, `stock_notes`, `location`, `max_btu`, `max_liters`, `power`, `hydronic_price`, `is_hydronic`, `price_not_prepared`, `price_prepared`, `noise_level`, `refrigerant_gas`, `wifi`, `active` |

- **Repeatable.** A row whose key exists updates it, a new key adds one, matched case-insensitively; running the same files again reports every row *unchanged*. An empty cell keeps what is stored: the importer adds and updates, it never erases or deletes.
- **All or nothing.** Without `--apply` it only reports what it would add, update and reject, line by line. With `--apply` it writes every file in one transaction, and only when no row in any file is rejected (unknown price list or referral, duplicate key, text longer than the column, a number it cannot read…). Exit code 0 when clean, 1 with rejections, 2 for a usage error.
- **Formats.** Headers ignore case, spaces, `_` and `-` (`Full Name` = `full_name`); unknown columns are listed and ignored. Numbers take either decimal separator (`1234.50`, `1.234,50`, `1,234.50`, `€ 99`); yes/no columns take `true/false`, `yes/no`, `si/no`, `1/0` or `x`.
- **Order matters.** Files run in the order given and see each other's rows, so put `price-lists` before the `products` that name them.
- **Tenant.** Rows go to the first tenant unless `--tenant <id>` names another, as for `seed`. The import is not recorded in the audit log (a command-line run has no signed-in user); keep its report.

Open quotes and repairs are not imported yet ([roadmap §20](docs/ROADMAP.md#20-platform-and-quality)).

### Frontend

```bash
cd frontend
npm install
ng serve
```

Serves on `http://localhost:4200` using `frontend/src/environments/environment.development.ts`, which points `apiUrl` at the local API and already holds the shared dev Supabase project's URL and publishable (anon) key. That key is public by design, so it is only safe once row-level security is on: apply the `EnableRowLevelSecurity` migration to every database the key can reach.

## Configuration

| Setting | Where | Purpose |
|---|---|---|
| `ConnectionStrings:Postgres` | .NET user-secrets locally / env var in deployment | Supabase Postgres connection string (use the **session pooler** host, e.g. `aws-1-<region>.pooler.supabase.com:5432` — the direct `db.*.supabase.co` host is IPv6-only) |
| `Supabase:Url` | .NET user-secrets / env var | Supabase project URL, e.g. `https://<project-ref>.supabase.co` — also used to derive the JWT issuer/JWKS endpoint for auth |
| `Supabase:ServiceRoleKey` | .NET user-secrets / env var | Service-role key, used server-side only to call Supabase Storage's REST API |
| `Supabase:StorageBucket` | `appsettings.json` | **Private** bucket for generated PDFs and attachments (default `documents`; override per deployment with `Supabase__StorageBucket`) |
| `Supabase:PublicBucket` | `appsettings.json` | **Public** bucket for branding assets — logo, favicon, login background (default `public-assets`; override with `Supabase__PublicBucket`) |
| `Cors:AllowedOrigins` | `appsettings.json` / env var | Origins allowed to call the API (the deployed frontend URL in production) |
| `Bootstrap:AdminEmail` | env var (`Bootstrap__AdminEmail`) | Optional. The e-mail that becomes platform administrator and Admin of the first tenant on its first sign-in. Honoured only while no platform administrator exists, so it is inert on a database migrated from a single-company deployment (its Admins were carried over) and after first use. Keep Supabase sign-ups off so nobody else can register that address |
| `Sentry:Dsn` | env var (`Sentry__Dsn`) | Optional. Enables API error reporting to Sentry; empty = off |
| `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_HEADERS`, `OTEL_EXPORTER_OTLP_PROTOCOL`, `OTEL_SERVICE_NAME` | env vars | Optional. The standard OpenTelemetry variables: the collector's address (unset = telemetry off), its auth header (e.g. `Authorization=Basic …`, a secret), `grpc` (default) or `http/protobuf`, and the service name (default `hvac-erp-api`) |
| `Telemetry:TraceSampleRatio` | env var (`Telemetry__TraceSampleRatio`) | Optional, 0–1, default 1: share of traces kept when the caller did not decide. Metrics are not sampled |
| `Auth:RequireMfaForAdmins` | `appsettings.json` / env var (`Auth__RequireMfaForAdmins`) | Optional, default `false`. When `true`, tenant Admins and platform administrators must sign in with an authenticator code (TOTP); without one set up they are asked to enrol before anything else works. Others may enrol by choice either way |
| `Auth:AccessCacheSeconds` | `appsettings.json` / env var (`Auth__AccessCacheSeconds`) | Optional, default 5, 0–60. How long a user's resolved access (tenant, role, stores) is reused before the memberships are read again; 0 turns the cache off. A change made through one API instance applies there at once; with several instances, the others see it within this many seconds |
| `Secrets:EncryptionKey` | .NET user-secrets / env var (`Secrets__EncryptionKey`) | The server's key for secrets stored in the database (the companies' ERP API keys): a random string of at least 32 characters, e.g. `openssl rand -base64 32`. Unset, no API key can be saved (the ERP connection screen says so). Changing it makes the stored keys unreadable: each company's Admin enters theirs again. Keep it out of the database and its backups |
| `Erp:AllowInsecureHttp`, `Erp:AllowPrivateNetworks` | `appsettings.Development.json` / env vars (`Erp__…`) | Development only (default off): accept `http://` ERP addresses, and addresses on loopback or private networks — the mock ERP on `localhost`. Never in deployment: a company could point the server at its own network |
| `Erp:StatusPollMinutes`, `Erp:StatusPollDays` | env vars (`Erp__…`) | How often a sent order's state and invoice number are read back from the ERP (default 15 minutes; 0 = never), and for how many days after sending (default 180) |
| `MockErp:Enabled`, `MockErp:ApiKey`, `MockErp:FailureRate`, `MockErp:AdvanceMinutes`, `MockErp:AllowInProduction` | env vars (`MockErp__…`) | Optional mock ERP at `/mock-erp` for development and demos; point a company's ERP connection at `<api>/mock-erp/api` with the same key (locally, `http://localhost:5299/mock-erp/api` also needs `Erp:AllowInsecureHttp` and `Erp:AllowPrivateNetworks`). `AdvanceMinutes` moves its orders one state on per interval (0 = only by its buttons). In the Production environment the mock answers 404 unless `AllowInProduction` is also `true` — set it only for an end-to-end check, then remove it |
| `Modules:Disabled` | env var (`Modules__Disabled`) | Optional. Modules this deployment does not use, comma-separated: `Erp`, `FGas` (any case). Empty = every module on. An unknown name stops the API at start. See *Module switches* |
| `Edge:ForwardedHops` | env var (`Edge__ForwardedHops`) | Number of proxies in front of the API that append to `X-Forwarded-For` — `1` on Render. Set, the client address and scheme come from those headers (the last *n* hops only, so a client cannot spoof its address), anonymous requests are rate limited per address, and HSTS reaches `https` requests. `0` means clients connect directly. Unset, the headers are ignored, anonymous requests are not limited (they would all share the proxy's address) and a startup warning says so |
| `Edge:RateLimit:Enabled`, `Edge:RateLimit:PerUserPerMinute`, `Edge:RateLimit:AnonymousPerIpPerMinute`, `Edge:Hsts` | env vars (`Edge__…`) | Optional. Requests per one-minute window: 600 per signed-in user (all their tabs and devices), 120 per address without a sign-in; past it the API answers 429 with `Retry-After`. `/health` is never limited. `Hsts` (default on) sends `Strict-Transport-Security` (180 days, no subdomains) outside Development |
| `Redis:ConnectionString` | env var (`Redis__ConnectionString`) | Optional. Enables the SignalR Redis backplane + shared presence; required before scaling the API beyond one instance |
| `HVAC_API_URL`, `HVAC_SUPABASE_URL`, `HVAC_SUPABASE_PUBLISHABLE_KEY`, `HVAC_SENTRY_DSN`, `HVAC_DEFAULT_LANGUAGE` | frontend host env vars (e.g. Vercel project settings) | The SPA's API base URL, Supabase project URL + publishable key, optional Sentry DSN and the UI language for users who have not picked one (`en` default, or any language with a file in `public/i18n`, e.g. `it`). `npm run build` runs `scripts/write-env.mjs`, which compiles them into `environment.ts`; on Vercel a missing one fails the build. Locally, fill in `environment.development.ts` (or run `node scripts/write-env.mjs --dev`) and keep real values out of commits |

.NET config keys use `:` locally (user-secrets/`appsettings.json`) and `__` (double underscore) as environment variables in deployment, e.g. `ConnectionStrings__Postgres`.

No secrets or deployment values are committed: `appsettings.Development.json` / `appsettings.Local.json` are gitignored, and the committed frontend environment files hold placeholders only.

**Company identity is data**: the deployment's portal title, colour seeds, logo, favicon and login background are edited by a platform administrator at `/settings/deployment/look` (`portal_brandings`), each company's own at `/settings/company/look` (`tenant_brandings`), and the PDF header/footer lines in the template editor at `/settings/company/pdf-templates` (`pdf_templates`). A fresh database starts with neutral "HVAC ERP" defaults.

**Language**: the product defaults are English: seed data, PDF templates and the UI. Italian is built in: set `HVAC_DEFAULT_LANGUAGE=it` for the UI, and pick *PDF language* per template in the editor (it switches the fixed captions such as table headers and totals; *Restore defaults* keeps the template's language). Adding a third language is data, no code: a
`public/i18n/<code>.json` and its code in `UI_LANGUAGES` (`frontend/src/app/core/i18n/languages.ts`)
for the UI; a label set in `PdfLabels` plus section text in `PdfTemplateDefaults` and the code in
`PDF_LANGUAGES` for the PDFs. The checks above say what is still missing. Seeded catalogue rows are ordinary data an admin can rename. The pricing engine finds its service items by `code` (`BASE_SYSTEM_1`…`BASE_SYSTEM_5`, `DUCTED_*`), never by name.

## Deployment

GitHub Actions (`.github/workflows/ci.yml`) runs on every PR and push to the default branch (`main`):
- backend build and tests, with Postgres and Redis service containers for the integration tests;
- an EF migration-drift check;
- a build of the Render Docker image;
- the Angular production build and Vitest.

A second workflow, `.github/workflows/security.yml`, runs on the same events and every Monday:
- **NuGet advisories** — `dotnet list package --vulnerable --include-transitive`; a high or critical advisory fails it.
- **npm advisories** — `frontend/scripts/audit-check.mjs` over `npm audit`: a high or critical advisory in a production dependency always fails it; one in build or test tooling fails it unless the package is in `frontend/audit-allowlist.json` with a reason and an `until` date (past that date, the entry itself fails the check).
- **Secret scan** — gitleaks (pinned, checksum-verified) over the whole git history; exceptions are single values in `.gitleaks.toml`. Locally: `gitleaks git --config .gitleaks.toml .`.

`.github/workflows/codeql.yml` runs GitHub's CodeQL over the API (built), the SPA and the workflows on the same events and every Wednesday; findings are listed under *Security → Code scanning* and annotated on the pull request that introduces them. Two small bots keep the tracker tidy: `labeler.yml` labels pull requests by the paths they touch (`backend`, `frontend`, `database`, `translations`, `documentation`, `github_actions`) and `welcome.yml` greets a first-time issue or pull request author. Both run from `main` through `workflow_run` after `pr-intake.yml`, which runs on the pull request with no permissions and only records its number; they never check out the pull request's code. (`pull_request_target`, the direct way, never starts in this repository.) A first-time contributor's fork waits for a maintainer to approve its workflows, so their greeting and labels come with that approval. `scorecard.yml` publishes the OpenSSF Scorecard behind the README badge.

`release.yml` publishes a GitHub release for each new dated section of the changelog (see [CONTRIBUTING.md](CONTRIBUTING.md#releases)) and pushes that release's API image to `ghcr.io/tironiluca/hvac-erp-api` (`:<version>` and `:latest`). `pages.yml` builds the [project site](https://tironiluca.github.io/hvac-erp/) from every push to `main`: the landing page in `docs/site/`, the screenshots, the roadmap dashboard, an API reference rendered from the OpenAPI document (the API is started without a database just to read it) and the [try-it demo](#try-it-demo). It needs GitHub Pages turned on once (Settings → Pages → Source: *GitHub Actions*); until then the deploy step is skipped with a notice.

Render and Vercel deploy the default branch themselves. **Migrations** are applied by the API's own `migrate` command, before the new release takes traffic: set Render's **Pre-Deploy Command** to `dotnet HvacErp.Api.dll migrate` (Settings → Build & Deploy; it runs in the new image with the service's environment, and a failing migration stops the deploy). It prints what is applied and pending, applies the pending migrations under EF's lock, and warns when the database has a migration the release does not know (after a rollback). Postgres 15 or later; use the session pooler or a direct connection, not the transaction pooler. Without a pre-deploy step — or to look first — run it by hand with the API's connection string; the CI summary flags every push that adds a migration:

```bash
cd backend/src/HvacErp.Api
ConnectionStrings__Postgres="<session-pooler connection string>" dotnet run -- migrate --list   # applied / pending only
ConnectionStrings__Postgres="<session-pooler connection string>" dotnet run -- migrate          # apply
```

Because migrations run before the code, a migration must keep the previous release working; drops, renames and retypes take two releases (see *Migrations deploy before the code* in [ARCHITECTURE.md](docs/ARCHITECTURE.md)), and CI's *Migration safety* job flags them in pull requests.

A reference setup (any equivalent host works):

- **Supabase** — Postgres, Auth and Storage. Create two buckets: a **private** one for documents (`documents`, or set `Supabase__StorageBucket`) and a **public** one for branding assets (`public-assets`, or set `Supabase__PublicBucket`).
  - *Auth → URL Configuration*: set **Site URL** to the SPA's origin (e.g. `https://<your-spa-host>`) and add `https://<your-spa-host>/auth/set-password` to **Redirect URLs** — invitations and password resets land there; a URL missing from the list makes Supabase send people to the Site URL instead. Add `http://localhost:4200/auth/set-password` too if local frontends use the same project.
  - *Upgrading a deployment whose documents bucket is public*: create the public bucket, deploy and apply the `PrivateDocumentStorage` migration, run `dotnet run -- move-branding-assets` once (from `backend/src/HvacErp.Api`, with the same settings as the API; it copies the branding images to the public bucket and relinks them, and can be re-run), then switch the documents bucket to private in the Supabase dashboard. The old public links keep working until that last step.
- **Render** (or any Docker host) — the API from [`backend/src/HvacErp.Api/Dockerfile`](backend/src/HvacErp.Api/Dockerfile): Root Directory `backend`, Dockerfile Path `src/HvacErp.Api/Dockerfile` (the build context needs all 4 projects). It binds to the injected `$PORT` at container start. Pre-Deploy Command `dotnet HvacErp.Api.dll migrate`. Env vars: `ConnectionStrings__Postgres`, `Supabase__Url`, `Supabase__ServiceRoleKey`, `Cors__AllowedOrigins__0` (the SPA origin), optionally `Supabase__StorageBucket`, `Sentry__Dsn`, `Redis__ConnectionString`. Health-check path `/health/live`. The *Deploy to Render* button sets all this up from [`render.yaml`](render.yaml); a release's image is also on `ghcr.io/tironiluca/hvac-erp-api` for other Docker hosts.
- **Vercel** (or any static host) — the SPA per [`frontend/vercel.json`](frontend/vercel.json): Root Directory `frontend`, output `dist/hvac-erp/browser`, SPA rewrite. Set the `HVAC_*` variables above in the project settings; they are compiled in at build time, so changing one needs a redeploy.

### Try-it demo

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

## Testing

```bash
# Backend: unit + API tests (in-memory DB, test auth scheme — no external services needed)
dotnet test backend/HvacErp.sln

# Optional integration tests, skipped unless pointed at real servers (CI provides both):
#   POSTGRES_TEST_CONNECTION="Host=localhost;Username=postgres;Password=postgres"  (applies every migration to a scratch DB)
#   REDIS_TEST_CONNECTION="localhost:6379"                                        (Redis presence store)

# Migration drift: fails when the EF model changed without a migration
cd backend && dotnet tool restore && dotnet tool run dotnet-ef migrations has-pending-model-changes \
  --project src/HvacErp.Infrastructure --startup-project src/HvacErp.Api

# Frontend unit tests (Vitest)
cd frontend && npx ng test --watch=false

# Translations: every key, placeholder and language name in every language file
cd frontend && npm run check:i18n

# Accessible names in templates (icon buttons, toggles, spinners, images)
cd frontend && npm run check:a11y

# Accessibility audit (axe-core, WCAG 2.1 AA) of the main screens, with `npm start` running;
# the API is stubbed. Needs Playwright's Chromium (`npx playwright install chromium`)
cd frontend && node scripts/a11y-audit.mjs [--dark] [--phone]

# The README's screenshots, from invented data with the API stubbed, with `npm start` running
cd frontend && node scripts/screenshots.mjs [--out ../docs/screenshots]
```

Guard-rail tests worth knowing about:
- `AuthorizationMatrixTests` fails when a mutating endpoint ships without a role policy.
- `XmlDocumentationCoverageTests` fails when a public type or method has no `<summary>`.
- `RowLevelSecurityCoverageTests` fails when a table exists without RLS.
- `npm run check:i18n` (CI) fails when a language file lacks a key `en.json` has, carries one it
  does not, or changes a `{{ placeholder }}`; `PdfLanguageTests` fails when a PDF language lacks a
  caption or a default heading English has.
- `npm run check:a11y` (CI) fails when an icon-only button or toggle, a spinner or progress bar has no `aria-label`, or an image has no `alt` (see *Accessibility*).
- `TenancyCoverageTests` fails when a tenant-owned table, or a reference between two of them, is missing from a migration's lists — and so from its tenant key, composite foreign key or policies.
- `LoadBudgetPostgresTests` (with `POSTGRES_TEST_CONNECTION`) is the **performance budget**: it seeds `seed-demo --scale 10` (about 1 300 clients, 2 200 quotes, 1 600 repairs, 1 200 installations, 500 catalogue units) and fails when a list's first page, a filtered or searched page, the product picker or the toolbar search takes more than 300 ms (median of five runs after a warm-up). Each takes 2–6 ms on CI's Postgres today; the timings are in the test output.
- `MultiTenancyPostgresTests` (with `POSTGRES_TEST_CONNECTION`) runs the row-level-security policies as the Data API would, as members of different tenants and stores, and checks the data move and rollback of the migration.
