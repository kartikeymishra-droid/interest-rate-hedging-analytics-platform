param([string]$BaseUrl = 'http://localhost:5173')
$ErrorActionPreference = 'Stop'
$portfolio = '20000000-0000-0000-0000-000000000001'
$snapshot = '10000000-0000-0000-0000-000000000001'
$page = Invoke-WebRequest $BaseUrl -UseBasicParsing
if ($page.StatusCode -ne 200 -or $page.Content -notmatch '/assets/.*\.js') { throw 'Dashboard assets are missing.' }
$asset = [regex]::Match($page.Content, 'src="([^"]+\.js)"').Groups[1].Value
if ((Invoke-WebRequest ($BaseUrl + $asset) -UseBasicParsing).StatusCode -ne 200) { throw 'Dashboard JavaScript failed to load.' }
foreach ($match in [regex]::Matches($page.Content, '(?:src|href)="(/assets/[^"]+)"')) {
    if ((Invoke-WebRequest ($BaseUrl + $match.Groups[1].Value) -UseBasicParsing).StatusCode -ne 200) { throw 'A production asset failed to load.' }
}
Invoke-RestMethod "$BaseUrl/health" | Out-Null
foreach ($method in @('logLinearDiscount', 'linearZero')) {
    $curve = Invoke-RestMethod "$BaseUrl/api/v1/curves/$snapshot`?interpolation=$method"
    if ($curve.points.Count -lt 12) { throw 'Curve points are missing.' }
    $beforeRevision = $curve.revision
    $beforeQuote = $curve.inputs[0].rate
    $inputs = @($curve.inputs | ForEach-Object { @{instrument=$_.instrument;tenorMonths=$_.tenorMonths;rate=$_.rate+.0025;forwardStartMonths=$_.forwardStartMonths} })
    $previewBody = @{snapshotId=$snapshot;name='Smoke preview';valuationDate=$curve.valuationDate;inputs=$inputs;interpolation=$method} | ConvertTo-Json -Depth 5
    $preview = Invoke-RestMethod "$BaseUrl/api/v1/curves/preview" -Method Post -ContentType 'application/json' -Body $previewBody
    if ($preview.revision -ne 0 -or [Math]::Abs($preview.inputs[0].rate-$beforeQuote-.0025) -gt 0.0000001) { throw 'Preview does not reflect the draft.' }
    $after = Invoke-RestMethod "$BaseUrl/api/v1/curves/$snapshot`?interpolation=$method"
    if ($after.revision -ne $beforeRevision -or $after.inputs[0].rate -ne $beforeQuote) { throw 'Preview changed saved market data.' }
    $risk = Invoke-RestMethod "$BaseUrl/api/v1/portfolios/$portfolio/risk?interpolation=$method"
    if ($risk.trades.Count -lt 1 -or $risk.keyRates.Count -lt 1) { throw 'Portfolio analytics are missing.' }
    $context = @{snapshotId=$snapshot;interpolation=$method}
    $scenario = Invoke-RestMethod "$BaseUrl/api/v1/portfolios/$portfolio/scenario" -Method Post -ContentType 'application/json' -Body (@{snapshotId=$snapshot;interpolation=$method;kind='parallel';magnitudeBasisPoints=0} | ConvertTo-Json)
    if ([Math]::Abs($scenario.pnl) -gt 0.000001) { throw 'Zero shock changed portfolio value.' }
    $hedge = Invoke-RestMethod "$BaseUrl/api/v1/portfolios/$portfolio/hedge" -Method Post -ContentType 'application/json' -Body (@{snapshotId=$snapshot;interpolation=$method;tenorMonths=@(24,60,120)} | ConvertTo-Json)
    if ($hedge.residualNorm -gt $hedge.initialNorm + 0.000001) { throw 'Hedge increased risk.' }
}
Write-Output 'PASS: dashboard HTML and JavaScript, health, non-persistent curve previews, portfolio risk, zero-shock scenarios, and hedge risk reduction through the web proxy under both interpolation methods.'
