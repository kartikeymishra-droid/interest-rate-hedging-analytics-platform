$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
node (Join-Path $root 'web/scripts/export-sources.mjs')
if ($LASTEXITCODE -ne 0) { throw 'Source export failed.' }
