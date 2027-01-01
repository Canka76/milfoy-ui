<#
.SYNOPSIS
    Automated dual-agent trial runner for Milfoy UI Diagnostic Benchmark Lab.

.DESCRIPTION
    Orchestrates headless synthetic UI challenge generation, collects
    dual-agent diagnostic trials (Milfoy-equipped agent vs Baseline agent), evaluates
    classification accuracy (TP/FP/FN, precision, recall, F1) and token efficiency,
    and exports benchmark-report.md and benchmark-report.csv.

.PARAMETER Preset
    Preset configuration (CleanReference, CasualHud, DeepProduction, ChaoticStress).
    Default: CasualHud.

.PARAMETER Seed
    Random seed for procedural scene generation.
    Default: 42.

.PARAMETER OutDir
    Output directory for trial artifacts and reports.
    Default: BenchmarkTrials/Run_<Preset>_<Seed>.

.PARAMETER UnityPath
    Path to Unity.exe editor executable. If omitted, automatically discovers from
    ProjectSettings/ProjectVersion.txt, Unity Hub installs, or PATH.

.PARAMETER ProjectPath
    Path to Unity project root.
    Default: Current repository root.

.PARAMETER MilfoyResultPath
    Path to existing Milfoy agent AgentTrialRecord JSON. If omitted, uses
    milfoy-agent/trial-record.json.

.PARAMETER BaselineResultPath
    Path to existing Baseline agent AgentTrialRecord JSON. If omitted, uses
    baseline-agent/trial-record.json.

.PARAMETER SkipGeneration
    If set, skips the synthetic challenge generation step and evaluates existing ground truth.

.EXAMPLE
    .\tools\run_benchmark_trial.ps1 -Preset CasualHud -Seed 42
    .\tools\run_benchmark_trial.ps1 -Preset ChaoticStress -Seed 100 -OutDir "BenchmarkTrials/StressTest"
#>

[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet("CleanReference", "CasualHud", "DeepProduction", "ChaoticStress")]
    [string]$Preset = "CasualHud",

    [Parameter(Position = 1)]
    [int]$Seed = 42,

    [Parameter()]
    [string]$OutDir = "",

    [Parameter()]
    [string]$UnityPath = "",

    [Parameter()]
    [string]$ProjectPath = "",

    [Parameter()]
    [string]$MilfoyResultPath = "",

    [Parameter()]
    [string]$BaselineResultPath = "",

    [Parameter()]
    [switch]$SkipGeneration
)

$ErrorActionPreference = "Stop"

function Write-MilfoyHeader {
    Write-Host "================================================================================" -ForegroundColor Cyan
    Write-Host "  Milfoy UI Benchmark Lab: Automated Dual-Agent Trial Runner" -ForegroundColor Cyan
    Write-Host "================================================================================" -ForegroundColor Cyan
    Write-Host " Preset:       $Preset" -ForegroundColor Yellow
    Write-Host " Seed:         $Seed" -ForegroundColor Yellow
    Write-Host " Output Dir:   $ResolvedOutDir" -ForegroundColor Yellow
    Write-Host " Project Path: $ResolvedProjectPath" -ForegroundColor Yellow
    Write-Host "================================================================================" -ForegroundColor Cyan
    Write-Host ""
}

function Resolve-UnityExecutable {
    param([string]$ExplicitPath, [string]$ProjectRoot)

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath) -and (Test-Path $ExplicitPath)) {
        return (Resolve-Path $ExplicitPath).Path
    }

    if (-not [string]::IsNullOrWhiteSpace($env:UNITY_PATH) -and (Test-Path $env:UNITY_PATH)) {
        return (Resolve-Path $env:UNITY_PATH).Path
    }

    # Detect version from ProjectVersion.txt
    $versionFile = Join-Path $ProjectRoot "ProjectSettings/ProjectVersion.txt"
    $editorVersion = ""
    if (Test-Path $versionFile) {
        $content = Get-Content $versionFile -Raw
        if ($content -match "m_EditorVersion:\s*([^\r\n]+)") {
            $editorVersion = $matches[1].Trim()
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($editorVersion)) {
        $versionCandidates = @(
            "C:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe",
            "D:\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe",
            "C:\Program Files\Unity\Editor\Unity.exe",
            "D:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
        )
        foreach ($candidate in $versionCandidates) {
            if (Test-Path $candidate) {
                return (Resolve-Path $candidate).Path
            }
        }
    }

    # Search common Unity Hub installs
    $hubSearchPaths = @(
        "C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe",
        "D:\Unity\Hub\Editor\*\Editor\Unity.exe",
        "C:\Program Files\Unity\*\Editor\Unity.exe"
    )
    foreach ($pattern in $hubSearchPaths) {
        $found = Get-Item $pattern -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($found) {
            return $found.FullName
        }
    }

    # Fall back to PATH
    $cmd = Get-Command "Unity.exe" -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    throw "Unity executable could not be found. Specify -UnityPath or set UNITY_PATH environment variable."
}

# Resolve project path
if ([string]::IsNullOrWhiteSpace($ProjectPath)) {
    $ResolvedProjectPath = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
} else {
    $ResolvedProjectPath = (Resolve-Path $ProjectPath).Path
}

# Resolve output path
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $ResolvedOutDir = Join-Path $ResolvedProjectPath "BenchmarkTrials\Run_${Preset}_${Seed}"
} else {
    if ([System.IO.Path]::IsPathRooted($OutDir)) {
        $ResolvedOutDir = $OutDir
    } else {
        $ResolvedOutDir = Join-Path $ResolvedProjectPath $OutDir
    }
}

if (-not (Test-Path $ResolvedOutDir)) {
    New-Item -ItemType Directory -Path $ResolvedOutDir -Force | Out-Null
}

$UnityExe = Resolve-UnityExecutable -ExplicitPath $UnityPath -ProjectRoot $ResolvedProjectPath
Write-MilfoyHeader
Write-Host "[Find-Unity] Using Unity Editor at: $UnityExe" -ForegroundColor Green

# -----------------------------------------------------------------------------
# STEP 1: Generate Benchmark Challenge
# -----------------------------------------------------------------------------
$gtPath = Join-Path $ResolvedOutDir "benchmark-ground-truth.json"

if (-not $SkipGeneration) {
    Write-Host "`n>>> [Step 1/3] Generating synthetic UI benchmark scene via Unity batchmode..." -ForegroundColor Magenta
    $genLog = Join-Path $ResolvedOutDir "unity-generate.log"

    $genArgs = @(
        "-batchmode",
        "-quit",
        "-projectPath", "`"$ResolvedProjectPath`"",
        "-executeMethod", "UIDepthInspector.Editor.Export.UIDepthInspectorCLI.GenerateBenchmark",
        "-benchmarkPreset", "$Preset",
        "-benchmarkSeed", "$Seed",
        "-benchmarkOutDir", "`"$ResolvedOutDir`"",
        "-logFile", "`"$genLog`""
    )

    $process = Start-Process -FilePath $UnityExe -ArgumentList $genArgs -Wait -NoNewWindow -PassThru
    if ($process.ExitCode -ne 0) {
        Write-Host "Benchmark generation failed with exit code $($process.ExitCode)!" -ForegroundColor Red
        if (Test-Path $genLog) {
            Write-Host "--- Unity Log Tail ---" -ForegroundColor Yellow
            Get-Content $genLog -Tail 40 | Write-Host
        }
        exit $process.ExitCode
    }

    Write-Host "[Step 1/3] Successfully generated benchmark scene and challenge pack." -ForegroundColor Green
} else {
    Write-Host "`n>>> [Step 1/3] Skipping challenge generation (-SkipGeneration specified)." -ForegroundColor Yellow
}

if (-not (Test-Path $gtPath)) {
    throw "Ground truth file not found at: $gtPath"
}

# -----------------------------------------------------------------------------
# STEP 2: Collect Dual-Agent Trials
# -----------------------------------------------------------------------------
Write-Host "`n>>> [Step 2/3] Collecting dual-agent diagnostic trial records..." -ForegroundColor Magenta

$milfoyAgentDir = Join-Path $ResolvedOutDir "milfoy-agent"
$baselineAgentDir = Join-Path $ResolvedOutDir "baseline-agent"

if (-not (Test-Path $milfoyAgentDir)) { New-Item -ItemType Directory -Path $milfoyAgentDir -Force | Out-Null }
if (-not (Test-Path $baselineAgentDir)) { New-Item -ItemType Directory -Path $baselineAgentDir -Force | Out-Null }

$milfoyFile = if (-not [string]::IsNullOrWhiteSpace($MilfoyResultPath)) { $MilfoyResultPath } else { Join-Path $milfoyAgentDir "trial-record.json" }
$baselineFile = if (-not [string]::IsNullOrWhiteSpace($BaselineResultPath)) { $BaselineResultPath } else { Join-Path $baselineAgentDir "trial-record.json" }

foreach ($file in @($milfoyFile, $baselineFile)) {
    if (-not (Test-Path $file)) {
        throw "Trial record not found: $file. Record a real agent run there, then rerun with -SkipGeneration."
    }
}

Write-Host "[Step 2/3] Verified trial records for both agents." -ForegroundColor Green

# -----------------------------------------------------------------------------
# STEP 3: Evaluate Benchmark & Compute Scoreboard
# -----------------------------------------------------------------------------
Write-Host "`n>>> [Step 3/3] Evaluating trials and computing efficiency scoreboard..." -ForegroundColor Magenta

$evalLog = Join-Path $ResolvedOutDir "unity-evaluate.log"

$evalArgs = @(
    "-batchmode",
    "-quit",
    "-projectPath", "`"$ResolvedProjectPath`"",
    "-executeMethod", "UIDepthInspector.Editor.Export.UIDepthInspectorCLI.EvaluateBenchmark",
    "-groundTruthPath", "`"$gtPath`"",
    "-milfoyResultPath", "`"$milfoyFile`"",
    "-baselineResultPath", "`"$baselineFile`"",
    "-reportOutDir", "`"$ResolvedOutDir`"",
    "-logFile", "`"$evalLog`""
)

$evalProcess = Start-Process -FilePath $UnityExe -ArgumentList $evalArgs -Wait -NoNewWindow -PassThru
if ($evalProcess.ExitCode -ne 0) {
    if ((Test-Path (Join-Path $ResolvedOutDir "benchmark-report.md")) -and (Test-Path (Join-Path $ResolvedOutDir "benchmark-report.csv"))) {
        Write-Host "[Step 3/3] Evaluation completed successfully (reports generated before exit)." -ForegroundColor Green
    } else {
        Write-Host "Benchmark evaluation failed with exit code $($evalProcess.ExitCode)!" -ForegroundColor Red
        if (Test-Path $evalLog) {
            Write-Host "--- Unity Log Tail ---" -ForegroundColor Yellow
            Get-Content $evalLog -Tail 40 | Write-Host
        }
        exit $evalProcess.ExitCode
    }
}

Write-Host "[Step 3/3] Evaluation completed successfully." -ForegroundColor Green

# -----------------------------------------------------------------------------
# DISPLAY RESULTS
# -----------------------------------------------------------------------------
$reportMdPath = Join-Path $ResolvedOutDir "benchmark-report.md"
$reportCsvPath = Join-Path $ResolvedOutDir "benchmark-report.csv"

Write-Host "`n================================================================================" -ForegroundColor Cyan
Write-Host "  BENCHMARK SCOREBOARD" -ForegroundColor Cyan
Write-Host "================================================================================" -ForegroundColor Cyan

if (Test-Path $reportMdPath) {
    Get-Content $reportMdPath | Write-Host
}

Write-Host "`n--------------------------------------------------------------------------------" -ForegroundColor Cyan
Write-Host " Artifacts written:" -ForegroundColor Green
Write-Host " - Markdown Report: $reportMdPath" -ForegroundColor White
Write-Host " - CSV Report:      $reportCsvPath" -ForegroundColor White
Write-Host "================================================================================" -ForegroundColor Cyan
