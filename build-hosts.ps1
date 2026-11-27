# Builds the sample host for both TWAIN DSM bitnesses.
# Usage: powershell -ExecutionPolicy Bypass -File .\build-hosts.ps1
param(
    [string]$Configuration = "Release",
    [string]$OutputRoot = "artifacts/hosts"
)

$ErrorActionPreference = "Stop"
$project = "samples/Saraff.Twain.Aux.Sample.Host/Saraff.Twain.Aux.Sample.Host.csproj"

foreach ($platform in @("x86", "x64")) {
    $output = Join-Path $OutputRoot $platform
    dotnet build $project -c $Configuration -p:PlatformTarget=$platform -o $output
}

Write-Host "Hosts:"
Get-ChildItem (Join-Path $OutputRoot "x86") -Filter "Saraff.Twain.Aux.Sample.Host.exe" -ErrorAction SilentlyContinue |
    ForEach-Object { Write-Host "  x86: $($_.FullName)" }
Get-ChildItem (Join-Path $OutputRoot "x64") -Filter "Saraff.Twain.Aux.Sample.Host.exe" -ErrorAction SilentlyContinue |
    ForEach-Object { Write-Host "  x64: $($_.FullName)" }
