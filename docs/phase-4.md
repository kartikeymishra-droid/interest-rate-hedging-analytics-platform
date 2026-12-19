# Phase 4: swaps and curve risk

The swap is fixed versus compounded SOFR, with configurable fixed and floating frequencies, no floating spread, no principal exchange, and zero payment lag. Fixed accrual defaults to ACT/360; US 30/360 is also supported. The floating schedule uses ACT/360. Schedules retain contractual maturities before adjusting payment dates.

For fixed annuity `A = sum(alpha_i * DF(payment_i))`, the fixed leg PV is `notional * fixedRate * A`. A future overnight-compounded floating accrual projects as `DF(start)/DF(end) - 1`. With payment at accrual end, discounted accruals telescope to `DF(effective) - DF(maturity)`. The floating PV is notional times that sum. Par fixed rate is floating unit PV divided by A. Receiver-fixed NPV is fixed PV minus floating PV; payer-fixed reverses that sign. Leg PVs are reported before applying pay/receive direction; a negative contractual fixed rate can make the fixed leg PV negative.

The first implementation prices only unseasoned swaps: effective date must be at or after curve valuation. Seasoned overnight accruals require historical fixings, which the current market inputs do not contain. Such trades are rejected rather than priced using invented fixings. Curve-horizon validation prevents extrapolation.

Risk bumps the actual input quotes, then rebuilds the full curve under the original interpolation method. Both discounting and projection therefore move together. DV01 is `(PV(all quotes - 1bp) - PV(all quotes + 1bp))/2`, in currency per basis point. This sign convention makes receiver-fixed swap DV01 positive and payer-fixed negative in ordinary positive-rate conditions. Each key rate applies the same central difference to just one quote. Their sum approximates parallel DV01; finite bumps leave small higher-order differences.

`RateRiskCalculator` accepts a pricing function and can also serve cap/floor and portfolio pricing. The base curve must reprice its supplied market inputs, preventing sensitivities against a mismatched cached snapshot.

Tests check zero NPV at par, pay/receive symmetry, DV01 signs, the sum of key rates, floating-leg telescoping for forward-starting trades, notional scaling, and invalid trade terms. All 39 solution tests passed.

Run `dotnet test HedgingPlatform.sln -c Release`.
