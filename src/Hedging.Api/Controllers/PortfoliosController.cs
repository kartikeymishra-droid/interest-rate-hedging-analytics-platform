using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Domain.Risk;
using Hedging.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Hedging.Api.Controllers;

[ApiController]
[Route("api/v1/portfolios")]
public sealed class PortfoliosController(PortfolioAnalytics analytics) : ControllerBase
{
    [HttpPost("{id:guid}/hedge")]
    public async Task<ActionResult<PortfolioHedge>> Hedge(Guid id, HedgeRequest request, CancellationToken cancellationToken) =>
        Ok(await analytics.HedgeAsync(id, request.SnapshotId ?? SeedMarketDataProvider.SnapshotId,
            request.TenorMonths, request.Interpolation, cancellationToken));

    [HttpPost("{id:guid}/scenario")]
    public async Task<ActionResult<PortfolioScenario>> Scenario(Guid id, ScenarioRequest request, CancellationToken cancellationToken) =>
        Ok(await analytics.ScenarioAsync(id, request.SnapshotId ?? SeedMarketDataProvider.SnapshotId,
            new CurveShock(request.Kind, request.MagnitudeBasisPoints, request.CustomBasisPoints), request.Interpolation, cancellationToken));

    [HttpGet("{id:guid}/risk")]
    public async Task<ActionResult<PortfolioRisk>> Risk(Guid id, CancellationToken cancellationToken,
        [FromQuery] Guid? snapshotId = null, [FromQuery] InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount) =>
        Ok(await analytics.RiskAsync(id, snapshotId ?? SeedMarketDataProvider.SnapshotId, interpolation, cancellationToken));
}
