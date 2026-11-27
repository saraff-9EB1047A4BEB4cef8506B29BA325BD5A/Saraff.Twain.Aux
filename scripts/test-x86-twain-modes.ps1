param(
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "..\tests\Saraff.Twain.Aux.X86TwainModeProbe\Saraff.Twain.Aux.X86TwainModeProbe.csproj"
$exe = Join-Path $PSScriptRoot "..\tests\Saraff.Twain.Aux.X86TwainModeProbe\bin\$Configuration\net48\Saraff.Twain.Aux.X86TwainModeProbe.exe"

dotnet build $project -c $Configuration
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Probe executable not found: $exe"
}

& $exe
exit $LASTEXITCODE
