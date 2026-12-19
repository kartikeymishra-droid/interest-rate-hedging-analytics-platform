namespace Pricing.Core;

public static class DiscountFactorCalculator
{
    public static double FromFlatRate(double rate, double years)
    {
        return 1.0 / Math.Pow(1.0 + rate, years);
    }
}
