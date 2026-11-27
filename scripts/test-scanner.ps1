param(
    [string]$HostPath = "$PSScriptRoot\..\artifacts\hosts\x64\Saraff.Twain.Aux.Sample.Host.exe",
    [ValidateSet("native", "memory", "memtiff", "multipagetiff", "memfile", "file")]
    [string]$Mode = "native",
    [ValidateSet("bmp", "tiff")]
    [string]$Format = "bmp",
    [int]$Source = 0,
    [string]$Output,
    [string]$Compression,
    [switch]$NoUi
)

$ErrorActionPreference = "Stop"

$clientProject = Join-Path $PSScriptRoot "..\samples\Saraff.Twain.Aux.Sample.Client\Saraff.Twain.Aux.Sample.Client.csproj"
$client = Join-Path $PSScriptRoot "..\samples\Saraff.Twain.Aux.Sample.Client\bin\Debug\net10.0-windows\Saraff.Twain.Aux.Sample.Client.exe"

if (-not (Test-Path -LiteralPath $client)) {
    dotnet build $clientProject -c Debug
}

$arguments = @($HostPath, "--scan", "--mode", $Mode, "--format", $Format, "--source", $Source)
if ($NoUi) {
    $arguments += "--no-ui"
}
if ($Output) {
    $arguments += @("--output", $Output)
}
if ($Compression) {
    $arguments += @("--compression", $Compression)
}

& $client @arguments
exit $LASTEXITCODE
