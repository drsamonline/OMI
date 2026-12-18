param(
    [string]$OutputPath = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $RepoRoot "tools\odt\setup.exe"
}

$OdtUrl = "https://officecdn.microsoft.com/pr/wsus/setup.exe"
$Parent = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Force -Path $Parent | Out-Null

$TempPath = "$OutputPath.tmp"
Write-Host "Fetching official Microsoft ODT setup.exe from $OdtUrl ..."
Invoke-WebRequest -Uri $OdtUrl -OutFile $TempPath -UseBasicParsing

$Sig = Get-AuthenticodeSignature -FilePath $TempPath
if ($Sig.Status -ne [System.Management.Automation.SignatureStatus]::Valid -or
    $Sig.SignerCertificate.Subject -notmatch "Microsoft") {
    Remove-Item $TempPath -Force -ErrorAction SilentlyContinue
    throw "Authenticode signature check failed for downloaded setup.exe (Status=$($Sig.Status))."
}

Move-Item -Path $TempPath -Destination $OutputPath -Force
$Hash = (Get-FileHash -Path $OutputPath -Algorithm SHA256).Hash
Write-Host "Saved verified Microsoft ODT setup.exe to '$OutputPath' (SHA256=$Hash)"
