<#
.SYNOPSIS
Removes the development plugin link from Stream Deck.

.DESCRIPTION
Removes only the plugin's junction in the current user's Stream Deck plugin directory.
The linked build directory and regularly installed plugins are never deleted.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param()

$ErrorActionPreference = 'Stop'
$developmentScript = Join-Path $PSScriptRoot 'StreamDeck-Development.ps1'
$pluginUuid = 'com.blacksharp.hardwaremonitor'
$pluginProcessName = 'BlackSharp.HardwareMonitor.StreamDeck'

if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
    throw 'The APPDATA environment variable is unavailable.'
}

$pluginsDirectory = Join-Path $env:APPDATA 'Elgato\StreamDeck\Plugins'
$linkPath = Join-Path $pluginsDirectory "$pluginUuid.sdPlugin"
$existingLink = Get-Item -LiteralPath $linkPath -Force -ErrorAction SilentlyContinue

if ($null -eq $existingLink) {
    Write-Host "No development plugin link exists at '$linkPath'."
    return
}

if (($existingLink.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -eq 0 -or
    $existingLink.LinkType -ne 'Junction') {
    throw "The plugin path is not a development junction and was left untouched: $linkPath"
}

if (-not $PSCmdlet.ShouldProcess($linkPath, 'Remove the development plugin junction')) {
    return
}

. $developmentScript

# Stop the linked executable before removing its directory entry.
Stop-StreamDeckPlugin -PluginUuid $pluginUuid -ProcessName $pluginProcessName | Out-Null

# Directory.Delete removes the junction itself, including a dangling junction, without deleting its target.
[System.IO.Directory]::Delete($linkPath)

if (@(Get-Process -Name 'StreamDeck' -ErrorAction SilentlyContinue).Count -gt 0) {
    Restart-StreamDeckApplication
}

Write-Host "Removed development plugin link: $linkPath"
