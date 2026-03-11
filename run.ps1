# Quipt Mapping - Local run script
# Prerequisites: .NET 8 SDK
# Usage: .\run.ps1 [build|test|api|smoke]

param(
    [Parameter(Position=0)]
    [ValidateSet("build", "test", "api", "smoke", "benchmark", "all")]
    [string]$Action = "all"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot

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
    dotnet run --project $ProjectRoot\src\QuiptMapping.Api\QuiptMapping.Api.csproj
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
    Write-Host "Running benchmark tests..." -ForegroundColor Cyan
    dotnet test $ProjectRoot\QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
    if ($LASTEXITCODE -ne 0) { throw "Benchmark failed" }
    Write-Host "Benchmark completed." -ForegroundColor Green
}

switch ($Action) {
    "build"     { Invoke-Build }
    "test"      { Invoke-Build; Invoke-Tests }
    "api"       { Invoke-Build; Invoke-Api }
    "smoke"     { Invoke-Build; Invoke-Tests; Invoke-Smoke }
    "benchmark" { Invoke-Build; Invoke-Benchmark }
    "all"       { Invoke-Build; Invoke-Tests; Invoke-Api }
}
