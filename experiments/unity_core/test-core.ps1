param([string]$DotnetPath = "")
$ErrorActionPreference = "Stop"
$candidates = @()
if ($DotnetPath) { $candidates += $DotnetPath }
$onPath = Get-Command dotnet -ErrorAction SilentlyContinue
if ($onPath) { $candidates += $onPath.Source }
$candidates += (Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe")
$candidates += (Join-Path $env:USERPROFILE ".dotnet\dotnet.exe")
$sdk = $null
foreach ($candidate in ($candidates | Select-Object -Unique)) {
    if (!(Test-Path -LiteralPath $candidate)) { continue }
    $versions = & $candidate --list-sdks 2>$null
    if ($LASTEXITCODE -eq 0 -and $versions) { $sdk = $candidate; break }
}
if (!$sdk) { throw "No .NET SDK found. Install .NET 8 SDK or pass -DotnetPath to its dotnet.exe." }
Write-Output "SDK: $sdk"
& $sdk run --project (Join-Path $PSScriptRoot "tests\GameFoundation.Core.Tests")
exit $LASTEXITCODE
