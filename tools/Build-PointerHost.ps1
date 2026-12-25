[CmdletBinding()]
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\artifacts\access'),
    [string]$CertificateThumbprint,
    [uri]$TimestampServer
)
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\src\MorphCursor.PointerHost')).Path
$folder = [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetFullPath($Output)).FullName
$binary = Join-Path $folder 'MorphCursor.PointerHost.exe'
$resource = Join-Path $folder 'host.res'
$compiler = (Get-Command 'g++.exe' -CommandType Application).Source
$windres = (Get-Command 'windres.exe' -CommandType Application).Source
if ((& $compiler -dumpmachine) -notmatch '^x86_64-w64-mingw32') { throw 'Requires MinGW-w64 x64.' }
if ($CertificateThumbprint) {
    $id = $CertificateThumbprint.Replace(' ', '')
    if ($id -notmatch '^[A-Fa-f0-9]{40}$') { throw 'Expected a certificate thumbprint.' }
    $cert = Get-ChildItem -Path Cert:\CurrentUser\My,Cert:\LocalMachine\My -CodeSigningCert |
        Where-Object { $_.Thumbprint -eq $id -and $_.HasPrivateKey -and $_.Verify() } |
        Select-Object -First 1
    if (!$cert) { throw 'A trusted code signing certificate with its private key is required.' }
}
Push-Location -LiteralPath $src
try {
    & $windres host.rc -O coff -o $resource
    if ($LASTEXITCODE -ne 0) { throw 'Failed to embed the UIAccess manifest.' }
    & $compiler -std=c++17 -O2 -Wall -Wextra -Werror -s -static -municode -mwindows '-Wl,--nxcompat,--dynamicbase' pointer.cpp $resource -o $binary -ldwmapi -lgdi32 -luser32 -ladvapi32
    if ($LASTEXITCODE -ne 0) { throw 'Pointer host build failed.' }
} finally { Pop-Location }
if ($CertificateThumbprint) {
    $options = @{FilePath = $binary; Certificate = $cert; HashAlgorithm = 'SHA256'; IncludeChain = 'NotRoot'}
    if ($TimestampServer) { $options.TimestampServer = $TimestampServer.AbsoluteUri }
    $signed = Set-AuthenticodeSignature @options
    if ($signed.Status -ne 'Valid') { throw "Signing failed. $($signed.StatusMessage)" }
} else {
    Write-Warning 'Unsigned development artifact. Windows will not grant UIAccess until it is signed and installed.'
}
Get-FileHash -LiteralPath $binary -Algorithm SHA256
