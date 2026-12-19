using Hedging.Domain.Curves;

namespace Hedging.Domain.Risk;

/// <summary>Market-quote curve shock shapes.</summary>
public enum ScenarioKind
{
    /// <summary>Shifts every quote equally.</summary>
    Parallel,
    /// <summary>Lowers the shortest quote and raises the longest by the specified magnitude.</summary>
    Steepener,
    /// <summary>Raises the shortest quote and lowers the longest by the specified magnitude.</summary>
    Flattener,
    /// <summary>Uses an explicit basis-point shock for each input pillar.</summary>
    Custom
}

/// <summary>A quote shock in basis points; custom nodes follow the original input order.</summary>
public sealed record CurveShock(ScenarioKind Kind, double MagnitudeBasisPoints, IReadOnlyList<double>? CustomBasisPoints = null);

/// <summary>Applies shocks to market quotes and recalibrates under the original interpolation method.</summary>
public static class ScenarioEngine
{
    /// <summary>Steepener/flatteners rotate linearly by tenor months; custom shocks must match the pillar count.</summary>
    public static DiscountCurve Apply(DiscountCurve baseCurve, IReadOnlyList<CurveQuote> quotes, CurveShock shock)
    {
        ArgumentNullException.ThrowIfNull(baseCurve);
        ArgumentNullException.ThrowIfNull(quotes);
        ArgumentNullException.ThrowIfNull(shock);
        if (!Enum.IsDefined(shock.Kind) || !double.IsFinite(shock.MagnitudeBasisPoints) || quotes.Count == 0
            || quotes.Count != baseCurve.Pillars.Count)
            throw new ArgumentException("Scenario needs a valid shock and matching calibrated quotes.");
        if (shock.Kind == ScenarioKind.Custom && (shock.CustomBasisPoints is null
            || shock.CustomBasisPoints.Count != quotes.Count || shock.CustomBasisPoints.Any(value => !double.IsFinite(value))))
            throw new ArgumentException("Custom shock must contain one finite basis-point value per curve pillar.");
        var span = quotes[^1].TenorMonths - quotes[0].TenorMonths;
        if (span <= 0 && shock.Kind is ScenarioKind.Steepener or ScenarioKind.Flattener)
            throw new ArgumentException("Curve rotations require at least two distinct tenors.");
        var bumped = quotes.Select((quote, index) =>
        {
            var rotation = span > 0 ? 2.0 * (quote.TenorMonths - quotes[0].TenorMonths) / span - 1 : 0;
            var basisPoints = shock.Kind switch
            {
                ScenarioKind.Parallel => shock.MagnitudeBasisPoints,
                ScenarioKind.Steepener => shock.MagnitudeBasisPoints * rotation,
                ScenarioKind.Flattener => -shock.MagnitudeBasisPoints * rotation,
                ScenarioKind.Custom => shock.CustomBasisPoints![index],
                _ => throw new ArgumentOutOfRangeException(nameof(shock))
            };
            return quote with { Rate = quote.Rate + basisPoints * RateRiskCalculator.BasisPoint };
        });
        return new CurveBootstrapper().Build(baseCurve.ValuationDate, bumped, baseCurve.Interpolation);
    }
}
