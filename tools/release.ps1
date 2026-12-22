# Release in two steps. Nothing leaves the PC before the second one is confirmed.
#   release.ps1 patch|minor|major   raise the version, check, package, scan, commit and tag (local only)
#   release.ps1 publish             show what goes out, ask, then push master and the tag and create the GitHub release
#     -Confirmed                    skip the question: for an agent that already has the yes in its chat
# Extra strings that must never be published (serial numbers, names): work\private.txt, one per line, not in git.
param([Parameter(Mandatory)][ValidateSet('patch', 'minor', 'major', 'publish')][string]$Step, [switch]$Confirmed)
Set-Location (Split-Path $PSScriptRoot)
$repo = 'maihacke/tt-display'
$url = "https://github.com/$repo.git"
$project = "$PWD\src\ttdisplay.csproj"
$log = "$PWD\CHANGELOG.md"
$notes = "$PWD\work\release-notes.md"

function Stop-Release($why) { Write-Host "STOPPED: $why"; exit 1 }

function Get-Version { ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version }

# Looks at every line added since the last push and at every file in the zip. Returns the hits.
function Find-Private($zip) {
    $words = @($env:USERPROFILE, $env:USERPROFILE.Replace('\', '/'))
    if (Test-Path work\private.txt) { $words += Get-Content work\private.txt | Where-Object { $_.Trim() } }
    $pattern = (($words | ForEach-Object { [regex]::Escape($_) }) -join '|') +
               '|gh[pousr]_[A-Za-z0-9]{20,}|hf_[A-Za-z0-9]{20,}|BEGIN [A-Z ]*PRIVATE KEY|(password|passwd|api[_-]?key)\s*[=:]\s*\S{6,}'

    $remote = (git ls-remote $url refs/heads/main) -replace '\s.*'
    if ($LASTEXITCODE) { Stop-Release "cannot read $url" }
    $range = 'HEAD'                                             # unknown remote state: the whole history
    if ($remote) { git cat-file -e "$remote^{commit}" 2>$null; if (-not $LASTEXITCODE) { $range = "$remote..HEAD" } }
    $added = @(git log -p --no-color $range) + @(git diff --no-color HEAD) | Where-Object { $_ -match '^\+' }
    $added | Where-Object { $_ -match $pattern } | ForEach-Object { "history: $_" }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead("$PWD\$zip")
    try {
        foreach ($entry in $archive.Entries) {
            $bytes = New-Object IO.MemoryStream
            $stream = $entry.Open(); $stream.CopyTo($bytes); $stream.Dispose()
            $data = $bytes.ToArray()
            $texts = [Text.Encoding]::GetEncoding(28591).GetString($data), [Text.Encoding]::Unicode.GetString($data)
            foreach ($text in $texts) {
                $m = [regex]::Match($text, $pattern, 'IgnoreCase')
                if ($m.Success) { "$zip $($entry.FullName): $($m.Value)" }
            }
        }
    }
    finally { $archive.Dispose() }
}

if (git status --porcelain) { Stop-Release 'there are uncommitted changes' }
if ((git branch --show-current) -ne 'master') { Stop-Release 'not on master' }

if ($Step -ne 'publish') {
    $old = [version](Get-Version)
    $version = switch ($Step) {
        'major' { "$($old.Major + 1).0.0" }
        'minor' { "$($old.Major).$($old.Minor + 1).0" }
        'patch' { "$($old.Major).$($old.Minor).$($old.Build + 1)" }
    }
    $tag = "v$version"
    if (git tag -l $tag) { Stop-Release "tag $tag already exists" }

    $changes = [IO.File]::ReadAllText($log)
    $section = [regex]::Match($changes, '(?ms)^## Unreleased\r?\n(.*?)(?=^## |\z)')
    if (-not $section.Groups[1].Value.Trim()) { Stop-Release 'CHANGELOG.md has nothing under "## Unreleased"' }

    $done = $false
    try {
        [IO.File]::WriteAllText($project, ([IO.File]::ReadAllText($project) -replace '<Version>[^<]*</Version>', "<Version>$version</Version>"))
        [IO.File]::WriteAllText($log, ($changes -replace '(?m)^## Unreleased', "## $version - $(Get-Date -Format yyyy-MM-dd)"))

        powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa.ps1
        if ($LASTEXITCODE) { Stop-Release 'automated checks failed' }
        powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1
        $zip = "ttdisplay-$version.zip"
        if ($LASTEXITCODE -or -not (Test-Path $zip)) { Stop-Release 'packaging failed' }

        $hits = @(Find-Private $zip)
        if ($hits) { $hits | Select-Object -First 20 | Write-Host; Stop-Release 'private content found' }

        New-Item -ItemType Directory -Force work | Out-Null
        [IO.File]::WriteAllText($notes, $section.Groups[1].Value.Trim() + "`n")
        git commit -q -m "Release $version" -- $project $log
        if ($LASTEXITCODE) { Stop-Release 'commit failed' }
        git tag -a $tag -m "Release $version"
        if ($LASTEXITCODE) { Stop-Release 'tag failed' }
        $done = $true
    }
    finally { if (-not $done) { git checkout -q -- $project $log } }

    Write-Host "`nPrepared $tag, nothing published. Scan of new commits and $zip`: nothing private found."
    Write-Host "Release notes:`n$(Get-Content $notes -Raw)"
    Write-Host "Publish with: tools\release.ps1 publish      (undo: git tag -d $tag; git reset --hard HEAD~1)"
    return
}

$version = Get-Version
$tag = "v$version"
$zip = "ttdisplay-$version.zip"
if ((git rev-list -n 1 $tag 2>$null) -ne (git rev-parse HEAD)) { Stop-Release "$tag is not the current commit; prepare the release first" }
if (-not (Test-Path $zip) -or -not (Test-Path $notes)) { Stop-Release "$zip or the release notes are missing" }
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (-not $gh) { $gh = "$env:ProgramFiles\GitHub CLI\gh.exe" }
$visibility = & $gh api "repos/$repo" --jq .visibility
if ($LASTEXITCODE) { Stop-Release "cannot reach $repo with gh" }
$hits = @(Find-Private $zip)
if ($hits) { $hits | Select-Object -First 20 | Write-Host; Stop-Release 'private content found' }

Write-Host "To $repo ($visibility): master and tag $tag, and a release with $zip"
Write-Host (Get-Content $notes -Raw)
if (-not $Confirmed -and (Read-Host 'Type yes to publish') -ne 'yes') { Stop-Release 'not confirmed, nothing published' }

git push --atomic $url master:main "refs/tags/$tag"
if ($LASTEXITCODE) { Stop-Release 'push failed, nothing released' }
& $gh release create $tag $zip --repo $repo --verify-tag --title "TT Display $version" --notes-file $notes
if ($LASTEXITCODE) { Stop-Release "pushed, but the release was not created; run: gh release create $tag $zip --repo $repo --notes-file $notes" }
