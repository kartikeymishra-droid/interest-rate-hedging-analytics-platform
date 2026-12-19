# Phase 3: SOFR curve calibration

`DiscountCurve` is immutable, with DF(valuation date) = 1. Zero rates are continuously compounded ACT/365F: `z(t) = -ln(DF(t))/t`. Simple ACT/360 forwards use `(DF(start)/DF(end) - 1)/accrual`. Dates before valuation or after the last pillar are rejected rather than silently extrapolated.

Log-linear interpolation operates on `ln(DF)`; this makes instantaneous forwards constant between pillars. Linear-zero interpolation linearly interpolates the continuous zero rates instead. Between valuation and the first pillar both methods use the first pillar's constant zero rate.

Calibration inputs are valuation-start deposits, futures-style forward rates with explicit forward-start months, and annual-pay OIS par rates. Quotes are decimal rates, not percentages or exchange futures prices. Futures-style inputs are treated as forwards without convexity adjustments; true futures convexity requires an additional stochastic-rate model. The simplified OIS has ACT/360 annual fixed coupons, modified-following dates, zero payment lag, and no lookback or observation shift. A deposit satisfies `DF(start) = (1 + rate * accrual) DF(end)`. A spot OIS satisfies `1 - DF(end) = parRate * sum(accrual_i * DF(payment_i))`. The floating leg telescopes under single-curve overnight compounding.

Each new maturity contributes one unknown discount factor. Bisection solves its normalized instrument PV in log-discount space, using the selected interpolation inside the objective. This matters when an OIS has intermediate coupons between widely spaced pillars. A log-space solve guarantees positive discounts. The solver uses a normalized PV tolerance of 1e-13 and rejects inputs with no bracketed root. Input quotes must have strictly increasing adjusted maturities.

The coupon schedule uses contractual tenor dates; only resulting cashflow dates are adjusted. Using an already-adjusted maturity as a contractual anchor can create a spurious final stub when a nominal coupon date falls on a weekend. The multi-year calibration tests exercise this case.

Tests independently check interpolation values, forward discount ratios, invalid quotes, duplicate maturities, negative-rate discounts, and calibration repricing for a 1M–30Y strip under both interpolation methods to better than 1e-8 in rate. Decreasing discounts are verified for the positive-rate strip; negative rates are allowed to produce discounts above one.

Run `dotnet test HedgingPlatform.sln -c Release`. All 34 solution tests passed at this phase. Pricing is deterministic and has no I/O or framework dependencies.
