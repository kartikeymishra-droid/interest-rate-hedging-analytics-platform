# Phase 7: versioned REST API

Controllers expose curve build/read, trade CRUD, swap and cap/floor pricing, and portfolio risk under /api/v1. Pricing gets the calibrated base curve through CurveService; quote-bumped risk rebuilds only the shocked curves. Portfolio valuation loads one market context and recalibrates each risk bump once for the entire portfolio. Missing members cause an error instead of silently dropping exposure.

FluentValidation checks request structure, enum values, finite numerical inputs, notionals, dates, tenor bounds, and volatility. Domain checks remain authoritative for numerical and convention validity. JSON enums use camel-case strings and reject numeric enum input. Prices, rates, volatilities, and basis-point shocks have separate explicit units; interest rates are decimal values.

Validation failures return application/problem+json with status 400. Missing identifiers use 404; snapshot concurrency uses 409. Unexpected failures use 500 with a trace identifier and no internal exception detail in the response. Structured logs preserve diagnostic context. Request logging excludes bodies and credentials. Swagger is available at /swagger and /swagger/v1/swagger.json.

Development startup applies migrations and seeds data. Health and version endpoints are /health and /api/v1. SQL and Redis are configured after test-host configuration is applied, allowing WebApplicationFactory to supply its isolated Testcontainers connections.

HTTP integration tests exercise curve builds and interpolation, trade CRUD, invalid inputs, ProblemDetails, pricing and risk fields, portfolio aggregation, and Swagger. The combined backend test run passed 71 tests, including hedge/scenario checks added with the next phase.

Use `./tools/dev.ps1 -Backend` and open http://localhost:5080/swagger. For real integration tests, run `dotnet test tests/Hedging.Api.Tests -c Release` with Docker running.
