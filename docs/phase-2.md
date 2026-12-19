# Phase 2: dates, day counts, and schedules

ACT/360 is actual elapsed calendar days divided by 360. US 30/360 uses `360(Y2-Y1) + 30(M2-M1) + (D2-D1)`, divided by 360, with US bond-basis adjustments for the 31st and end of February. This is the US convention, not European 30E/360. Reversed accruals are rejected; equal dates have zero accrual.

The simple calendar uses US federal holidays and weekend observations, including Juneteenth from 2021. It checks next year's New Year because Saturday January 1 is observed on December 31. This is an explicit simplified calendar, not a complete SOFR trading, fixing, or publication calendar; it omits ad hoc closures and exchange-specific rules.

Modified following first advances to a business day. If that crosses a month boundary, it instead moves backward from the original date. Schedule generation anchors each monthly step to the original effective date to prevent February from permanently shifting later coupons. End-of-month is preserved by default. A non-integral final interval is a short final stub. Both accrual boundaries are adjusted; payment occurs at the adjusted end with zero lag. Fixed and floating legs can use different frequencies and day counts through the same generator.

Tests cover leap days, US 30/360 February rules, observed holidays across years, modified-following month boundaries, anchored monthly schedules, final stubs, and invalid inputs. Tests were written and run before the implementation; the first run failed on the missing domain types.

Run `dotnet test tests/Hedging.Domain.Tests -c Release` to verify the conventions.
