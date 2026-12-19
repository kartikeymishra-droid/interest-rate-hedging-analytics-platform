using FluentValidation;
using Hedging.Domain.Curves;
using Hedging.Domain.Pricing;

namespace Hedging.Api;

public sealed class HedgeValidator : AbstractValidator<HedgeRequest>
{
    public HedgeValidator()
    {
        RuleFor(request => request.TenorMonths).NotEmpty().Must(tenors => tenors is null || tenors.Length <= 32);
        RuleForEach(request => request.TenorMonths).InclusiveBetween(1, 360);
        RuleFor(request => request.Interpolation).IsInEnum();
        RuleFor(request => request.SnapshotId).Must(id => id is null || id != Guid.Empty);
    }
}

public sealed class ScenarioValidator : AbstractValidator<ScenarioRequest>
{
    public ScenarioValidator()
    {
        RuleFor(request => request.Kind).IsInEnum();
        RuleFor(request => request.MagnitudeBasisPoints).Must(double.IsFinite);
        RuleFor(request => request.Interpolation).IsInEnum();
        RuleFor(request => request.SnapshotId).Must(id => id is null || id != Guid.Empty);
        RuleForEach(request => request.CustomBasisPoints).Must(double.IsFinite);
    }
}

public sealed class CurveBuildValidator : AbstractValidator<CurveBuildRequest>
{
    public CurveBuildValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.SnapshotId).Must(id => id is null || id != Guid.Empty);
        RuleFor(request => request.ValuationDate.Year).InclusiveBetween(1900, 2200);
        RuleFor(request => request.Interpolation).IsInEnum();
        RuleFor(request => request.Inputs).NotEmpty().Must(inputs => inputs is null || inputs.Length <= 128);
        RuleForEach(request => request.Inputs).NotNull().ChildRules(input =>
        {
            input.RuleFor(quote => quote.Instrument).IsInEnum();
            input.RuleFor(quote => quote.Rate).Must(double.IsFinite);
            input.RuleFor(quote => quote.TenorMonths).InclusiveBetween(1, 360);
            input.RuleFor(quote => quote.ForwardStartMonths).GreaterThanOrEqualTo(0)
                .LessThan(quote => quote.TenorMonths);
        });
    }
}

public sealed class TradeValidator : AbstractValidator<TradeRequest>
{
    public TradeValidator()
    {
        RuleFor(trade => trade.Name).NotEmpty().MaximumLength(200);
        RuleFor(trade => trade.Type).IsInEnum();
        RuleFor(trade => trade.Direction).IsInEnum();
        RuleFor(trade => trade.Notional).Must(double.IsFinite).GreaterThan(0);
        RuleFor(trade => trade.MaturityDate).GreaterThan(trade => trade.StartDate);
        RuleFor(trade => trade.FixedRate).Must(double.IsFinite);
        RuleFor(trade => trade.Strike).Must(double.IsFinite);
        RuleFor(trade => trade.NormalVolatility).Must(double.IsFinite).GreaterThanOrEqualTo(0);
        RuleFor(trade => trade.PortfolioId).Must(id => id is null || id != Guid.Empty);
    }
}

public sealed class SwapPricingValidator : AbstractValidator<SwapPricingRequest>
{
    public SwapPricingValidator()
    {
        RuleFor(request => request.SnapshotId).NotEmpty();
        RuleFor(request => request.Interpolation).IsInEnum();
        RuleFor(request => request.Trade).NotNull().ChildRules(trade =>
        {
            trade.RuleFor(terms => terms.Notional).Must(double.IsFinite).GreaterThan(0);
            trade.RuleFor(terms => terms.FixedRate).Must(double.IsFinite);
            trade.RuleFor(terms => terms.Direction).IsInEnum();
            trade.RuleFor(terms => terms.MaturityDate).GreaterThan(terms => terms.StartDate);
            trade.RuleFor(terms => terms.FixedFrequencyMonths).InclusiveBetween(1, 12);
            trade.RuleFor(terms => terms.FloatingFrequencyMonths).InclusiveBetween(1, 12);
            trade.RuleFor(terms => terms.FixedDayCount).IsInEnum();
        });
    }
}

public sealed class CapFloorPricingValidator : AbstractValidator<CapFloorPricingRequest>
{
    public CapFloorPricingValidator()
    {
        RuleFor(request => request.SnapshotId).NotEmpty();
        RuleFor(request => request.Interpolation).IsInEnum();
        RuleFor(request => request.NormalVolatility).Must(double.IsFinite).GreaterThanOrEqualTo(0);
        RuleFor(request => request.Trade).NotNull().ChildRules(trade =>
        {
            trade.RuleFor(terms => terms.Notional).Must(double.IsFinite).GreaterThan(0);
            trade.RuleFor(terms => terms.Strike).Must(double.IsFinite);
            trade.RuleFor(terms => terms.MaturityDate).GreaterThan(terms => terms.StartDate);
            trade.RuleFor(terms => terms.FrequencyMonths).InclusiveBetween(1, 12);
        });
        When(request => request.VolatilityByExpiry is not null, () =>
        {
            RuleFor(request => request.VolatilityByExpiry).NotEmpty();
            RuleForEach(request => request.VolatilityByExpiry).NotNull().ChildRules(point =>
            {
                point.RuleFor(node => node.ExpiryYears).Must(double.IsFinite).GreaterThanOrEqualTo(0);
                point.RuleFor(node => node.Volatility).Must(double.IsFinite).GreaterThanOrEqualTo(0);
            });
        });
    }
}
