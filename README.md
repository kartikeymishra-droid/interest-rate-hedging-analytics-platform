# Interest Rate Hedging Analytics Platform

A phased portfolio project for SOFR curve construction, interest rate derivatives pricing, portfolio risk, and hedging analytics.

The solution foundation, date conventions, SOFR curve calibration, swap pricing with DV01, and Bachelier cap/floor pricing are implemented. Persistence and portfolio screens will be delivered in subsequent phases. Existing learning projects remain in the solution. Container execution still requires verification after Docker setup.

```mermaid
flowchart LR
  Web[React / TypeScript] --> Api[ASP.NET Core API]
  Api --> Application
  Api --> Infrastructure
  Infrastructure --> Application
  Application --> Domain[Pure pricing domain]
  Infrastructure --> Sql[(SQL Server)]
  Infrastructure --> Redis[(Redis)]
```

Prerequisites: .NET SDK 8.0.428, Node.js 24 or later, and Docker Desktop with Linux containers.

```powershell
dotnet build HedgingPlatform.sln -c Release
dotnet test HedgingPlatform.sln -c Release
npm ci --prefix web
npm run build --prefix web
```

For local development, run `dotnet run --project src/Hedging.Api --urls http://localhost:5080` and `npm run dev --prefix web`. Vite proxies API requests to port 5080.

For containers, create an untracked `.env` file containing `SQL_SA_PASSWORD=` followed by a strong local password, then run `docker compose up --build`. Open http://localhost:5173. The API is available at http://localhost:5080/api/v1 and its health endpoint at http://localhost:5080/health.

Design decisions and commands are documented in [Phase 1](docs/phase-1.md), [Phase 2](docs/phase-2.md), [Phase 3](docs/phase-3.md), [Phase 4](docs/phase-4.md), and [Phase 5](docs/phase-5.md). The original learning notes are in [LEARNING.md](LEARNING.md).
