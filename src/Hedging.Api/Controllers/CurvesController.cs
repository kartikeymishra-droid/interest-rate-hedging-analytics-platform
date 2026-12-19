using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Domain.Dates;
using Microsoft.AspNetCore.Mvc;

namespace Hedging.Api.Controllers;

[ApiController]
[Route("api/v1/curves")]
public sealed class CurvesController(CurveService curves) : ControllerBase
{
    /// <summary>Calibrates a draft without persisting a snapshot or updating cache entries.</summary>
    [HttpPost("preview")]
    public ActionResult<CurveView> Preview(CurveBuildRequest request)
    {
        var curve = new CurveBootstrapper().Build(request.ValuationDate, request.Inputs, request.Interpolation);
        var snapshot = new MarketDataSnapshot(request.SnapshotId ?? Guid.NewGuid(), request.Name,
            request.ValuationDate, 0, Array.AsReadOnly(request.Inputs));
        return Ok(ToView(new BuiltCurve(snapshot, curve)));
    }
    [HttpPost("build")]
    public async Task<ActionResult<CurveView>> Build(CurveBuildRequest request, CancellationToken cancellationToken)
    {
        var result = await curves.BuildAsync(request.SnapshotId ?? Guid.NewGuid(), request.Name,
            request.ValuationDate, request.Inputs, request.Interpolation, cancellationToken);
        return Ok(ToView(result));
    }

    [HttpGet("{snapshotId:guid}")]
    public async Task<ActionResult<CurveView>> Get(Guid snapshotId, CancellationToken cancellationToken,
        [FromQuery] InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount) =>
        Ok(ToView(await curves.GetAsync(snapshotId, interpolation, cancellationToken)));

    private static CurveView ToView(BuiltCurve market)
    {
        var curve = market.Curve;
        var inputs = market.Snapshot.Inputs;
        var points = new List<CurvePoint>();
        var previous = curve.ValuationDate;
        for (var month = 1; month <= inputs[^1].TenorMonths; month++)
        {
            var date = UsHolidayCalendar.ModifiedFollowing(curve.ValuationDate.AddMonths(month));
            points.Add(new(date, month / 12.0, curve.ZeroRate(date), curve.ForwardRate(previous, date), curve.DiscountFactor(date)));
            previous = date;
        }
        var pillars = inputs.Select((quote, index) => new PillarView(quote.TenorMonths, curve.Pillars[index].Date,
            quote.Instrument, quote.Rate, curve.ZeroRate(curve.Pillars[index].Date), curve.Pillars[index].DiscountFactor)).ToArray();
        return new(market.Snapshot.Id, market.Snapshot.Name, curve.ValuationDate, market.Snapshot.Revision,
            curve.Interpolation, points, pillars, inputs);
    }
}
