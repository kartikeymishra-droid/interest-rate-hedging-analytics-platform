# SOFR Studio / Interest Rate Hedging Analytics

**Build a SOFR curve, price a derivatives portfolio, and explain its risk—from market quotes down to individual payments.**

A C#/.NET and React workbench that connects numerical finance with application engineering: swap and option valuation, market-quote sensitivities, scenario repricing, and least-squares hedge sizing. The interface exposes formulas, source code, and payment traces so each result can be inspected rather than treated as a black box.

**Stack:** C# · ASP.NET Core · React · TypeScript · EF Core · SQL Server · Redis · Docker · xUnit · Vitest

## Engineering highlights

- **Numerical domain separated from infrastructure:** SOFR bootstrapping, date conventions, single-curve swap pricing, Bachelier cap/floor pricing, DV01, and pivoted-QR hedge fitting live in a pure C# library.
- **Consistent market context:** portfolio valuation shares a calibrated curve; scenario and quote-bump calculations rebuild the curve before repricing.
- **Persistent, revisioned data:** EF Core migrations, SQL constraints, optimistic concurrency, idempotent seeding, and Redis curve keys tied to snapshot revisions.
- **Explainable experiments:** unsaved curve previews, contract sensitivity sweeps, payment/optionlet traces, custom market shocks, and residual-risk comparisons.
- **Verification across layers:** 75 backend tests, including real SQL/Redis/HTTP integration tests, and 14 frontend workflow tests. Local production builds and live-stack smoke checks passed; no performance benchmark is claimed.

## Review the project in five minutes

1. [Trace swap valuation](src/Hedging.Domain/Pricing/SwapPricer.cs) from accrual periods to discounted leg values.
2. [Inspect quote-based risk](src/Hedging.Domain/Risk/RateRiskCalculator.cs) and the [hedge solver](src/Hedging.Domain/Risk/HedgeOptimizer.cs).
3. [Follow caching and concurrency](src/Hedging.Application/CurveService.cs) through the application layer.
4. [Read HTTP integration tests](tests/Hedging.Api.Tests/ApiTests.cs) and [interactive workflow tests](web/src/workflows.test.tsx).
5. Start the Docker stack and try the pricing lab, curve preview, and scenario comparison.

```mermaid
flowchart LR
    UI[React / TypeScript workspace] --> API[ASP.NET Core API]
    API --> App[Application services]
    App --> Domain[Pure C# pricing and risk]
    App --> Ports[Repository and cache interfaces]
    Ports --> Infra[EF Core / Redis adapters]
    Infra --> SQL[(SQL Server)]
    Infra --> Cache[(Redis)]
```

The seed portfolio contains ten illustrative swaps, caps, and floors on market quotes dated **2025-01-02**. These are example quotes, not a live market feed. This is a local portfolio project, with explicit model assumptions documented below.

## Run the workspace

Prerequisites: .NET SDK 10.0.405 (selected by `global.json`), .NET 8 and ASP.NET Core 8 runtimes for local execution, Node.js 24 or later, and Docker Desktop with Linux containers.

```powershell
powershell -ExecutionPolicy Bypass -File tools/dev.ps1
```

Open [SOFR Studio](http://localhost:5173). The script creates an ignored `.env` containing a generated local SQL password, builds the images, and starts the stack. The API is at http://localhost:5080/api/v1, its health endpoint at http://localhost:5080/health, and development Swagger at http://localhost:5080/swagger.

For development, start the API with `tools/dev.ps1 -Backend` and run `npm.cmd run dev --prefix web` separately. Vite proxies API requests to port 5080. On platforms without PowerShell script restrictions, `npm` works in place of `npm.cmd`.

## Explore the application

| Workspace | What you can do |
| --- | --- |
| Overview | Inspect portfolio NPV, DV01, gross notional, contract mix, curve shape, and value contributors. |
| Curves | Edit pillar quotes, apply parallel shifts, preview calibration without saving, compare draft and saved curves, inspect discount factors, and export curve data. |
| Trades | Search, filter, sort, add, edit, and delete saved positions; export the inventory or send a trade to the lab. |
| Pricing lab | Price unsaved swaps, caps, and floors; pin comparisons; set a swap to par; sweep contract rates or normal volatility; inspect market-bucket risk. |
| Payment traces | Follow exact swap cash flows and cap/floor optionlets through projection, accrual, discounting, and aggregation; export the rows. |
| Scenarios | Apply parallel, steepener, flattener, or custom pillar shocks; compare scenarios; export trade P&L; compare full repricing with a DV01 approximation. |
| Hedges | Select par-swap tenors, fit a least-squares hedge, and inspect recommended notionals, risk norm reduction, and residual buckets. |
| How it works | Read formulas, suggested experiments, a searchable glossary, and numbered C# implementation snapshots. |

The shell supports light/dark themes, mobile navigation, direct page links, loading/error states, and an explanation toggle. Pricing lab inputs survive navigation during the browser session. Trades and saved quote changes persist in SQL. Curve previews, pricing experiments, scenarios, and hedge calculations do not book trades or modify market snapshots.

UI rates are percentages; API rates are decimals. Normal volatility and market shocks are entered in basis points. Money and DV01 are USD and USD per basis point. The model uses a single curve for projection and discounting, unseasoned contracts, no payment lag, and fixed option volatility during rate scenarios.

## Validate changes

```powershell
dotnet test HedgingPlatform.sln -c Release
npm.cmd ci --prefix web
npm.cmd test --prefix web
npm.cmd run build --prefix web
npm.cmd run sources:check --prefix web
npm.cmd run format:check --prefix web
powershell -ExecutionPolicy Bypass -File tools/smoke.ps1
powershell -ExecutionPolicy Bypass -File tools/smoke-lab.ps1
```

Docker is required for the SQL/Redis and HTTP integration tests. The smoke scripts require the running Compose stack. Frontend workflow tests run in jsdom, with chart rendering mocked; they verify interactions and request payloads, not visual layout. Browser visual verification remains unavailable in this session because the browser access host is offline.

The last backend run passed **75 tests**; the last frontend workflow run passed **14 tests**. Production builds and the live-stack smoke checks passed locally.

## Read and maintain the implementation

Frontend components are separated by workspace in `web/src`, with shared types and formatting in `model.ts`. C# domain logic lives in `src/Hedging.Domain`; orchestration, persistence, and HTTP handling live in the application, infrastructure, and API projects. Existing learning projects remain in the solution.

After backend edits, run `npm.cmd run sources:export --prefix web` to refresh the source snapshots displayed in the UI, then `npm.cmd run format --prefix web`. CI checks their content against the implementation and runs frontend workflows alongside backend tests.

Implementation notes: [foundation](docs/phase-1.md), [dates](docs/phase-2.md), [curves](docs/phase-3.md), [swaps](docs/phase-4.md), [caps/floors](docs/phase-5.md), [persistence](docs/phase-6.md), [REST API](docs/phase-7.md), [hedges/scenarios](docs/phase-8.md). Original learning notes are in [LEARNING.md](LEARNING.md).
