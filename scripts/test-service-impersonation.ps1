param(
    [string]$HostPath = "$PSScriptRoot\..\artifacts\hosts\x64\Saraff.Twain.Aux.Sample.Host.exe",
    [string]$ProbePath = "$PSScriptRoot\..\samples\Saraff.Twain.Aux.Sample.ServiceProbe\bin\Debug\net48\Saraff.Twain.Aux.Sample.ServiceProbe.exe",
    [string]$TaskName = "SaraffTwainAuxImpersonationProbe",
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = "Stop"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Run this script elevated. It creates a temporary SYSTEM scheduled task to verify impersonation."
}

$HostPath = [IO.Path]::GetFullPath($HostPath)
$ProbePath = [IO.Path]::GetFullPath($ProbePath)
foreach ($path in @($HostPath, $ProbePath)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "File not found: $path"
    }
}

$resultDir = Join-Path $env:ProgramData "Saraff.Twain.Aux\probe"
New-Item -ItemType Directory -Force -Path $resultDir | Out-Null
$resultPath = Join-Path $resultDir ("result-" + [Guid]::NewGuid().ToString("N") + ".txt")
$runPath = Join-Path $resultDir ("run-" + [Guid]::NewGuid().ToString("N") + ".cmd")

$content = @(
    "@echo off"
    "`"$ProbePath`" `"$HostPath`" `"$resultPath`""
    "exit /b %errorlevel%"
) -join "`r`n"
Set-Content -LiteralPath $runPath -Value $content -Encoding ASCII

try {
    & schtasks.exe /Create /TN $TaskName /TR "`"$runPath`"" /SC ONCE /ST 00:00 /RU SYSTEM /RL HIGHEST /F | Out-Null
    & schtasks.exe /Run /TN $TaskName | Out-Null

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline -and -not (Test-Path -LiteralPath $resultPath)) {
        Start-Sleep -Seconds 2
    }

    if (-not (Test-Path -LiteralPath $resultPath)) {
        throw "The SYSTEM probe did not produce a result within $TimeoutSeconds seconds."
    }

    Get-Content -LiteralPath $resultPath
}
finally {
    & schtasks.exe /Delete /TN $TaskName /F 2>$null | Out-Null
}
