[CmdletBinding()]
param(
    [switch]$EnableAutoStart,
    [switch]$ValidateOnly,
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'
$sourceRoot = Split-Path -Parent $PSScriptRoot
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\MorphCursor'
$expectedRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $env:LOCALAPPDATA 'Programs\MorphCursor'))
$resolvedInstallRoot = [System.IO.Path]::GetFullPath($installRoot)

if (-not $resolvedInstallRoot.Equals(
        $expectedRoot,
        [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Unexpected installation target.'
}

if ($ValidateOnly) {
    $packageExecutable = Join-Path $sourceRoot 'MorphCursor.exe'
    if (-not (Test-Path -LiteralPath $packageExecutable -PathType Leaf)) {
        throw 'MorphCursor.exe was not found in the package.'
    }
    Write-Host 'PASS installer package validation'
    return
}

if (Get-Process -Name MorphCursor -ErrorAction SilentlyContinue) {
    throw 'Exit the running MorphCursor process from the tray, then retry.'
}

New-Item -ItemType Directory -Path $installRoot -Force | Out-Null
if (-not ([System.IO.Path]::GetFullPath($sourceRoot)).Equals(
        $resolvedInstallRoot,
        [System.StringComparison]::OrdinalIgnoreCase)) {
    Copy-Item -Path (Join-Path $sourceRoot '*') `
        -Destination $installRoot `
        -Recurse `
        -Force
}

$executable = Join-Path $installRoot 'MorphCursor.exe'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw 'MorphCursor.exe was not found in the package.'
}

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$shortcutPath = Join-Path $startMenu 'MorphCursor.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $executable
$shortcut.WorkingDirectory = $installRoot
$shortcut.Description = 'MorphCursor animated cursor'
$shortcut.Save()

$uninstallKey =
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MorphCursor'
New-Item -Path $uninstallKey -Force | Out-Null
Set-ItemProperty -Path $uninstallKey -Name DisplayName `
    -Value 'MorphCursor'
Set-ItemProperty -Path $uninstallKey -Name DisplayVersion `
    -Value ((Get-Item -LiteralPath $executable).VersionInfo.ProductVersion -split '\+')[0]
Set-ItemProperty -Path $uninstallKey -Name Publisher `
    -Value 'MorphCursor contributors'
Set-ItemProperty -Path $uninstallKey -Name InstallLocation `
    -Value $installRoot
Set-ItemProperty -Path $uninstallKey -Name DisplayIcon `
    -Value $executable
Set-ItemProperty -Path $uninstallKey -Name NoModify -Type DWord -Value 1
Set-ItemProperty -Path $uninstallKey -Name NoRepair -Type DWord -Value 1
$uninstallScript = Join-Path $installRoot 'tools\Uninstall-MorphCursor.ps1'
$uninstallCommand =
    "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`""
Set-ItemProperty -Path $uninstallKey -Name UninstallString `
    -Value $uninstallCommand

if ($EnableAutoStart) {
    # The Run key is shared. New-Item -Force would erase other apps' entries.
    $runKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey(
        'Software\Microsoft\Windows\CurrentVersion\Run')
    try {
        $runKey.SetValue('MorphCursor', ('"{0}" --start-minimized' -f $executable),
            [Microsoft.Win32.RegistryValueKind]::String)
    }
    finally {
        $runKey.Dispose()
    }
}

if (-not $Quiet) {
    Write-Host "MorphCursor was installed to: $installRoot"
    Write-Host 'Launch it from Start. Uninstall it from Windows Settings.'
}
