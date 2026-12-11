<#
.SYNOPSIS
Builds, validates and optionally packages the Stream Deck plugin.

.PARAMETER Configuration
The .NET build configuration. The default is Release.

.PARAMETER Pack
Creates an installable .streamDeckPlugin package when the Elgato CLI is available.

.PARAMETER IncludeDotNetRuntime
Bundles the .NET runtime in the plugin executable. The default package requires an installed .NET 10 x64 runtime.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release',

    [switch] $Pack,

    [switch] $IncludeDotNetRuntime
)

$ErrorActionPreference = 'Stop'
$projectDirectory = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $projectDirectory 'BlackSharp.HardwareMonitor.StreamDeck.csproj'
$versionFile = Join-Path (Split-Path -Parent $projectDirectory) 'Versions\STREAMDECK.VERSION'
$sourcePackage = Join-Path $projectDirectory 'PluginPackage\com.blacksharp.hardwaremonitor.sdPlugin'
$artifactDirectory = Join-Path $projectDirectory 'bin\Artifacts'
$publishDirectory = Join-Path $artifactDirectory 'publish'
$stagedPackage = Join-Path $artifactDirectory 'com.blacksharp.hardwaremonitor.sdPlugin'
$developmentScript = Join-Path $PSScriptRoot 'StreamDeck-Development.ps1'
$pluginUuid = 'com.blacksharp.hardwaremonitor'
$pluginProcessName = 'BlackSharp.HardwareMonitor.StreamDeck'
$streamDeck = Get-Command streamdeck -ErrorAction SilentlyContinue

$pluginVersion = [System.IO.File]::ReadAllText($versionFile).Trim()
if ($pluginVersion -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
    throw "Expected a three-part numeric plugin version in '$versionFile', found: '$pluginVersion'."
}

if ($Pack -and $null -eq $streamDeck) {
    throw 'The Elgato Stream Deck CLI is required to create a .streamDeckPlugin package.'
}

. $developmentScript

$pluginWasRunning = Stop-StreamDeckPlugin `
    -PluginUuid $pluginUuid `
    -ProcessName $pluginProcessName

foreach ($target in @($publishDirectory, $stagedPackage)) {
    $resolvedParent = [System.IO.Path]::GetFullPath((Split-Path -Parent $target))
    $resolvedArtifacts = [System.IO.Path]::GetFullPath($artifactDirectory)

    if (-not $resolvedParent.StartsWith($resolvedArtifacts, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean a path outside the plugin artifact directory: $target"
    }

    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}

New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $stagedPackage -Force | Out-Null

$selfContained = $IncludeDotNetRuntime.IsPresent.ToString().ToLowerInvariant()

# The .NET SDK supports single-file compression for self-contained bundles only.
dotnet publish $projectPath `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained $selfContained `
    --output $publishDirectory `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    "-p:EnableCompressionInSingleFile=$selfContained" `
    -p:DebugType=None

if ($LASTEXITCODE -ne 0) {
    throw 'The .NET plugin publish failed.'
}

Copy-Item -Path (Join-Path $sourcePackage '*') -Destination $stagedPackage -Recurse -Force

# The Elgato CLI 1.8 validator accepts UTF-8 BOM JSON, while its pack command parses the same files without BOM handling.
# Keep repository files aligned with BlackSharp encoding rules and normalize only generated package JSON files.
$utf8WithoutBom = [System.Text.UTF8Encoding]::new($false)

# Set the four-part plugin version in the staged manifest.
$manifestPath = Join-Path $stagedPackage 'manifest.json'
$manifest = [System.IO.File]::ReadAllText($manifestPath) | ConvertFrom-Json
$manifest | Add-Member -NotePropertyName Version -NotePropertyValue "$pluginVersion.0"
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 20), $utf8WithoutBom)

Get-ChildItem -LiteralPath $stagedPackage -Recurse -Filter '*.json' | ForEach-Object {
    $jsonContent = [System.IO.File]::ReadAllText($_.FullName)
    [System.IO.File]::WriteAllText($_.FullName, $jsonContent, $utf8WithoutBom)
}

$stagedBin = Join-Path $stagedPackage 'bin'
New-Item -ItemType Directory -Path $stagedBin -Force | Out-Null
$publishedExecutable = Join-Path $publishDirectory 'BlackSharp.HardwareMonitor.StreamDeck.exe'

if (-not (Test-Path -LiteralPath $publishedExecutable)) {
    throw 'The published native plugin executable was not produced.'
}

Copy-Item -LiteralPath $publishedExecutable -Destination $stagedBin -Force

if ($null -ne $streamDeck) {
    & $streamDeck.Source validate $stagedPackage --no-update-check

    if ($LASTEXITCODE -ne 0) {
        throw 'Elgato Stream Deck plugin validation failed.'
    }

    if ($Pack) {
        & $streamDeck.Source pack $stagedPackage --output $artifactDirectory --force --no-update-check

        if ($LASTEXITCODE -ne 0) {
            throw 'Elgato Stream Deck plugin packaging failed.'
        }
    }
}
else {
    Write-Warning 'Elgato Stream Deck CLI was not found; manifest validation and packaging were skipped.'
}

if ($pluginWasRunning) {
    Restart-StreamDeckPlugin -PluginUuid $pluginUuid
}

Write-Host "Staged plugin: $stagedPackage"
