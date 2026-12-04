<#
.SYNOPSIS
Builds and links the development plugin into the installed Elgato Stream Deck application.

.PARAMETER Configuration
The .NET build configuration. The default is Debug.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$buildScript = Join-Path $PSScriptRoot 'Build-Plugin.ps1'
$developmentScript = Join-Path $PSScriptRoot 'StreamDeck-Development.ps1'
$projectDirectory = Split-Path -Parent $PSScriptRoot
$stagedPackage = Join-Path $projectDirectory 'bin\Artifacts\com.blacksharp.hardwaremonitor.sdPlugin'

. $developmentScript

& $buildScript -Configuration $Configuration

if ($LASTEXITCODE -ne 0) {
    throw 'The plugin build failed.'
}

Enable-StreamDeckDeveloperMode
$linkPath = Install-StreamDeckDevelopmentLink -PluginDirectory $stagedPackage
Restart-StreamDeckApplication

Write-Host "The development plugin is linked to Stream Deck: $linkPath"
