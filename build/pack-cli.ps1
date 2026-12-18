param(
    [string]$Configuration = "Release",
    [string]$OutputDir = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $RepoRoot "dist\win-x64"
}

$ProjectPath = Join-Path $RepoRoot "src\Omi.Cli\Omi.Cli.csproj"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

Write-Host "Publishing compressed trimmed single-file omi-cli.exe to '$OutputDir'..."
dotnet publish $ProjectPath `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:PublishTrimmed=true `
    -p:TrimMode=partial `
    -p:NoWarn=IL2104 `
    -p:SatelliteResourceLanguages=en `
    -p:DebuggerSupport=false `
    -p:EventSourceSupport=false `
    -p:PublishDocumentationFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed for Omi.Cli with exit code $LASTEXITCODE."
}

$ExePath = Join-Path $OutputDir "omi-cli.exe"
if (-not (Test-Path $ExePath)) {
    throw "Expected published binary '$ExePath' was not produced."
}

Remove-Item (Join-Path $OutputDir "*.xml") -Force -ErrorAction SilentlyContinue
$Hash = (Get-FileHash -Path $ExePath -Algorithm SHA256).Hash
Write-Host "Published: $ExePath ($([math]::Round((Get-Item $ExePath).Length / 1MB, 2)) MB) SHA256=$Hash"
