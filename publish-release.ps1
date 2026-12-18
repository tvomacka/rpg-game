<#
publish-release.ps1 - tag a tested playtest build and publish it as a GitHub Release (#31).

Run it only after the zip from `.\run-unity.ps1 -Build` has been played and approved. See Docs/Releasing.md.

  .\publish-release.ps1 -WhatIf        # check everything, change nothing
  .\publish-release.ps1                # asks before it tags, pushes and publishes
  .\publish-release.ps1 -Prerelease    # mark the GitHub Release as a pre-release

What it checks first (and stops if any fails):
 - VERSION holds a plain major.minor.patch number; the tag v<VERSION> doesn't exist yet, locally or on origin.
 - CHANGELOG.md has a dated "## [<VERSION>] - YYYY-MM-DD" entry (not "Unreleased").
 - The working tree is clean, HEAD is main and equals origin/main.
 - Builds\rpg-game-<VERSION>-win64.zip exists, and the build it was zipped from (Builds\last-build.txt, a folder under Builds\staging\) was made from
   HEAD with no uncommitted changes (its HOW-TO-PLAY.txt says "version <VERSION>+<HEAD's short hash>").
Then: an annotated tag v<VERSION> on HEAD, pushed to origin, and a GitHub Release with the zip and the changelog entry.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [switch] $Prerelease,
    [string] $Repo = 'tvomacka/rpg-game'
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Stop-Release { param([string] $Why) Write-Host "STOP: $Why" -ForegroundColor Red; exit 1 }

# Runs a git or gh command and stops the release if its exit code isn't 0. The exit code decides, not stderr: git
# writes normal progress there ("To ...", "[new tag]"), and Windows PowerShell 5.1 turns stderr into an error that
# 'Stop' makes fatal whenever the output is captured (ISE, VS Code, *> log.txt), so the script used to stop right
# after pushing the tag (#42). Stderr lines are still shown, as plain text; stdout is returned.
function Invoke-Native {
    param([scriptblock] $Command, [string] $IfFailed)
    $ErrorActionPreference = 'Continue'
    & $Command 2>&1 | ForEach-Object { if ($_ -is [System.Management.Automation.ErrorRecord]) { Write-Host $_.Exception.Message } else { $_ } }
    if ($LASTEXITCODE -ne 0) { Stop-Release "'$($Command.ToString().Trim())' failed with exit code $LASTEXITCODE. $IfFailed" }
}

$version = (Get-Content VERSION -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { Stop-Release "VERSION must be a plain major.minor.patch number, not '$version'." }
$tag = "v$version"
$name = "rpg-game-$version-win64"
$zip = Join-Path $PSScriptRoot "Builds\$name.zip"

# The changelog entry, which becomes the release notes.
$changelog = Get-Content CHANGELOG.md -Raw
$entry = [regex]::Match($changelog, "(?ms)^## \[$([regex]::Escape($version))\] - (\d{4}-\d{2}-\d{2})\s*\r?\n(.*?)(?=^## \[|\z)")
if (-not $entry.Success) { Stop-Release "CHANGELOG.md has no dated entry '## [$version] - YYYY-MM-DD' (replace 'Unreleased' with the release date and commit it)." }
$notes = $entry.Groups[2].Value.Trim()

# The repository: clean, on main, up to date with origin.
Invoke-Native { git fetch origin --tags --quiet }
if (Invoke-Native { git status --porcelain }) { Stop-Release 'The working tree has uncommitted changes.' }
$branch = (Invoke-Native { git rev-parse --abbrev-ref HEAD }).Trim()
if ($branch -ne 'main') { Stop-Release "HEAD is '$branch', not main." }
$head = (Invoke-Native { git rev-parse HEAD }).Trim()
if ($head -ne (Invoke-Native { git rev-parse origin/main }).Trim()) { Stop-Release 'main is not the same as origin/main (pull or push first).' }
if (Invoke-Native { git tag --list $tag }) { Stop-Release "The tag $tag already exists locally." }
if (Invoke-Native { git ls-remote --tags origin "refs/tags/$tag" }) { Stop-Release "The tag $tag already exists on origin." }

# The build: zipped, and made from exactly this commit.
if (-not (Test-Path $zip)) { Stop-Release "No $zip. Run .\run-unity.ps1 -Build first." }
$short = (Invoke-Native { git rev-parse --short HEAD }).Trim()
$lastBuild = Join-Path $PSScriptRoot 'Builds\last-build.txt'   # the staging folder the zip was made from
$howTo = if (Test-Path $lastBuild) { Join-Path (Get-Content $lastBuild -Raw).Trim() 'HOW-TO-PLAY.txt' } else { '' }
$built = if (Test-Path $howTo) { [regex]::Match((Get-Content $howTo -Raw), 'version (\S+)').Groups[1].Value } else { '' }
if ($built -ne "$version+$short") { Stop-Release "The build is version '$built', not $version+$short (HEAD). Rebuild from a clean main with .\run-unity.ps1 -Build." }
# A tester's zip never contains someone's playtest logs (#8: the Game Logs folder next to the exe).
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try { $logs = @($archive.Entries | Where-Object { $_.FullName -match '(^|/)Game Logs/' }) } finally { $archive.Dispose() }
if ($logs.Count -gt 0) { Stop-Release "$zip contains a Game Logs folder ($($logs.Count) files). Rebuild with .\run-unity.ps1 -Build." }

Write-Host "Ready: tag $tag on $short, release '$name' with $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)."
Write-Host "Release notes:`n$notes`n"

if ($PSCmdlet.ShouldProcess("$Repo", "Tag $tag, push it, and publish the GitHub Release with $name.zip")) {
    Invoke-Native { git tag -a $tag -m "rpg-game $version" }
    Invoke-Native { git push origin $tag } "The tag $tag exists locally only; remove it with: git tag -d $tag"
    $notesFile = Join-Path ([IO.Path]::GetTempPath()) "rpg-game-$version-notes.md"
    Set-Content -Path $notesFile -Value $notes -Encoding utf8
    $ghArgs = @('release', 'create', $tag, $zip, '--repo', $Repo, '--title', "rpg-game $version", '--notes-file', $notesFile, '--verify-tag')
    if ($Prerelease) { $ghArgs += '--prerelease' }
    # The retry command must paste into PowerShell as is: quote what has spaces or special characters, literally.
    $retry = ($ghArgs | ForEach-Object { if ($_ -match '^[\w./:\\-]+$') { $_ } else { "'" + ($_ -replace "'", "''") + "'" } }) -join ' '
    Invoke-Native { gh @ghArgs } "The tag $tag is pushed; fix the problem and run: gh $retry"
    Remove-Item $notesFile -ErrorAction SilentlyContinue
    Write-Host "Published: https://github.com/$Repo/releases/tag/$tag" -ForegroundColor Green
}
