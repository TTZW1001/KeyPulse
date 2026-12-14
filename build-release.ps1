[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [ValidateSet("win-x64")]
    [string]$Runtime = "win-x64",
    [string]$IsccPath = ""
)

$ErrorActionPreference = "Stop"
$repositoryRoot = $PSScriptRoot
$publishDirectory = Join-Path $repositoryRoot "publish\$Runtime"
$releaseDirectory = Join-Path $repositoryRoot "release"
$checksumsPath = Join-Path $releaseDirectory "checksums.txt"

foreach ($path in @($publishDirectory, $releaseDirectory)) {
    if (Test-Path -LiteralPath $path) {
        if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing to clean a linked output directory: $path"
        }
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}

New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null

dotnet publish (Join-Path $repositoryRoot "src\KeyPulse.App\KeyPulse.App.csproj") `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    -m:1 `
    --output $publishDirectory `
    -p:NuGetAudit=false `
    -p:DebugType=None `
    -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

if ([string]::IsNullOrWhiteSpace($IsccPath)) {
    $candidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    )
    $IsccPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

if (-not [string]::IsNullOrWhiteSpace($IsccPath)) {
    & $IsccPath "/Qp" (Join-Path $repositoryRoot "installer\KeyPulse.iss")
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE"
    }
}
else {
    throw "Inno Setup 6 was not found. Specify the compiler path with -IsccPath."
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$portablePath = Join-Path $releaseDirectory "KeyPulse-Portable-x64.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($publishDirectory, $portablePath)

$artifacts = Get-ChildItem -LiteralPath $releaseDirectory -File |
    Where-Object { $_.Name -ne "checksums.txt" } |
    Sort-Object Name
$checksumLines = foreach ($artifact in $artifacts) {
    $hash = (Get-FileHash -LiteralPath $artifact.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($artifact.Name)"
}
Set-Content -LiteralPath $checksumsPath -Value $checksumLines -Encoding ascii

Write-Output "Release artifacts:"
Get-ChildItem -LiteralPath $releaseDirectory -File | Select-Object Name, Length
