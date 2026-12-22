# Automated checks. Never writes to the display. -Load also runs the load test against the deployed, running tool.
param([switch]$Load)
Set-Location (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force work | Out-Null
$failed = @()
function Check($name, [scriptblock]$run) {
    Write-Host "== $name"
    $out = & $run 2>&1 | Out-String
    $ok = $LASTEXITCODE -eq 0
    Write-Host $out.Trim()
    if (-not $ok) { $script:failed += $name }
}
Check 'build'   { dotnet build src -c Release -v quiet --nologo }
Check 'render'  { Remove-Item work\qa-preview*.jpg -ErrorAction SilentlyContinue
                  foreach ($d in 'silk', 'gauge', 'dial', 'arcs', 'bars', 'gif', 'reactor', 'aquarium', 'synthwave', 'warp', 'pulse', 'christmas', 'halo', 'orbit', 'loop') {
                      dotnet run --project src -c Release --no-build -- --design $d --preview "$PWD\work\qa-preview-$d.jpg" }
                  if (@(Get-ChildItem work\qa-preview*.jpg).Count -ne 15) { cmd /c exit 1 } }
Check 'no jump (S7)' { $r = python tools\jumptest.py; $r
                  if ("$r" -match 'same temperature ([\d.]+), \+0\.4 degrees ([\d.]+)' -and [double]$matches[2] -lt 1.5 * [double]$matches[1]) { cmd /c exit 0 } else { cmd /c exit 1 } }
if ($Load) {
    Check 'load (S6)' { $r = powershell -NoProfile -ExecutionPolicy Bypass -File tools\loadtest.ps1 -Priority High; $r
                  if ("$r" -match '-> PASS') { cmd /c exit 0 } else { cmd /c exit 1 } }
}
if ($failed) { Write-Host "FAILED: $($failed -join ', ')"; exit 1 }
Write-Host 'all automated checks passed'
