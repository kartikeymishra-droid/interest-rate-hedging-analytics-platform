namespace Hedging.Domain.Curves;

/// <summary>Calibration boundary for deterministic single-curve construction.</summary>
public interface ICurveBootstrapper
{
    /// <summary>Calibrates increasing quote maturities under the requested interpolation.</summary>
    DiscountCurve Build(DateOnly valuationDate, IEnumerable<CurveQuote> quotes,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount);
}
