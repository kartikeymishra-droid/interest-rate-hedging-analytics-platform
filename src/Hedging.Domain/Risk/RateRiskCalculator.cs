using Hedging.Domain.Curves;

namespace Hedging.Domain.Risk;

/// <summary>Sensitivity to a one-basis-point decline in one market quote, after curve recalibration.</summary>
public sealed record KeyRateSensitivity(int TenorMonths, DateOnly PillarDate, double Dv01);

/// <summary>Base NPV and central-difference rate sensitivities in currency per basis point.</summary>
public sealed record RateRisk(double Npv, double Dv01, IReadOnlyList<KeyRateSensitivity> KeyRates);

/// <summary>Quote-based central bump-and-reprice risk, recalibrating both discounting and projection.</summary>
public sealed class RateRiskCalculator
{
    /// <summary>A basis point in decimal rate units.</summary>
    public const double BasisPoint = .0001;

    /// <summary>Returns (PV down 1bp - PV up 1bp) / 2; receiver-fixed swap DV01 is normally positive.</summary>
    public RateRisk Calculate(DiscountCurve baseCurve, IEnumerable<CurveQuote> inputs, Func<DiscountCurve, double> price)
    {
        ArgumentNullException.ThrowIfNull(baseCurve);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(price);
        var quotes = inputs.ToArray();
        var bootstrapper = new CurveBootstrapper();
        if (quotes.Length != baseCurve.Pillars.Count
            || quotes.Any(quote => Math.Abs(bootstrapper.ImpliedQuote(baseCurve, quote) - quote.Rate) > 1e-8))
            throw new ArgumentException("Risk inputs must match the calibrated base curve.", nameof(inputs));

        double PriceBumped(int? bucket, double shift)
        {
            var bumped = quotes.Select((quote, index) => bucket is null || index == bucket
                ? quote with { Rate = quote.Rate + shift } : quote);
            var value = price(bootstrapper.Build(baseCurve.ValuationDate, bumped, baseCurve.Interpolation));
            if (!double.IsFinite(value)) throw new InvalidOperationException("Pricing produced a non-finite risk value.");
            return value;
        }

        var npv = price(baseCurve);
        if (!double.IsFinite(npv)) throw new InvalidOperationException("Pricing produced a non-finite base value.");
        var parallel = (PriceBumped(null, -BasisPoint) - PriceBumped(null, BasisPoint)) / 2;
        var buckets = quotes.Select((quote, index) => new KeyRateSensitivity(quote.TenorMonths,
            baseCurve.Pillars[index].Date, (PriceBumped(index, -BasisPoint) - PriceBumped(index, BasisPoint)) / 2)).ToArray();
        return new(npv, parallel, Array.AsReadOnly(buckets));
    }
}
