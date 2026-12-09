<#
run-unity.ps1

Usage examples (PowerShell):
  # Use UNITY_PATH env var or pass -UnityPath
  .\run-unity.ps1 -RunEditModeTests
  .\run-unity.ps1 -UnityPath 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe' -RunEditModeTests
  # Playtest build: release build, smoke test, zip (Builds\rpg-game-<VERSION>-win64.zip)
  .\run-unity.ps1 -Build

What it does:
 - Detects Unity executable (ENV UNITY_PATH, then tries common Hub path using ProjectVersion)
 - Starts Unity in batchmode to cause a script compile and/or run tests
 - Runs EditMode and/or PlayMode tests if requested, writing results to TestResults/*.xml
 - Writes Unity log to TestResults/unity.log

Notes / assumptions:
 - Script is intended to live in the project root. It uses the ProjectSettings/ProjectVersion.txt to infer editor version.
 - You must have a licensed Unity Editor installed (or use Unity Hub with the version listed).
 - This script uses the Unity Test Runner CLI (-runTests). It assumes tests will be added under the project and that Unity will be able to compile them.

#>
param(
    [string] $UnityPath = $env:UNITY_PATH,
    [switch] $RunEditModeTests,
    [switch] $RunPlayModeTests,
    [switch] $ForceDetect,
    # Windows 64-bit release build of FirstCase -> Builds\rpg-game-<VERSION>-win64\, smoke-tested, zipped (#31).
    [switch] $Build,
    [int] $BuildTimeoutSeconds = 3600,
    [string] $ProjectPath = $(Split-Path -Parent $MyInvocation.MyCommand.Definition),
    [string] $TestResultsDir = "$PSScriptRoot\TestResults",
    [int] $TimeoutSeconds = 600
)

function Write-Log { param([string]$m) Write-Host "[run-unity] $m" }

# For -Build: the commit and the tracked files' state before Unity starts. Unity rewrites some settings files while it
# runs (URP assets, ProjectSettings), which must neither mark the build ".dirty" nor be left behind (#31).
function Get-ModifiedTrackedFiles {
    @(git -C $ProjectPath status --porcelain --untracked-files=no 2>$null | ForEach-Object { $_.Substring(3).Trim('"') })
}
$startCommit = $null
$startModified = @()
if ($Build) {
    $startCommit = (git -C $ProjectPath rev-parse --short HEAD 2>$null)
    $startModified = Get-ModifiedTrackedFiles
    if ($startCommit -and $startModified.Count -gt 0) { $startCommit = "$startCommit.dirty" }
}

# Read ProjectVersion to get editor version
$projectVersionFile = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
$editorVersion = $null
if (Test-Path $projectVersionFile) {
    $content = Get-Content -Path $projectVersionFile -Raw
    if ($content -match 'm_EditorVersion:\s*(.+)') { $editorVersion = $matches[1].Trim() }
}

Write-Log "Project path: $ProjectPath"
if ($editorVersion) { Write-Log "Project editor version: $editorVersion" } else { Write-Log "Could not find editor version in $projectVersionFile" }

function Find-UnityExecutable {
    param([string]$preferred)

    if ($preferred -and (Test-Path $preferred)) { return (Resolve-Path $preferred).Path }

    # Common Hub path
    if ($editorVersion) {
        $hubPath = "C:\\Program Files\\Unity\\Hub\\Editor\\$editorVersion\\Editor\\Unity.exe"
        if (Test-Path $hubPath) { return (Resolve-Path $hubPath).Path }
    }

    # Search Hub Editor directory for any version
    $hubEditorsRoot = 'C:\\Program Files\\Unity\\Hub\\Editor'
    if (Test-Path $hubEditorsRoot) {
        $candidates = Get-ChildItem -Path $hubEditorsRoot -Directory | Sort-Object Name -Descending
        foreach ($d in $candidates) {
            $cand = Join-Path $d.FullName 'Editor\Unity.exe'
            if (Test-Path $cand) { return (Resolve-Path $cand).Path }
        }
    }

    # Classic install locations
    $classic = 'C:\\Program Files\\Unity\\Editor\\Unity.exe'
    if (Test-Path $classic) { return (Resolve-Path $classic).Path }

    return $null
}

if (-not $UnityPath -or $ForceDetect) {
    $detected = Find-UnityExecutable -preferred $UnityPath
    if ($detected) { $UnityPath = $detected }
}

if (-not $UnityPath) {
    Write-Host "ERROR: Unity executable not found. Set environment variable UNITY_PATH or pass -UnityPath. Attempted to detect based on ProjectVersion and common install paths." -ForegroundColor Red
    exit 2
}

Write-Log "Using Unity executable: $UnityPath"

# Unity.exe is a GUI-subsystem executable: the call operator (&) returns immediately without waiting
# and $LASTEXITCODE stays empty. Start the process explicitly, wait for it, and return its exit code.
function Invoke-Unity {
    param([string[]] $UnityArgs, [int] $Timeout = $TimeoutSeconds)
    $quoted = $UnityArgs | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }
    $proc = Start-Process -FilePath $UnityPath -ArgumentList $quoted -PassThru -NoNewWindow
    $null = $proc.Handle # cache the handle so ExitCode is readable after exit
    if (-not $proc.WaitForExit($Timeout * 1000)) {
        Write-Log "Unity did not finish within $Timeout s; killing it."
        try { $proc.Kill() } catch {}
        return 124
    }
    return $proc.ExitCode
}


# Ensure test results dir
if (-not (Test-Path $TestResultsDir)) { New-Item -ItemType Directory -Path $TestResultsDir -Force | Out-Null }
$projectFullPath = (Resolve-Path $ProjectPath).Path

function Get-BaseArgs {
    param([string] $LogFile)
    return @('-batchmode', '-nographics', '-silent-crashes', '-projectPath', $projectFullPath, '-logFile', $LogFile)
}

# ---------- Playtest build (#31) ----------

# The Windows player module this project needs (Mono unless ProjectSettings sets IL2CPP for Standalone).
function Test-WindowsBuildSupport {
    $settings = Get-Content (Join-Path $ProjectPath 'ProjectSettings\ProjectSettings.asset') -Raw
    $il2cpp = $false
    if ($settings -match '(?m)^  scriptingBackend:[ \t]*\r?\n((?:    .*\r?\n)*)') { $il2cpp = $matches[1] -match 'Standalone:\s*1' }
    $backend = if ($il2cpp) { 'il2cpp' } else { 'mono' }
    $moduleName = if ($il2cpp) { 'Windows Build Support (IL2CPP)' } else { 'Windows Build Support (Mono)' }
    $editorDir = Split-Path -Parent $UnityPath
    $variation = Join-Path $editorDir "Data\PlaybackEngines\windowsstandalonesupport\Variations\win64_player_nondevelopment_$backend"
    if (Test-Path $variation) {
        Write-Log "$moduleName is installed."
        return $true
    }
    $version = if ($editorVersion) { $editorVersion } else { '(the project''s version)' }
    Write-Host "ERROR: $moduleName is not installed for Unity $version, so the Windows build can't be made." -ForegroundColor Red
    Write-Host "  Looked for: $variation" -ForegroundColor Red
    Write-Host "  Add it in Unity Hub > Installs > $version > (gear) Add modules > $moduleName, then run .\run-unity.ps1 -Build again." -ForegroundColor Red
    $cli = Get-Command unity -ErrorAction SilentlyContinue
    if ($cli) { Write-Host "  A 'unity' command is on your PATH ($($cli.Source)); if it is the Unity Hub CLI, it can add modules too (see its --help)." -ForegroundColor Red }
    return $false
}

# Starts the built exe in batch mode with -smoketest: it loads FirstCase, checks it, and quits (SmokeTest.cs).
function Invoke-SmokeTest {
    param([string] $Exe)
    $log = Join-Path $TestResultsDir 'smoke.log'
    if (Test-Path $log) { Remove-Item $log -Force }
    Write-Log "Smoke test: $Exe -batchmode -nographics -smoketest (log -> $log)"
    $proc = Start-Process -FilePath $Exe -ArgumentList @('-batchmode', '-nographics', '-smoketest', '-logFile', "`"$log`"") -PassThru -NoNewWindow `
        -RedirectStandardOutput (Join-Path $TestResultsDir 'smoke-stdout.txt')
    $null = $proc.Handle
    if (-not $proc.WaitForExit(120 * 1000)) {
        try { $proc.Kill() } catch {}
        Write-Host "ERROR: smoke test: the game did not quit within 120 s. See $log" -ForegroundColor Red
        return 1
    }
    $text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    $ok = $text -match '\[Smoke\] OK'
    $line = ($text -split "`r?`n" | Where-Object { $_ -match '\[Smoke\]' } | Select-Object -First 1)
    Write-Log "Smoke test exit code $($proc.ExitCode): $line"
    if ($proc.ExitCode -ne 0 -or -not $ok) {
        Write-Host "ERROR: smoke test failed. See $log" -ForegroundColor Red
        return 1
    }
    return 0
}

# The playtest logs' folder next to the exe (#8, PlaytestSession.GameLogsFolderName). Never packaged: a tester's zip must
# never contain someone else's logs, even if the staging copy was played with the log on before zipping.
$GameLogsFolderName = 'Game Logs'

# Zips $BuildDir as one top-level folder (its own name), leaving out any Game Logs folder.
function New-BuildZip {
    param([string]$BuildDir, [string]$Zip)
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $root = (Resolve-Path $BuildDir).Path.TrimEnd('\')
    $top = Split-Path $root -Leaf
    $archive = [System.IO.Compression.ZipFile]::Open($Zip, [System.IO.Compression.ZipArchiveMode]::Create)
    $skipped = 0
    try {
        foreach ($file in Get-ChildItem -Path $root -Recurse -File -Force) {
            $relative = $file.FullName.Substring($root.Length + 1)
            if (($relative -split '\\') -contains $GameLogsFolderName) { $skipped++; continue }
            $entry = "$top/" + ($relative -replace '\\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal)
        }
    } finally {
        $archive.Dispose()
    }
    if ($skipped -gt 0) { Write-Log "Left $skipped file(s) in '$GameLogsFolderName' out of the zip" }
}

function Invoke-Build {
    $versionFile = Join-Path $ProjectPath 'VERSION'
    if (-not (Test-Path $versionFile)) { Write-Host "ERROR: no VERSION file at $versionFile" -ForegroundColor Red; return 1 }
    $version = (Get-Content $versionFile -Raw).Trim()
    if (-not (Test-WindowsBuildSupport)) { return 3 }

    $name = "rpg-game-$version-win64"
    $buildsDir = Join-Path $projectFullPath 'Builds'
    $buildDir = Join-Path $buildsDir $name
    $zip = Join-Path $buildsDir "$name.zip"
    $logFile = Join-Path $TestResultsDir 'unity-build.log'
    Write-Log "Building $name (release). Log -> $logFile"
    Remove-Item (Join-Path $buildsDir 'last-build.txt') -ErrorAction SilentlyContinue
    $buildArgs = @('-executeMethod', 'RpgGame.Editor.BuildScript.BuildWindowsFromCommandLine')
    if ($startCommit) { $buildArgs += @('-buildCommit', $startCommit) }
    $rc = Invoke-Unity -UnityArgs ((Get-BaseArgs $logFile) + $buildArgs) -Timeout $BuildTimeoutSeconds

    # Settings files Unity rewrote during this run (they were unchanged before it): put them back.
    $touched = Get-ModifiedTrackedFiles | Where-Object { $startModified -notcontains $_ -and $_ -match '^(Assets/Settings|ProjectSettings)/' }
    foreach ($f in $touched) {
        git -C $ProjectPath checkout -- $f
        Write-Log "Discarded Unity's rewrite of $f"
    }
    # The build goes to a fresh staging folder (BuildScript.StagingFolder), named in Builds\last-build.txt, so a copy
    # someone is playing from an earlier build never blocks it.
    $lastBuild = Join-Path $buildsDir 'last-build.txt'
    if ($rc -eq 0 -and (Test-Path $lastBuild)) { $buildDir = (Get-Content $lastBuild -Raw).Trim() }
    $exe = Join-Path $buildDir 'rpg-game.exe'
    if ($rc -ne 0 -or -not (Test-Path $exe)) {
        Write-Host "ERROR: the build failed (Unity exit code $rc). See $logFile" -ForegroundColor Red
        Get-Content $logFile -ErrorAction SilentlyContinue | Where-Object { $_ -match '\[BuildScript\]|error CS' } | Select-Object -First 10 | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        return 1
    }
    $built = Get-Content $logFile | Where-Object { $_ -match '\[BuildScript\] Built version' } | Select-Object -First 1
    Write-Log $built

    if ((Invoke-SmokeTest $exe) -ne 0) { return 1 }

    if (Test-Path $zip) { Remove-Item $zip -Force }
    New-BuildZip -BuildDir $buildDir -Zip $zip   # one top-level folder: unzips into rpg-game-<version>-win64\
    $sizeMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
    Write-Log "Zip ready: $zip ($sizeMb MB)"
    return 0
}

if ($Build -and -not $RunEditModeTests -and -not $RunPlayModeTests) {
    exit (Invoke-Build)
}

# If no test flags provided, we still want to start Unity in batchmode to force a compile and then quit
if (-not $RunEditModeTests -and -not $RunPlayModeTests) {
    Write-Log "No test flags provided; launching Unity in batchmode to force script compilation and exit. Use -RunEditModeTests/-RunPlayModeTests to run tests."
    $logFile = Join-Path $TestResultsDir 'unity.log'
    $exitCode = Invoke-Unity ((Get-BaseArgs $logFile) + @('-quit'))
    Write-Log "Unity exited with code $exitCode. Log: $logFile"
    exit $exitCode
}

# Runs one test platform in its own Unity invocation and returns 0 only if a results file was written
# and reports no failures. Do NOT pass -quit with -runTests: Unity then quits before the tests run.
function Invoke-UnityTests {
    param([string] $Platform)
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $resultsFile = Join-Path $TestResultsDir "TestResults-$Platform-$stamp.xml"
    $logFile = Join-Path $TestResultsDir "unity-$Platform.log"
    Write-Log "Running $Platform tests. Results -> $resultsFile, log -> $logFile"
    $rc = Invoke-Unity ((Get-BaseArgs $logFile) + @('-runTests', '-testPlatform', $Platform, '-testResults', $resultsFile))
    Write-Log "Unity $Platform exit code: $rc"

    if (-not (Test-Path $resultsFile)) {
        Write-Host "ERROR: $Platform produced no results file - tests did not run (compile error?). See $logFile" -ForegroundColor Red
        return 1
    }
    $run = ([xml](Get-Content $resultsFile -Raw)).'test-run'
    Write-Log "$Platform result: $($run.result) - total $($run.total), passed $($run.passed), failed $($run.failed), skipped $($run.skipped)"
    if ([int]$run.failed -gt 0 -or $rc -ne 0) { return 1 }
    return 0
}

$overallExit = 0
if ($RunEditModeTests) { if ((Invoke-UnityTests 'EditMode') -ne 0) { $overallExit = 1 } }
if ($RunPlayModeTests) { if ((Invoke-UnityTests 'PlayMode') -ne 0) { $overallExit = 1 } }
if ($Build) {
    if ($overallExit -ne 0) { Write-Log "Tests failed: not building." }
    elseif ((Invoke-Build) -ne 0) { $overallExit = 1 }
}
Write-Log "Combined exit status: $overallExit. Logs and results are in: $TestResultsDir"
exit $overallExit
