param(
    [string]$SPTPath = 'D:\SPT\5.0 BE 48982-c8ab681-20261211',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$InstallMod,
    [switch]$PackageRelease,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$SPTPath = (Resolve-Path -LiteralPath $SPTPath).Path
if (-not (Test-Path -LiteralPath (Join-Path $SPTPath 'SPT_Runtime\SPTarkov.Server.Core.dll'))) {
    throw "SPT server assemblies not found in '$SPTPath'"
}

$buildArgs = @(
    "$PSScriptRoot\AmmoLabels.slnx"
    '-c', $Configuration
    "-p:SPTPath=$SPTPath"
    "-p:InstallMod=$($InstallMod.IsPresent)"
    "-p:PackageRelease=$($PackageRelease.IsPresent)"
    '-tlp:verbosity=detailed'
)
dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

if ($Test) {
    dotnet test "$PSScriptRoot\Tests\AmmoLabels.Tests.csproj" -c $Configuration "-p:SPTPath=$SPTPath" --logger "console;verbosity=normal"
    if ($LASTEXITCODE -ne 0) { throw "Mod tests failed ($LASTEXITCODE)" }
}
