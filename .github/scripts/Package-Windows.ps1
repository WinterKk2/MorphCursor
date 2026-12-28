[CmdletBinding()]
param([string]$Tag)

$ErrorActionPreference = 'Stop'
[xml]$project = Get-Content -Raw -LiteralPath 'src/MorphCursor.App/MorphCursor.App.csproj'
$version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($version -notmatch '^\d+\.\d+\.\d+$' -or ($Tag -and $Tag -cne "v$version")) {
    throw "Project version '$version' is invalid or does not match tag '$Tag'."
}

$dir = 'artifacts/MorphCursor'
$fileVersion = (Get-Item -LiteralPath "$dir/MorphCursor.exe").VersionInfo.FileVersion
if ($fileVersion -ne "$version.0") {
    throw "Executable version '$fileVersion' does not match project version '$version'."
}

$notes = "docs/RELEASE-$version.md"
if (Test-Path -LiteralPath $notes -PathType Leaf) {
    if (!(Select-String -LiteralPath $notes -Pattern '^### 本版更新$' -Quiet)) {
        throw "Release notes must include the in-app highlights section."
    }
    Copy-Item -LiteralPath $notes -Destination $dir
    Copy-Item -LiteralPath 'docs/UIAccess.zh-CN.md' -Destination $dir
} elseif ($Tag) {
    throw "Missing release notes at $notes."
}

Copy-Item README.md,README.zh-CN.md,LICENSE,CHANGELOG.md,Install.cmd,Uninstall.cmd,StartupCheck.cmd -Destination $dir
Copy-Item SUPPORT.md,SUPPORT.zh-CN.md,SECURITY.md,SECURITY.zh-CN.md -Destination $dir
Copy-Item assets -Destination $dir -Recurse -Force
New-Item -ItemType Directory -Path "$dir/tools" -Force | Out-Null
Copy-Item tools/Install-MorphCursor.ps1,tools/Uninstall-MorphCursor.ps1 -Destination "$dir/tools"
& "$dir/tools/Install-MorphCursor.ps1" -ValidateOnly
& "$dir/tools/Uninstall-MorphCursor.ps1" -ValidateOnly

$name = "MorphCursor-$version-windows-x64"
$zip = "artifacts/$name.zip"
Compress-Archive -Path $dir -DestinationPath $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$hash  $name.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii

if ($env:GITHUB_OUTPUT) {
    "name=$name", "zip=$zip", "checksum=$zip.sha256", "notes=$notes" |
        Add-Content -LiteralPath $env:GITHUB_OUTPUT -Encoding utf8
}
