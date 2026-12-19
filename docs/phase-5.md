# Phase 5: Bachelier caps and floors

Each cap/floor is decomposed into ACT/360 quarterly optionlets with modified-following cashflow dates and payment at accrual end. The forward comes from the single SOFR discount curve. The normal model uses accrual-start option expiry measured on ACT/365F, making an optionlet starting today deterministic. This is a forward-rate caplet convention, not a stochastic in-arrears overnight-option model. No extra overnight volatility or convexity adjustment is invented.

For forward F, strike K, normal volatility sigma, expiry T, and `d = (F-K)/(sigma sqrt(T))`, a caplet value is `N alpha DF [(F-K) Phi(d) + sigma sqrt(T) phi(d)]`. A floorlet changes the payoff direction and uses Phi(-d). Negative forwards and strikes are valid. At zero volatility or zero expiry, value reduces to discounted intrinsic value.

Vega is `N alpha DF sqrt(T) phi(d) * 0.0001`, reported in currency per one normal-volatility basis point. A normal vol of 0.01 means 100 normal basis points per square root year. At zero vol and exactly at the money, vega is the right-hand limit; at immediate expiry it is zero. A term structure uses linear-in-expiry vol interpolation with flat endpoint extrapolation. Aggregate vega is the sensitivity to a parallel increase in all vol nodes.

The standard-normal CDF integrates its density with adaptive Simpson quadrature. Integrating the tail directly preserves small negative-tail probabilities. Richardson correction controls numerical error; a depth limit causes an explicit convergence failure. The omitted tail beyond 12 standard deviations is below 2e-33. This avoids an external numerical dependency in Domain.

The hand-check uses F=0.05, K=0.04, sigma=0.01, T=1, N=1,000,000, alpha=0.25, and DF=0.95. Here d=1; Phi(1)=0.8413447460685429 and phi(1)=0.24197072451914337. Price is 2572.874242645755 and vega per normal bp is 5.746804707329655. Another reference is the at-the-money formula `N alpha DF sigma sqrt(T) / sqrt(2 pi)`.

Cap-floor parity is `cap - floor = sum(N alpha DF (F-K))`, independent of volatility. Tests verify this both optionlet-by-optionlet and for an entire strip, including negative forwards. Analytic vega is checked against a finite difference. DV01 uses the shared quote-bumping risk engine with normal volatility held fixed. Trade-level price/vega and rate risk are separate results so pricing code does not recursively calculate its own risk.

All 48 solution tests passed. Run `dotnet test HedgingPlatform.sln -c Release`.
