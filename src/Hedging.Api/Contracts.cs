using Hedging.Application;
using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;
using Hedging.Domain.Risk;

namespace Hedging.Api;

public sealed record CurveBuildRequest(Guid? SnapshotId, string Name, DateOnly ValuationDate,
    CurveQuote[] Inputs, InterpolationMethod Interpolation = InterpolationMethod.LogLinearDiscount);
public sealed record HedgeRequest(int[] TenorMonths, Guid? SnapshotId = null, InterpolationMethod Interpolation = InterpolationMethod.LogLinearDiscount);
public sealed record ScenarioRequest(ScenarioKind Kind, double MagnitudeBasisPoints, double[]? CustomBasisPoints = null,
    Guid? SnapshotId = null, InterpolationMethod Interpolation = InterpolationMethod.LogLinearDiscount);
public sealed record TradeRequest(string Name, TradeType Type, double Notional, DateOnly StartDate,
    DateOnly MaturityDate, double FixedRate = 0, double Strike = 0, SwapDirection Direction = SwapDirection.PayFixed,
    bool IsCap = true, double NormalVolatility = .01, Guid? PortfolioId = null)
{
    public Trade ToTrade(Guid id) => new(id, Name.Trim(), Type, Notional, StartDate, MaturityDate, FixedRate, Strike, Direction, IsCap, NormalVolatility);
}
public sealed record SwapPricingRequest(Guid SnapshotId, InterestRateSwap Trade, InterpolationMethod Interpolation = InterpolationMethod.LogLinearDiscount);
public sealed record CapFloorPricingRequest(Guid SnapshotId, CapFloor Trade, double NormalVolatility = .01,
    NormalVolPoint[]? VolatilityByExpiry = null, InterpolationMethod Interpolation = InterpolationMethod.LogLinearDiscount);
public sealed record CurvePoint(DateOnly Date, double TenorYears, double ZeroRate, double ForwardRate, double DiscountFactor);
public sealed record PillarView(int TenorMonths, DateOnly Date, CurveInstrument Instrument, double Quote, double ZeroRate, double DiscountFactor);
public sealed record CurveView(Guid SnapshotId, string Name, DateOnly ValuationDate, long Revision,
    InterpolationMethod Interpolation, IReadOnlyList<CurvePoint> Points, IReadOnlyList<PillarView> Pillars, IReadOnlyList<CurveQuote> Inputs);
