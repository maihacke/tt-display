# Builds and packs ttdisplay-<version>.zip: app\, setup.ps1 and the notes.
$root = Split-Path $PSScriptRoot
Set-Location $root
$version = ([xml](Get-Content src\ttdisplay.csproj -Raw)).Project.PropertyGroup.Version
& "$PSScriptRoot\build.ps1"
if ($LASTEXITCODE -ne 0) { throw 'build failed - close a running ttdisplay (and its settings window) first' }
$stage = "work\package"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\app" | Out-Null
Copy-Item dist\* "$stage\app" -Recurse -Exclude *.pdb
Copy-Item tools\setup.ps1, README.md, LICENSE, THIRD-PARTY.md, CHANGELOG.md $stage
Copy-Item licenses $stage -Recurse
New-Item -ItemType Directory -Force "$stage\docs" | Out-Null
Copy-Item docs\designs.png "$stage\docs"     # the picture in the README
Remove-Item "ttdisplay-$version.zip" -ErrorAction SilentlyContinue
Compress-Archive "$stage\*" "ttdisplay-$version.zip"
Get-Item "ttdisplay-$version.zip" | ForEach-Object { "$($_.Name)  $([math]::Round($_.Length/1MB,1)) MB" }
