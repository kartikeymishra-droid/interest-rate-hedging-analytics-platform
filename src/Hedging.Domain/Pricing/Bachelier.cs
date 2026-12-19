namespace Hedging.Domain.Pricing;

/// <summary>Option value and vega in currency per one normal-volatility basis point.</summary>
public sealed record OptionPrice(double Price, double Vega);

/// <summary>Normal-model caplets and floorlets, including negative forward and strike rates.</summary>
public static class Bachelier
{
    // The omitted standard-normal tail beyond 12 is below 2e-33.
    private const double TailCutoff = 12;
    private const double RelativeIntegrationTolerance = 1e-13;
    private const int MaxIntegrationDepth = 24;
    private const double VolatilityBasisPoint = .0001;
    private static readonly double Normalization = 1 / Math.Sqrt(2 * Math.PI);

    /// <summary>Uses N alpha DF [sign(F-K) Phi(sign d) + sigma sqrt(T) phi(d)], with ACT/365F expiry.</summary>
    public static OptionPrice Price(double forward, double strike, double normalVol, double expiryYears,
        double notional, double accrual, double discountFactor, bool isCaplet)
    {
        if (!double.IsFinite(forward) || !double.IsFinite(strike) || !double.IsFinite(normalVol)
            || !double.IsFinite(expiryYears) || !double.IsFinite(notional) || !double.IsFinite(accrual)
            || !double.IsFinite(discountFactor) || normalVol < 0 || expiryYears < 0
            || notional <= 0 || accrual <= 0 || discountFactor <= 0)
            throw new ArgumentException("Optionlet terms must be finite with nonnegative volatility/expiry and positive notional/accrual/discount.");
        var sign = isCaplet ? 1 : -1;
        var difference = forward - strike;
        var scale = notional * accrual * discountFactor;
        var rootTime = Math.Sqrt(expiryYears);
        var deviation = normalVol * rootTime;
        double value;
        double vega;
        if (deviation == 0)
        {
            value = scale * Math.Max(sign * difference, 0);
            vega = difference == 0 ? scale * rootTime * Normalization * VolatilityBasisPoint : 0;
        }
        else
        {
            var d = difference / deviation;
            value = scale * Math.Max(sign * difference * Cdf(sign * d) + deviation * Pdf(d), 0);
            vega = scale * rootTime * Pdf(d) * VolatilityBasisPoint;
        }
        if (!double.IsFinite(value) || !double.IsFinite(vega)) throw new ArgumentException("Optionlet terms produce non-finite values.");
        return new(value, vega);
    }

    private static double Pdf(double value) => Normalization * Math.Exp(-value * value / 2);

    private static double Cdf(double value)
    {
        if (value == 0) return .5;
        var absolute = Math.Abs(value);
        if (absolute >= TailCutoff) return value > 0 ? 1 : 0;
        // Integrating the tail directly avoids subtracting two nearly equal numbers for negative d.
        var left = absolute;
        var right = TailCutoff;
        var middle = (left + right) / 2;
        var first = Pdf(left);
        var mid = Pdf(middle);
        var last = Pdf(right);
        var estimate = (right - left) * (first + 4 * mid + last) / 6;
        var tolerance = RelativeIntegrationTolerance * first / (1 + absolute);
        var tail = Integrate(left, right, first, mid, last, estimate, tolerance, MaxIntegrationDepth);
        return value < 0 ? tail : 1 - tail;
    }

    private static double Integrate(double left, double right, double first, double middleValue,
        double last, double estimate, double tolerance, int depth)
    {
        var middle = (left + right) / 2;
        var leftMid = Pdf((left + middle) / 2);
        var rightMid = Pdf((middle + right) / 2);
        var leftEstimate = (middle - left) * (first + 4 * leftMid + middleValue) / 6;
        var rightEstimate = (right - middle) * (middleValue + 4 * rightMid + last) / 6;
        var correction = leftEstimate + rightEstimate - estimate;
        // Fourth-order Simpson refinement has Richardson denominator 2^4 - 1 = 15.
        if (Math.Abs(correction) <= 15 * tolerance) return leftEstimate + rightEstimate + correction / 15;
        if (depth == 0) throw new InvalidOperationException("Standard-normal integration failed to converge.");
        return Integrate(left, middle, first, leftMid, middleValue, leftEstimate, tolerance / 2, depth - 1)
            + Integrate(middle, right, middleValue, rightMid, last, rightEstimate, tolerance / 2, depth - 1);
    }
}
