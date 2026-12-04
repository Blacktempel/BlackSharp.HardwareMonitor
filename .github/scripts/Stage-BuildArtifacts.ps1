[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$PublishDirectory,

    [Parameter(Mandatory)]
    [string]$ArtifactsDirectory,

    [Parameter(Mandatory)]
    [ValidateSet('windows', 'linux')]
    [string]$OperatingSystem,

    [ValidateSet('standard', 'single-file')]
    [string]$PackageType = 'standard',

    [string[]]$ForbiddenText = @()
)

$ErrorActionPreference = 'Stop'

$publishDirectoryFull = [System.IO.Path]::GetFullPath($PublishDirectory)
$artifactsDirectoryFull = [System.IO.Path]::GetFullPath($ArtifactsDirectory)

if (-not (Test-Path -LiteralPath $publishDirectoryFull -PathType Container)) {
    throw "HardwareMonitor publish directory is missing: $publishDirectoryFull"
}

New-Item -ItemType Directory -Path $artifactsDirectoryFull -Force | Out-Null

$publishPrefix = $publishDirectoryFull.TrimEnd('\', '/') +
    [System.IO.Path]::DirectorySeparatorChar

$files = @(
    Get-ChildItem -LiteralPath $publishDirectoryFull -File -Recurse |
        Where-Object Extension -ne '.pdb'
)

if ($files.Count -eq 0) {
    throw "HardwareMonitor publish directory is empty: $publishDirectoryFull"
}

foreach ($file in $files) {
    $relativePath = $file.FullName.Substring($publishPrefix.Length)
    $destinationPath = Join-Path $artifactsDirectoryFull $relativePath

    New-Item -ItemType Directory -Path (Split-Path -Parent $destinationPath) -Force |
        Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $destinationPath -Force
}

$executableExtension = if ($OperatingSystem -eq 'windows') { '.exe' } else { '' }
$requiredFiles = @(
    "MOSAIC$executableExtension"
    "BlackSharp.HardwareMonitor.Service$executableExtension"
    "BlackSharp.HardwareMonitor.Updater$executableExtension"
    "BlackSharp.HardwareMonitor.Tray$executableExtension"
)

if ($PackageType -eq 'standard') {
    $requiredFiles += @(
        'BlackSharp.HardwareMonitor.dll'
        'BlackSharp.HardwareMonitor.Service.dll'
        'BlackSharp.HardwareMonitor.Updater.dll'
        'BlackSharp.HardwareMonitor.Tray.dll'
    )
}

foreach ($fileName in $requiredFiles) {
    $filePath = Join-Path $artifactsDirectoryFull $fileName

    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "Published HardwareMonitor file is missing: $filePath"
    }
}

$privateMarkers = @(
    $ForbiddenText |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
        Select-Object -Unique
)

if ($privateMarkers.Count -gt 0) {
    foreach ($file in Get-ChildItem -LiteralPath $artifactsDirectoryFull -File -Recurse) {
        $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
        $contents = @(
            [System.Text.Encoding]::UTF8.GetString($bytes)
            [System.Text.Encoding]::Unicode.GetString($bytes)
            [System.Text.Encoding]::BigEndianUnicode.GetString($bytes)
        )

        foreach ($marker in $privateMarkers) {
            $containsMarker = $contents.Where({
                $_.Contains($marker, [System.StringComparison]::OrdinalIgnoreCase)
            }).Count -gt 0

            if ($containsMarker) {
                throw "Release artifact contains forbidden private build metadata: $($file.FullName)"
            }
        }
    }
}

Write-Host "Staged HardwareMonitor artifacts in: $artifactsDirectoryFull"
