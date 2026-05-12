# Quipt Mapping - Local run script
# Prerequisites: .NET 8 SDK; Python 3.10+ for ML train/evaluate
#
# Usage:
#   .\run.ps1 [build|test|api|smoke|benchmark|dataset|train|evaluate|inventory-demo|all] [-Mode heuristic_only|ml_only|hybrid]
#   Second positional (after action) can be the benchmark mode, e.g. .\run.ps1 benchmark hybrid
#   Or: .\run.ps1 benchmark --mode hybrid
#
# Benchmark / API ML mode:
#   - Prefer config\ml.json ("mode" field)
#   - Override with env QUIPTMAPPING_MODE=heuristic_only|ml_only|hybrid
#   - Or -Mode / positional when Action is benchmark (sets QUIPTMAPPING_MODE for the test process only)

param(
    [Parameter(Position = 0)]
    [ValidateSet("build", "test", "api", "smoke", "benchmark", "dataset", "train", "evaluate", "inventory-demo", "all")]
    [string]$Action = "all",

    [Parameter(Position = 1)]
    [string]$Mode = $null
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot

# Remaining args: support --mode <value>
if ($Action -eq "benchmark" -and $args) {
    for ($i = 0; $i -lt $args.Count; $i++) {
        if ($args[$i] -eq "--mode" -and $i + 1 -lt $args.Count) {
            $Mode = $args[$i + 1]
            break
        }
    }
}

function Test-PythonVersion310Plus {
    param(
        [Parameter(Mandatory = $true)][string]$ExePath,
        [string[]]$PrefixArgs = @()
    )
    $check = 'import sys; raise SystemExit(0 if sys.version_info[:2] >= (3, 10) else 1)'
    $null = & $ExePath @PrefixArgs -c $check 2>&1
    return ($LASTEXITCODE -eq 0)
}

function Resolve-PythonForMl {
    $candidates = [System.Collections.Generic.List[object]]::new()
    $seen = @{}

    function Add-Candidate([string]$ExePath, [string[]]$PrefixArgs) {
        if (-not (Test-Path -LiteralPath $ExePath)) { return }
        $key = "$ExePath|$( $PrefixArgs -join ',' )"
        if ($seen.ContainsKey($key)) { return }
        $seen[$key] = $true
        $candidates.Add(@{ Exe = $ExePath; Args = $PrefixArgs })
    }

    $pyLauncher = Get-Command py -ErrorAction SilentlyContinue
    if ($pyLauncher -and $pyLauncher.Source -notmatch 'WindowsApps') {
        Add-Candidate $pyLauncher.Source @('-3')
        Add-Candidate $pyLauncher.Source @()
    }

    foreach ($name in @('python3', 'python')) {
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if (-not $cmd) { continue }
        if ($cmd.Source -match 'WindowsApps\\(python3?|python)\.exe$') { continue }
        Add-Candidate $cmd.Source @()
    }

    $localGlob = Join-Path $env:LocalAppData "Programs\Python\Python*\python.exe"
    Get-ChildItem -Path $localGlob -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | ForEach-Object {
        Add-Candidate $_.FullName @()
    }

    foreach ($c in $candidates) {
        if (Test-PythonVersion310Plus -ExePath $c.Exe -PrefixArgs $c.Args) {
            return $c
        }
    }
    return $null
}

function Write-PythonInstallHints {
    Write-Host ""
    Write-Host "Python 3.10+ is required for ML training but was not found (or only the Microsoft Store stub is on PATH)." -ForegroundColor Yellow
    Write-Host "Fix one of the following:" -ForegroundColor Yellow
    Write-Host "  - Install from https://www.python.org/downloads/ and enable Add python.exe to PATH (and the py launcher)." -ForegroundColor Gray
    Write-Host "  - Or run: winget install Python.Python.3.12" -ForegroundColor Gray
    Write-Host "  - Turn off Windows app aliases: Settings - Apps - Advanced app settings - App execution aliases (disable python.exe stubs)." -ForegroundColor Gray
    Write-Host "  - Restart the terminal, then: pip install -r tools\ml\requirements.txt" -ForegroundColor Gray
    Write-Host ""
}

function Invoke-Build {
    Write-Host "Building solution..." -ForegroundColor Cyan
    dotnet build $ProjectRoot\QuiptMapping.sln -c Release
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    Write-Host "Build succeeded." -ForegroundColor Green
}

function Invoke-Tests {
    Write-Host "Running tests..." -ForegroundColor Cyan
    dotnet test $ProjectRoot\QuiptMapping.sln -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Tests failed" }
    Write-Host "Tests passed." -ForegroundColor Green
}

function Invoke-Api {
    Write-Host "Starting API (http://localhost:5000)..." -ForegroundColor Cyan
    # Use Release + --no-build to match Invoke-Build; avoids Debug rebuild that fails when an old Api process still holds bin\Debug\*.dll
    dotnet run --project $ProjectRoot\src\QuiptMapping.Api\QuiptMapping.Api.csproj -c Release --no-build
}

function Invoke-Smoke {
    Write-Host "Running smoke test (curl POST)..." -ForegroundColor Cyan
    $apiProject = "$ProjectRoot\src\QuiptMapping.Api\QuiptMapping.Api.csproj"
    $job = Start-Job -ScriptBlock {
        param($p) dotnet run --project $p --no-build
    } -ArgumentList $apiProject

    Start-Sleep -Seconds 5
    try {
        $body = Get-Content -Raw "$ProjectRoot\samples\request.json"
        $response = Invoke-RestMethod -Uri "http://localhost:5000/api/mapping/generate" `
            -Method Post -Body $body -ContentType "application/json"
        if ($response.xslt) {
            Write-Host "Smoke test passed: received XSLT (length $($response.xslt.Length))" -ForegroundColor Green
            Write-Host "Mappings: $($response.mappings.selected.Count) selected" -ForegroundColor Gray
            Write-Host "Validation: Compiles=$($response.validation.xsltCompiles), Transform=$($response.validation.transformSucceeded)" -ForegroundColor Gray
        } else {
            throw "No XSLT in response"
        }
    } finally {
        Stop-Job $job; Remove-Job $job
    }
}

function Invoke-Benchmark {
    param([string]$MappingMode = $null)

    if ($MappingMode) {
        $valid = @("heuristic_only", "ml_only", "hybrid")
        $m = $MappingMode.ToLowerInvariant()
        if ($valid -notcontains $m) {
            throw "Invalid mode '$MappingMode'. Use: heuristic_only, ml_only, hybrid (or omit to use config/ml.json + env only)."
        }
    }

    $prev = $env:QUIPTMAPPING_MODE
    try {
        if ($MappingMode) {
            $env:QUIPTMAPPING_MODE = $MappingMode.ToLowerInvariant()
            Write-Host "QUIPTMAPPING_MODE=$($env:QUIPTMAPPING_MODE) (benchmark)" -ForegroundColor Gray
        }
        Write-Host "Running benchmark tests..." -ForegroundColor Cyan
        dotnet test $ProjectRoot\QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
        if ($LASTEXITCODE -ne 0) { throw "Benchmark failed" }
        Write-Host "Benchmark completed." -ForegroundColor Green
    } finally {
        if ($null -eq $prev) {
            Remove-Item Env:\QUIPTMAPPING_MODE -ErrorAction SilentlyContinue
        } else {
            $env:QUIPTMAPPING_MODE = $prev
        }
    }
}

function Invoke-Dataset {
    Write-Host "Building ML dataset (artifacts/ml/dataset.csv)..." -ForegroundColor Cyan
    dotnet run --project $ProjectRoot\src\QuiptMapping.DatasetTool\QuiptMapping.DatasetTool.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Dataset build failed" }
    Write-Host "Dataset done." -ForegroundColor Green
}

function Invoke-Train {
    Write-Host "Training ML model (Python)..." -ForegroundColor Cyan
    $resolved = Resolve-PythonForMl
    if (-not $resolved) {
        Write-PythonInstallHints
        throw "Python 3.10+ not found for training."
    }
    $argDisplay = ($resolved.Args | ForEach-Object { $_ }) -join " "
    if ($argDisplay) {
        Write-Host "Using Python: $($resolved.Exe) $argDisplay" -ForegroundColor Gray
    } else {
        Write-Host "Using Python: $($resolved.Exe)" -ForegroundColor Gray
    }
    Push-Location $ProjectRoot
    try {
        & $resolved.Exe @($resolved.Args) -m pip install -r tools\ml\requirements.txt -q
        if ($LASTEXITCODE -ne 0) { throw "pip install failed" }
        & $resolved.Exe @($resolved.Args) tools\ml\train.py
        if ($LASTEXITCODE -ne 0) { throw "train.py failed" }
    } finally {
        Pop-Location
    }
    Write-Host "Train done. Artifacts: artifacts\ml\" -ForegroundColor Green
}

function Invoke-Evaluate {
    Write-Host "ML evaluation summary..." -ForegroundColor Cyan
    $metricsPath = "$ProjectRoot\artifacts\ml\metrics.json"
    if (-not (Test-Path $metricsPath)) {
        Write-Host "metrics.json not found. Run: .\run.ps1 train" -ForegroundColor Yellow
        return
    }
    Get-Content $metricsPath -Raw | Write-Host
    $plots = @("confusion_matrix.png", "learning_curve.png", "roc_curve.png", "pr_curve.png")
    foreach ($p in $plots) {
        $fp = Join-Path $ProjectRoot "artifacts\ml\$p"
        if (Test-Path $fp) { Write-Host "OK $p" -ForegroundColor Gray }
        else { Write-Host "MISSING $p" -ForegroundColor Yellow }
    }
}

function Invoke-InventoryDemo {
    # A previous demo run locks bin\...\QuiptMapping.ChannelInventoryDemo.exe and breaks `dotnet build`.
    if (-not $env:QUIPTMAPPING_INVENTORY_DEMO_NO_KILL) {
        $existing = Get-Process -Name "QuiptMapping.ChannelInventoryDemo" -ErrorAction SilentlyContinue
        if ($existing) {
            Write-Host "Stopping existing inventory demo process(es) so the build can replace the .exe ..." -ForegroundColor Yellow
            $existing | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Milliseconds 400
        }
    }
    Write-Host "Building inventory demo (Debug, isolated from mapping API output)..." -ForegroundColor Cyan
    dotnet build $ProjectRoot\src\QuiptMapping.ChannelInventoryDemo\QuiptMapping.ChannelInventoryDemo.csproj -c Debug
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    Write-Host "Starting shared-inventory demo (two dummy storefronts) on http://localhost:5100 ..." -ForegroundColor Cyan
    dotnet run --project $ProjectRoot\src\QuiptMapping.ChannelInventoryDemo\QuiptMapping.ChannelInventoryDemo.csproj -c Debug --no-build
}

switch ($Action) {
    "build"     { Invoke-Build }
    "test"      { Invoke-Build; Invoke-Tests }
    "api"       { Invoke-Build; Invoke-Api }
    "smoke"     { Invoke-Build; Invoke-Tests; Invoke-Smoke }
    "benchmark" { Invoke-Build; Invoke-Benchmark -MappingMode $Mode }
    "dataset"   { Invoke-Build; Invoke-Dataset }
    "train"     { Invoke-Build; Invoke-Dataset; Invoke-Train }
    "evaluate"  { Invoke-Evaluate }
    "inventory-demo" { Invoke-InventoryDemo }
    "all"       { Invoke-Build; Invoke-Tests; Invoke-Api }
}
