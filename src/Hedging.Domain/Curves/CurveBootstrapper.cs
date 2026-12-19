using Hedging.Domain.Dates;

namespace Hedging.Domain.Curves;

/// <summary>Supported calibration instruments; forward rates are futures-style without convexity adjustment.</summary>
public enum CurveInstrument
{
    /// <summary>A simple ACT/360 deposit beginning on the valuation date.</summary>
    Deposit,
    /// <summary>A simple ACT/360 forward between two tenor dates.</summary>
    ForwardRate,
    /// <summary>An annual-pay OIS with ACT/360 fixed coupons and a compounded overnight floating leg.</summary>
    OisSwap
}

/// <summary>A decimal market quote; tenor and optional forward start are months from valuation.</summary>
public sealed record CurveQuote(CurveInstrument Instrument, int TenorMonths, double Rate, int ForwardStartMonths = 0);

/// <summary>Sequential calibration in log-discount space, repricing every input under the selected interpolation.</summary>
public sealed class CurveBootstrapper : ICurveBootstrapper
{
    private const int MaxIterations = 200;
    private const double PresentValueTolerance = 1e-13;
    // This wide log-space bracket covers very low discounts while always keeping discounts positive.
    private const double LogDiscountBound = 50;

    /// <summary>Bootstraps strictly increasing adjusted maturities; rejects unbracketed or inconsistent inputs.</summary>
    public DiscountCurve Build(DateOnly valuationDate, IEnumerable<CurveQuote> quotes,
        InterpolationMethod interpolation = InterpolationMethod.LogLinearDiscount)
    {
        ArgumentNullException.ThrowIfNull(quotes);
        if (!Enum.IsDefined(interpolation)) throw new ArgumentOutOfRangeException(nameof(interpolation));
        if (!UsHolidayCalendar.IsBusinessDay(valuationDate))
            throw new ArgumentException("Valuation date must be a business day.", nameof(valuationDate));
        var ordered = quotes.ToArray();
        if (ordered.Length == 0) throw new ArgumentException("At least one quote is required.", nameof(quotes));
        var pillars = new List<CurvePillar>();
        var previous = valuationDate;
        foreach (var quote in ordered)
        {
            Validate(quote);
            var maturity = UsHolidayCalendar.ModifiedFollowing(valuationDate.AddMonths(quote.TenorMonths));
            if (maturity <= previous) throw new ArgumentException("Quotes must have strictly increasing adjusted maturities.", nameof(quotes));

            double Residual(double logDiscount)
            {
                var trial = new DiscountCurve(valuationDate,
                    pillars.Append(new CurvePillar(maturity, Math.Exp(logDiscount))), interpolation);
                if (quote.Instrument == CurveInstrument.OisSwap)
                {
                    var annuity = Annuity(trial, quote.TenorMonths);
                    return 1 - trial.DiscountFactor(maturity) - quote.Rate * annuity;
                }
                var start = UsHolidayCalendar.ModifiedFollowing(valuationDate.AddMonths(quote.ForwardStartMonths));
                var accrual = DayCount.YearFraction(start, maturity, DayCountConvention.Actual360);
                return trial.DiscountFactor(start) - (1 + quote.Rate * accrual) * trial.DiscountFactor(maturity);
            }

            var lower = -LogDiscountBound;
            var upper = LogDiscountBound;
            var lowerResidual = Residual(lower);
            var upperResidual = Residual(upper);
            if (!double.IsFinite(lowerResidual) || !double.IsFinite(upperResidual) || Math.Sign(lowerResidual) == Math.Sign(upperResidual))
                throw new ArgumentException("Quote cannot be calibrated within the positive-discount bracket.", nameof(quotes));
            var solved = false;
            var root = 0.0;
            for (var iteration = 0; iteration < MaxIterations; iteration++)
            {
                root = (lower + upper) / 2;
                var residual = Residual(root);
                if (Math.Abs(residual) <= PresentValueTolerance)
                {
                    solved = true;
                    break;
                }
                if (Math.Sign(residual) == Math.Sign(lowerResidual))
                {
                    lower = root;
                    lowerResidual = residual;
                }
                else upper = root;
            }
            if (!solved) throw new InvalidOperationException("Curve calibration failed to converge.");
            pillars.Add(new(maturity, Math.Exp(root)));
            previous = maturity;
        }
        return new(valuationDate, pillars, interpolation);
    }

    /// <summary>Returns the calibration instrument's model par rate, using ACT/360 accruals.</summary>
    public double ImpliedQuote(DiscountCurve curve, CurveQuote quote)
    {
        ArgumentNullException.ThrowIfNull(curve);
        Validate(quote);
        var maturity = UsHolidayCalendar.ModifiedFollowing(curve.ValuationDate.AddMonths(quote.TenorMonths));
        if (quote.Instrument == CurveInstrument.OisSwap)
            return (1 - curve.DiscountFactor(maturity)) / Annuity(curve, quote.TenorMonths);
        var start = UsHolidayCalendar.ModifiedFollowing(curve.ValuationDate.AddMonths(quote.ForwardStartMonths));
        return curve.ForwardRate(start, maturity);
    }

    private static double Annuity(DiscountCurve curve, int tenorMonths) =>
        Schedule.Generate(curve.ValuationDate, curve.ValuationDate.AddMonths(tenorMonths), 12, DayCountConvention.Actual360)
            .Sum(period => period.AccrualFactor * curve.DiscountFactor(period.PaymentDate));

    private static void Validate(CurveQuote quote)
    {
        if (quote is null || !Enum.IsDefined(quote.Instrument) || !double.IsFinite(quote.Rate)
            || quote.TenorMonths is < 1 or > 1200 || quote.ForwardStartMonths < 0
            || quote.ForwardStartMonths >= quote.TenorMonths
            || (quote.Instrument != CurveInstrument.ForwardRate && quote.ForwardStartMonths != 0))
            throw new ArgumentException("Invalid curve instrument, tenor, forward start, or quote.", nameof(quote));
    }
}
