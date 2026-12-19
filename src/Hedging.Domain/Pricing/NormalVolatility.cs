namespace Hedging.Domain.Pricing;

/// <summary>A normal volatility in decimal rate units per square root year at an ACT/365F expiry.</summary>
public sealed record NormalVolPoint(double ExpiryYears, double Volatility);

/// <summary>Immutable expiry-linear normal volatilities with flat extrapolation at either end.</summary>
public sealed class NormalVolatility
{
    private readonly NormalVolPoint[] points;

    /// <summary>Creates a flat normal volatility, where 0.01 means 100 normal basis points.</summary>
    public NormalVolatility(double flatVolatility) : this([new NormalVolPoint(0, flatVolatility)]) { }

    /// <summary>Creates a volatility term structure with strictly increasing nonnegative expiries.</summary>
    public NormalVolatility(IEnumerable<NormalVolPoint> expiries)
    {
        ArgumentNullException.ThrowIfNull(expiries);
        points = expiries.ToArray();
        if (points.Length == 0) throw new ArgumentException("At least one normal volatility is required.", nameof(expiries));
        var previous = -1.0;
        foreach (var point in points)
        {
            if (point is null || !double.IsFinite(point.ExpiryYears) || !double.IsFinite(point.Volatility)
                || point.ExpiryYears < 0 || point.ExpiryYears <= previous || point.Volatility < 0)
                throw new ArgumentException("Normal vols must be nonnegative and finite, with increasing nonnegative expiries.", nameof(expiries));
            previous = point.ExpiryYears;
        }
    }

    /// <summary>Returns linear-in-expiry normal volatility, using the nearest endpoint outside the quoted range.</summary>
    public double At(double expiryYears)
    {
        if (!double.IsFinite(expiryYears) || expiryYears < 0) throw new ArgumentOutOfRangeException(nameof(expiryYears));
        if (expiryYears <= points[0].ExpiryYears) return points[0].Volatility;
        for (var index = 1; index < points.Length; index++)
        {
            if (expiryYears > points[index].ExpiryYears) continue;
            var previous = points[index - 1];
            var next = points[index];
            var weight = (expiryYears - previous.ExpiryYears) / (next.ExpiryYears - previous.ExpiryYears);
            return previous.Volatility + weight * (next.Volatility - previous.Volatility);
        }
        return points[^1].Volatility;
    }
}
