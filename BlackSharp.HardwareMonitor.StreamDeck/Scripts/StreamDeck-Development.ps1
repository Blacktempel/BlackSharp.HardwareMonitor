<#
.SYNOPSIS
Provides Windows development integration for the locally installed Elgato Stream Deck application.
#>

Set-StrictMode -Version Latest

function Enable-StreamDeckDeveloperMode {
    <#
    .SYNOPSIS
    Enables Stream Deck developer mode for the current Windows user.
    #>
    [CmdletBinding()]
    param()

    $registryPath = 'HKCU:\Software\Elgato Systems GmbH\StreamDeck'
    New-Item -Path $registryPath -Force | Out-Null
    New-ItemProperty `
        -Path $registryPath `
        -Name 'developer_mode' `
        -PropertyType DWord `
        -Value 1 `
        -Force | Out-Null
}

function Install-StreamDeckDevelopmentLink {
    <#
    .SYNOPSIS
    Links a staged plugin directory into the current user's Stream Deck plugin directory.

    .PARAMETER PluginDirectory
    The complete path to a staged directory whose name ends with .sdPlugin.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $PluginDirectory
    )

    if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
        throw 'The APPDATA environment variable is unavailable.'
    }

    $sourcePath = [System.IO.Path]::GetFullPath($PluginDirectory)

    if (-not [System.IO.Directory]::Exists($sourcePath)) {
        throw "The staged Stream Deck plugin directory does not exist: $sourcePath"
    }

    $directoryName = [System.IO.Path]::GetFileName($sourcePath.TrimEnd(
        [System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar))

    if ($directoryName -cnotmatch '^([a-z0-9-]+\.)+[a-z0-9-]+\.sdPlugin$') {
        throw "The staged plugin directory name is invalid: $directoryName"
    }

    $pluginUuid = $directoryName.Substring(0, $directoryName.Length - '.sdPlugin'.Length)
    $manifestPath = Join-Path $sourcePath 'manifest.json'

    if (-not [System.IO.File]::Exists($manifestPath)) {
        throw "The staged plugin manifest does not exist: $manifestPath"
    }

    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

    if ($manifest.UUID -cne $pluginUuid) {
        throw "The manifest UUID '$($manifest.UUID)' does not match the plugin directory '$pluginUuid'."
    }

    $pluginsDirectory = Join-Path $env:APPDATA 'Elgato\StreamDeck\Plugins'
    New-Item -ItemType Directory -Path $pluginsDirectory -Force | Out-Null
    $linkPath = Join-Path $pluginsDirectory $directoryName
    $existingLink = Get-Item -LiteralPath $linkPath -Force -ErrorAction SilentlyContinue

    if ($null -ne $existingLink) {
        if (($existingLink.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -eq 0) {
            throw "A regularly installed plugin already occupies '$linkPath'. Uninstall it in Stream Deck before linking this development build."
        }

        $existingTargetValue = @($existingLink.Target) | Select-Object -First 1

        if ([string]::IsNullOrWhiteSpace($existingTargetValue)) {
            throw "The existing development link has no readable target: $linkPath"
        }

        if ([System.IO.Path]::IsPathRooted($existingTargetValue)) {
            $existingTarget = [System.IO.Path]::GetFullPath($existingTargetValue)
        }
        else {
            $existingTarget = [System.IO.Path]::GetFullPath((Join-Path $pluginsDirectory $existingTargetValue))
        }

        if (-not [System.StringComparer]::OrdinalIgnoreCase.Equals($existingTarget, $sourcePath)) {
            throw "A development plugin with the same UUID is linked from another directory: $existingTarget"
        }

        [System.IO.Directory]::Delete($linkPath)
    }

    New-Item -ItemType Junction -Path $linkPath -Target $sourcePath | Out-Null
    return $linkPath
}

function Restart-StreamDeckPlugin {
    <#
    .SYNOPSIS
    Starts or restarts a Stream Deck plugin through the registered Stream Deck URL protocol.

    .PARAMETER PluginUuid
    The UUID of the plugin to start or restart.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidatePattern('^([a-z0-9-]+\.)+[a-z0-9-]+$')]
        [string] $PluginUuid
    )

    $restartUri = "streamdeck://plugins/restart/$PluginUuid"
    Start-Process -FilePath $restartUri -ErrorAction Stop
}

function Stop-StreamDeckPlugin {
    <#
    .SYNOPSIS
    Stops a running Stream Deck plugin through the registered Stream Deck URL protocol.

    .PARAMETER PluginUuid
    The UUID of the plugin to stop.

    .PARAMETER ProcessName
    The native process name used to determine whether the plugin is currently running.

    .OUTPUTS
    System.Boolean. True when a running plugin was stopped; otherwise false.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidatePattern('^([a-z0-9-]+\.)+[a-z0-9-]+$')]
        [string] $PluginUuid,

        [Parameter(Mandatory)]
        [string] $ProcessName
    )

    $pluginProcesses = @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue)

    if ($pluginProcesses.Count -eq 0) {
        return $false
    }

    $stopUri = "streamdeck://plugins/stop/$PluginUuid"
    Start-Process -FilePath $stopUri -ErrorAction Stop
    $pluginProcesses | Wait-Process -Timeout 15 -ErrorAction Stop
    return $true
}

function Restart-StreamDeckApplication {
    <#
    .SYNOPSIS
    Restarts the locally installed Stream Deck application so development configuration and plugin links are reloaded.
    #>
    [CmdletBinding()]
    param()

    $streamDeckProcesses = @(Get-Process -Name 'StreamDeck' -ErrorAction SilentlyContinue)
    $applicationPath = $streamDeckProcesses |
        ForEach-Object Path |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
        Select-Object -First 1

    if ([string]::IsNullOrWhiteSpace($applicationPath)) {
        $applicationCandidates = @(
            (Join-Path $env:ProgramFiles 'Elgato\StreamDeck\StreamDeck.exe')
        )

        if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
            $applicationCandidates += Join-Path ${env:ProgramFiles(x86)} 'Elgato\StreamDeck\StreamDeck.exe'
        }

        $applicationPath = $applicationCandidates |
            Where-Object { [System.IO.File]::Exists($_) } |
            Select-Object -First 1
    }

    if ([string]::IsNullOrWhiteSpace($applicationPath)) {
        throw 'The locally installed Elgato Stream Deck application could not be found.'
    }

    if ($streamDeckProcesses.Count -gt 0) {
        try {
            $streamDeckProcesses | Stop-Process -ErrorAction Stop
        }
        catch [Microsoft.PowerShell.Commands.ProcessCommandException] {
            Stop-ElevatedStreamDeckProcesses -ProcessIDs $streamDeckProcesses.Id
        }

        $streamDeckProcesses | Wait-Process -Timeout 15 -ErrorAction Stop
    }

    Start-Process -FilePath $applicationPath -ErrorAction Stop
}

function Stop-ElevatedStreamDeckProcesses {
    <#
    .SYNOPSIS
    Stops Stream Deck processes through a UAC-elevated helper when the application is running at a higher integrity level.

    .PARAMETER ProcessIDs
    The identifiers of the Stream Deck processes to stop.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [int[]] $ProcessIDs
    )

    $processIDExpression = $ProcessIDs -join ', '
    $stopCommand = "Stop-Process -Id $processIDExpression -Force -ErrorAction Stop"
    $encodedCommand = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($stopCommand))

    try {
        $elevatedProcess = Start-Process `
            -FilePath 'powershell.exe' `
            -ArgumentList @('-NoProfile', '-EncodedCommand', $encodedCommand) `
            -Verb RunAs `
            -WindowStyle Hidden `
            -Wait `
            -PassThru `
            -ErrorAction Stop
    }
    catch {
        throw 'Stream Deck is running with elevated privileges and could not be stopped. Approve the Windows UAC prompt or exit Stream Deck manually, then run the development installer again.'
    }

    if ($elevatedProcess.ExitCode -ne 0) {
        throw "The elevated Stream Deck shutdown helper failed with exit code $($elevatedProcess.ExitCode)."
    }
}
