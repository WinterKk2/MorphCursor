[CmdletBinding()]
param(
    [switch]$RemoveSettings,
    [switch]$ValidateOnly,
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\MorphCursor'
$expectedRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $env:LOCALAPPDATA 'Programs\MorphCursor'))
$resolvedInstallRoot = [System.IO.Path]::GetFullPath($installRoot)

if (-not $resolvedInstallRoot.Equals(
        $expectedRoot,
        [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Unexpected uninstallation target.'
}

if ($ValidateOnly) {
    Write-Host 'PASS uninstaller target validation'
    return
}

if (Get-Process -Name MorphCursor -ErrorAction SilentlyContinue) {
    throw 'Exit the running MorphCursor process from the tray, then retry.'
}

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Remove-ItemProperty -Path $runKey -Name MorphCursor `
    -ErrorAction SilentlyContinue

$shortcut = Join-Path $env:APPDATA `
    'Microsoft\Windows\Start Menu\Programs\MorphCursor.lnk'
Remove-Item -LiteralPath $shortcut -Force -ErrorAction SilentlyContinue

$uninstallKey =
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MorphCursor'
Remove-Item -LiteralPath $uninstallKey `
    -Recurse `
    -Force `
    -ErrorAction SilentlyContinue

if (Test-Path -LiteralPath $installRoot) {
    Remove-Item -LiteralPath $installRoot -Recurse -Force
}

if ($RemoveSettings) {
    $settingsRoot = [System.IO.Path]::GetFullPath(
        (Join-Path $env:LOCALAPPDATA 'MorphCursor'))
    $expectedSettingsRoot = [System.IO.Path]::GetFullPath(
        (Join-Path $env:LOCALAPPDATA 'MorphCursor'))
    if (-not $settingsRoot.Equals(
            $expectedSettingsRoot,
            [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'Unexpected settings target.'
    }
    Remove-Item -LiteralPath $settingsRoot `
        -Recurse `
        -Force `
        -ErrorAction SilentlyContinue
}

if (-not $Quiet) {
    Write-Host 'MorphCursor was uninstalled.'
    if (-not $RemoveSettings) {
        Write-Host 'Personal presets were preserved. Use -RemoveSettings to delete them.'
    }
}
