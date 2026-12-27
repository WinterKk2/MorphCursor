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
    # An explicitly installed Windows theme is independent of the app.
    # Keep its cursor files and the backup needed to undo that choice.
    if (Test-Path -LiteralPath $settingsRoot -PathType Container) {
        $root = Get-Item -LiteralPath $settingsRoot -Force
        if ($root.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            throw 'Cannot safely clean a redirected settings directory.'
        }
        foreach ($item in Get-ChildItem -LiteralPath $settingsRoot -Force) {
            if ($item.Name -in @('installed-cursors', 'installed-cursor-backup.json',
                    'cursor-scheme-backup.json', 'secure-desktop-cursors')) { continue }
            if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { continue }
            if ([System.IO.Path]::GetDirectoryName($item.FullName) -ne $expectedSettingsRoot) {
                throw 'Unexpected settings item.'
            }
            Remove-Item -LiteralPath $item.FullName -Recurse -Force
        }
        if (-not (Get-ChildItem -LiteralPath $settingsRoot -Force)) {
            Remove-Item -LiteralPath $settingsRoot -Force
        }
    }
}

if (-not $Quiet) {
    Write-Host 'MorphCursor was uninstalled.'
    if (-not $RemoveSettings) {
        Write-Host 'Personal presets were preserved. Use -RemoveSettings to delete them.'
    }
}
