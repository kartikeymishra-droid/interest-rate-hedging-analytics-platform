# SOFR Studio: Interest Rate Hedging Analytics

[![CI](https://github.com/kartikeymishra-droid/interest-rate-hedging-analytics-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/kartikeymishra-droid/interest-rate-hedging-analytics-platform/actions/workflows/ci.yml)

A C#/.NET and React workbench that builds a SOFR discount curve from market quotes, prices swaps, caps and floors, measures rate risk, and sizes hedges. Every price can be traced down to its individual payments.

![Portfolio overview with the SOFR curve and rate risk by maturity](docs/images/overview.png)

**Stack:** C# · ASP.NET Core · EF Core · SQL Server · Redis · React · TypeScript · Docker · xUnit · Vitest

## Highlights

- **Pricing library without dependencies.** Curve bootstrapping, date conventions, swap pricing, Bachelier cap/floor pricing and hedge fitting are plain C#, with no database or web code.
- **Risk by full repricing.** DV01 bumps each market quote, rebuilds the curve and reprices the portfolio.
- **Hedges by least squares.** A pivoted QR solver sizes par swaps against risk by maturity and rejects instruments that are too similar.
- **Safe market data updates.** Snapshots carry a revision. Lost updates are refused, and cached curves are keyed by revision, so an old curve is never served for new quotes.
- **Tested in layers.** 73 backend tests, including API tests on real SQL Server and Redis containers, and 14 frontend workflow tests, all in CI.

## Run it

You need Docker with Linux containers and PowerShell.

```powershell
powershell -ExecutionPolicy Bypass -File tools/dev.ps1
```

Open <http://localhost:5173>. The script creates a random local database password in an ignored `.env` file, builds the images and starts everything. The API is on port 5080, with Swagger at <http://localhost:5080/swagger>.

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

![A parallel 25 basis point shock and the resulting portfolio P&L](docs/images/scenario.png)

Previews, pricing experiments, scenarios and hedges never change saved trades or quotes.

## How it is built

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

| Start with | To see |
| --- | --- |
| [CurveBootstrapper.cs](src/Hedging.Domain/Curves/CurveBootstrapper.cs) | How quotes become a discount curve |
| [SwapPricer.cs](src/Hedging.Domain/Pricing/SwapPricer.cs) | A swap valued from accrual periods to leg values |
| [RateRiskCalculator.cs](src/Hedging.Domain/Risk/RateRiskCalculator.cs), [HedgeOptimizer.cs](src/Hedging.Domain/Risk/HedgeOptimizer.cs) | Risk by maturity and the hedge solver |
| [CurveService.cs](src/Hedging.Application/CurveService.cs) | Caching and optimistic concurrency |
| [ApiTests.cs](tests/Hedging.Api.Tests/ApiTests.cs), [workflows.test.tsx](web/src/workflows.test.tsx) | Tests over HTTP and through the UI |

Notes by topic: [foundation](docs/phase-1.md) · [dates](docs/phase-2.md) · [curves](docs/phase-3.md) · [swaps](docs/phase-4.md) · [caps and floors](docs/phase-5.md) · [persistence](docs/phase-6.md) · [REST API](docs/phase-7.md) · [hedges and scenarios](docs/phase-8.md) · [decisions](DECISIONS.md)

## Model limits

- The seed portfolio holds ten illustrative trades on example quotes dated 2025-01-02. There is no live market feed.
- One curve is used for both projection and discounting. Trades have not started yet, and payments have no lag.
- Option volatility stays fixed when rates are shocked.
- This is a local project without user accounts, and performance has not been benchmarked.

## Develop and test

Local development needs the .NET SDK selected by `global.json`, the .NET 8 runtimes, Node.js 24 and Docker.

```powershell
tools/dev.ps1 -Backend                    # API with SQL Server and Redis in Docker
npm run dev --prefix web                  # frontend with live reload

dotnet test HedgingPlatform.sln -c Release
npm test --prefix web
tools/smoke.ps1; tools/smoke-lab.ps1      # checks against the running stack
```

The "How it works" page shows real C# source. After changing one of those files, run `npm run sources:export --prefix web`; CI fails if the copies are out of date. Frontend tests run in jsdom with chart rendering mocked.
