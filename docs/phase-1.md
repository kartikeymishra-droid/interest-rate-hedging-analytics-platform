# Phase 1: foundation

The platform uses .NET 8, ASP.NET Core, React, and TypeScript. The existing Pricing.Core, Pricing.Sandbox, tests, and learning notes remain available so the initial work is preserved.

Dependencies point inward: API uses Application and Infrastructure; Infrastructure uses Application; Application uses Domain. Domain has no package or framework dependencies. Separate test projects mirror those boundaries. The API exposes `/health` and `/api/v1`; business endpoints arrive after the pricing and persistence layers.

Docker Compose defines API, web, SQL Server, and Redis. SQL Server and Redis health checks gate API startup. The API image runs as the non-root `app` user. Nginx serves the web build and forwards API requests, keeping browser requests on one origin. No database is initialized in this phase; migrations and seeding belong to Phase 6.

Set `SQL_SA_PASSWORD` in an untracked `.env` file before `docker compose up --build`. Use at least 16 characters with uppercase, lowercase, numbers, and punctuation. No credential is committed. SQL Server uses a persistent named volume.

Both GitHub Actions and GitLab CI build and test .NET and build the frontend. GitLab additionally builds container images. Integration and browser jobs will be added with real tests in later phases; empty jobs would give misleading verification.

There is no pricing math in this phase. The target framework and SDK are pinned to .NET 8; JavaScript dependencies are pinned by the npm lockfile.

Validation commands: `dotnet build HedgingPlatform.sln -c Release`, `dotnet test HedgingPlatform.sln -c Release`, `npm ci --prefix web`, and `npm run build --prefix web`. Container validation requires a working Docker engine.
