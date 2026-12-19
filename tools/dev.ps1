param([switch]$Backend)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    $dockerBin = Join-Path $env:LOCALAPPDATA 'Programs\DockerDesktop\resources\bin'
    if (Test-Path -LiteralPath (Join-Path $dockerBin 'docker.exe')) { $env:PATH = $dockerBin + ';' + $env:PATH }
    if (!(Test-Path -LiteralPath '.env')) {
        $randomBytes = New-Object byte[] 24
        $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $generator.GetBytes($randomBytes) } finally { $generator.Dispose() }
        $databasePassword = [Convert]::ToBase64String($randomBytes) + 'aA1!'
        [IO.File]::WriteAllText((Join-Path $projectRoot '.env'), ('SQL_SA_PASSWORD=' + $databasePassword + [Environment]::NewLine))
    }
    if ($Backend) {
        docker.exe compose up -d --wait sqlserver redis
        if ($LASTEXITCODE -ne 0) { throw 'Database/cache startup failed.' }
        $passwordLine = Get-Content -LiteralPath '.env' | Where-Object { $_ -match '^SQL_SA_PASSWORD=' } | Select-Object -First 1
        if (!$passwordLine) { throw 'Set SQL_SA_PASSWORD in the untracked .env file.' }
        $databasePassword = $passwordLine.Substring('SQL_SA_PASSWORD='.Length)
        $env:ConnectionStrings__Database = 'Server=localhost,1433;Database=Hedging;User Id=sa;Password=' + $databasePassword + ';TrustServerCertificate=True'
        $env:ConnectionStrings__Redis = 'localhost:6379'
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        dotnet run --project src/Hedging.Api --no-launch-profile --urls http://localhost:5080
        if ($LASTEXITCODE -ne 0) { throw 'API exited with an error.' }
    }
    else {
        docker.exe compose up --build -d --wait
        if ($LASTEXITCODE -ne 0) { throw 'Platform startup failed.' }
        Write-Output 'Dashboard: http://localhost:5173'
        Write-Output 'API: http://localhost:5080/api/v1'
    }
}
finally { Pop-Location }
