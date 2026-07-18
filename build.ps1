param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($env:VINTAGE_STORY)) {
    throw "Set VINTAGE_STORY to the installed Vintage Story directory before building."
}

$projectPath = Join-Path $PSScriptRoot "DecoClockRevival.csproj"
dotnet build $projectPath --configuration $Configuration
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$outputPath = Join-Path $PSScriptRoot "bin\$Configuration\Mods\decoclockalarmspatch"
$releasePath = Join-Path $PSScriptRoot "Releases"
$zipPath = Join-Path $releasePath "DecoclocksAlarmPatch-1.2.2.zip"
New-Item -ItemType Directory -Path $releasePath -Force | Out-Null

Compress-Archive -LiteralPath @(
    (Join-Path $outputPath "assets"),
    (Join-Path $outputPath "DecoClockAlarmPatch.dll"),
    (Join-Path $outputPath "DecoClockAlarmPatch.deps.json"),
    (Join-Path $outputPath "modinfo.json")
) -DestinationPath $zipPath -Force

Write-Output "Created $zipPath"
