<#
.SYNOPSIS
    Builds the release zips into dist/.

.DESCRIPTION
    Makes two zips:
      UniversalServerSelector-v<version>-win-x64.zip       single exe with .NET included (runs anywhere)
      UniversalServerSelector-v<version>-win-x64-lite.zip  small exe, needs the .NET 8 Desktop Runtime
    Each zip also has LICENSE and a quick-start README.txt.

.EXAMPLE
    ./scripts/package.ps1               # version from the .csproj
    ./scripts/package.ps1 -Version 0.5.0
#>
param(
    [string]$Version = ""
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/UniversalServerSelector/UniversalServerSelector.csproj'
$dist = Join-Path $root 'dist'

if (-not $Version) {
    $Version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version '$Version' should look like 1.2.3" }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory $dist | Out-Null

$common = @('-c', 'Release', '-r', 'win-x64', '-p:PublishSingleFile=true', '-p:DebugType=none', "-p:Version=$Version")
$builds = @(
    @{ Name = "UniversalServerSelector-v$Version-win-x64";      Args = @('--self-contained', 'true', '-p:EnableCompressionInSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:ReleaseFlavor=full') },
    @{ Name = "UniversalServerSelector-v$Version-win-x64-lite"; Args = @('--self-contained', 'false', '-p:ReleaseFlavor=lite') }
)

foreach ($build in $builds) {
    $out = Join-Path $dist $build.Name
    Write-Host "Building $($build.Name)..."
    dotnet publish $project @common @($build.Args) -o $out
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $($build.Name)" }

    Copy-Item (Join-Path $root 'LICENSE') (Join-Path $out 'LICENSE.txt')
    (Get-Content (Join-Path $PSScriptRoot 'release-readme.txt') -Raw).Replace('{VERSION}', $Version) |
        Set-Content (Join-Path $out 'README.txt') -Encoding utf8

    $zip = Join-Path $dist "$($build.Name).zip"
    Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zip
    Write-Host ("  {0} ({1:N1} MB)" -f (Split-Path $zip -Leaf), ((Get-Item $zip).Length / 1MB))
}
