param([string]$BaseUrl='http://localhost:5173')
$ErrorActionPreference='Stop'
function Price([string]$kind,[double]$rate,[double]$vol=0.01){
 $trade=@{notional=1000000;startDate='2025-04-02';maturityDate='2030-01-02'}
 if($kind -eq 'swap'){$trade.fixedRate=$rate;$trade.direction='payFixed'}else{$trade.strike=$rate;$trade.isCap=$true}
 $body=@{snapshotId='10000000-0000-0000-0000-000000000001';interpolation='logLinearDiscount';trade=$trade;normalVolatility=$vol}
 Invoke-RestMethod "$BaseUrl/api/v1/pricing/$kind" -Method Post -ContentType 'application/json' -Body ($body|ConvertTo-Json -Depth 4)
}
$low=Price 'swap' 0.04
if($low.cashflows.Count -lt 2){throw 'Swap payment trace is missing.'}
$fixedTotal=($low.cashflows | Where-Object leg -eq 'fixed' | Measure-Object presentValue -Sum).Sum
$floatingTotal=($low.cashflows | Where-Object leg -eq 'floating' | Measure-Object presentValue -Sum).Sum
if([Math]::Abs($fixedTotal-$low.fixedLegPv) -gt 0.000001 -or [Math]::Abs($floatingTotal-$low.floatingLegPv) -gt 0.000001){throw 'Cash-flow trace does not reconcile to leg PVs.'}
$high=Price 'swap' 0.0425
if($high.npv -ge $low.npv){throw 'A higher payer fixed rate must reduce value.'}
if([Math]::Abs($low.npv-($low.floatingLegPv-$low.fixedLegPv)) -gt 0.000001){throw 'Payer leg decomposition does not match NPV.'}
$cap=Price 'capfloor' 0.04 0.005
if ($cap.optionlets.Count -lt 1) { throw 'Cap optionlet trace is missing.' }
$premiumSum=($cap.optionlets | Measure-Object price -Sum).Sum
$vegaSum=($cap.optionlets | Measure-Object vega -Sum).Sum
if ([Math]::Abs($premiumSum-$cap.price) -gt 0.000001 -or [Math]::Abs($vegaSum-$cap.vega) -gt 0.000001) { throw 'Optionlet trace does not reconcile to premium and vega.' }
$volatileCap=Price 'capfloor' 0.04 0.015
if($volatileCap.price -le $cap.price){throw 'Increasing volatility should increase the cap premium.'}
$highStrike=Price 'capfloor' 0.05 0.005
if($highStrike.price -ge $cap.price){throw 'Increasing cap strike should reduce premium.'}
foreach($rate in @(0.03,0.035,0.0375,0.04,0.0425,0.045,0.05)){
 $point=Price 'swap' $rate
 if([double]::IsNaN($point.npv) -or [double]::IsInfinity($point.npv)){throw 'Sweep returned nonfinite value.'}
}
Write-Output 'PASS: lab payment/optionlet traces, payer direction, leg decomposition, volatility response, cap strike response, and seven-point fixed-rate sweep.'
