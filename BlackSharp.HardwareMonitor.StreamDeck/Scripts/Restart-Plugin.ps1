<#
.SYNOPSIS
Restarts the linked development plugin in Stream Deck.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$developmentScript = Join-Path $PSScriptRoot 'StreamDeck-Development.ps1'
$pluginUuid = 'com.blacksharp.hardwaremonitor'

. $developmentScript

Restart-StreamDeckPlugin -PluginUuid $pluginUuid
