# Phase 8: hedges and scenarios

Hedging minimizes `||portfolio key-rate DV01 + H * w||₂`, where each column of H is the recalibrated quote-risk vector of a one-million-notional par payer swap at a selected tenor. The resulting weights are converted to nonnegative notionals and explicit pay/receive directions. Hedging returns recommendations only; it never books or executes trades.

The solver uses column-pivoted, twice-orthogonalized modified Gram-Schmidt QR and back substitution. It avoids normal equations, which square the condition number. A relative rank threshold of 1e-10 rejects dependent hedge columns rather than returning unstable enormous notionals. Selected tenors must be distinct and inside the calibrated horizon. With fewer hedge instruments than risk buckets, exact neutralization may be impossible; the response includes every residual bucket and before/after L2 norms.

Parallel scenarios shift every input quote by the requested number of basis points. A steepener lowers the shortest quote and raises the longest by the specified magnitude, interpolating the shock linearly by tenor months. A flattener reverses this shape. Custom scenarios require one finite basis-point value per original curve input. The engine recalibrates under the original interpolation method; it does not directly alter zero rates or discount factors.

Trade terms and normal volatilities remain fixed during scenarios. P&L is shocked NPV minus base NPV. One shocked curve serves all trades. The response reports base, shocked, and P&L values by trade and portfolio.

Tests cover exact and partial hedge fits, column pivoting, residual reporting, rank rejection, zero-shock identity, and steepener endpoint quotes. HTTP tests confirm hedge risk reduction and zero-shock P&L for all ten seeded trades.

POST /api/v1/portfolios/{id}/hedge accepts tenorMonths such as [24,60,120]. POST /api/v1/portfolios/{id}/scenario accepts kind, magnitudeBasisPoints, and optional customBasisPoints. Both accept snapshotId and interpolation. Run `dotnet test HedgingPlatform.sln -c Release` with Docker running.
