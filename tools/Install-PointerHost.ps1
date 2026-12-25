[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$SignedFile,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$CertificateThumbprint
)
$ErrorActionPreference = 'Stop'
if (![Environment]::Is64BitProcess) { throw 'Use a 64-bit PowerShell.' }
$source = (Resolve-Path -LiteralPath $SignedFile).Path
if ([IO.Path]::GetFileName($source) -ne 'MorphCursor.PointerHost.exe') { throw 'Unexpected file name.' }
$handle = [IO.File]::Open($source, 'Open', 'Read', 'Read')
try {
    $signature = Get-AuthenticodeSignature -LiteralPath $source
    if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
        $signature.SignerCertificate.Thumbprint -ne $CertificateThumbprint) {
        throw 'Expected a valid, trusted Authenticode signature from the specified signing certificate.'
    }
    $root = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'MorphCursor'
    $dir = Join-Path $root 'Accessibility'
    $target = Join-Path $dir 'MorphCursor.PointerHost.exe'
    if (!$PSCmdlet.ShouldProcess($target, 'Install signed MorphCursor pointer display helper')) { return }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Administrator installation required.' }
    foreach ($folder in $root,$dir) {
        if (!(Test-Path -LiteralPath $folder)) { [void][IO.Directory]::CreateDirectory($folder) }
        if (((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw 'Refusing a redirected installation directory.'
        }
    }
    # Updating requires removing the old helper after disabling the option.
    $output = [IO.File]::Open($target, 'CreateNew', 'Write', 'None')
    try { $handle.CopyTo($output) } finally { $output.Dispose() }
    $installed = Get-AuthenticodeSignature -LiteralPath $target
    if ($installed.Status -ne 'Valid' -or $installed.SignerCertificate.Thumbprint -ne $CertificateThumbprint) {
        throw 'Installed signature verification failed.'
    }
    Write-Output $target
} finally { $handle.Dispose() }
