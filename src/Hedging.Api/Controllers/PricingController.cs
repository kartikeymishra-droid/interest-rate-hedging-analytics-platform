using Hedging.Application;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;
using Microsoft.AspNetCore.Mvc;

namespace Hedging.Api.Controllers;

[ApiController]
[Route("api/v1/pricing")]
public sealed class PricingController(CurveService curves) : ControllerBase
{
    [HttpPost("swap")]
    public async Task<IActionResult> Swap(SwapPricingRequest request, CancellationToken cancellationToken)
    {
        var market = await curves.GetAsync(request.SnapshotId, request.Interpolation, cancellationToken);
        var pricer = new SwapPricer();
        var value = pricer.Price(request.Trade, market.Curve);
        var risk = new RateRiskCalculator().Calculate(market.Curve, market.Snapshot.Inputs, curve => pricer.Price(request.Trade, curve).Npv);
        return Ok(new { value.Npv, value.ParRate, value.FixedLegPv, value.FloatingLegPv, value.Cashflows, risk.Dv01, risk.KeyRates });
    }

    [HttpPost("capfloor")]
    public async Task<IActionResult> CapFloor(CapFloorPricingRequest request, CancellationToken cancellationToken)
    {
        var market = await curves.GetAsync(request.SnapshotId, request.Interpolation, cancellationToken);
        var volatility = request.VolatilityByExpiry is null
            ? new NormalVolatility(request.NormalVolatility) : new NormalVolatility(request.VolatilityByExpiry);
        var pricer = new CapFloorPricer();
        var value = pricer.Price(request.Trade, market.Curve, volatility);
        var risk = new RateRiskCalculator().Calculate(market.Curve, market.Snapshot.Inputs, curve => pricer.Price(request.Trade, curve, volatility).Price);
        return Ok(new { value.Price, value.Vega, value.Optionlets, risk.Dv01, risk.KeyRates });
    }
}
