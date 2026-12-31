<#
.SYNOPSIS
    通过 GitHub Releases 原生下载量统计 MorphCursor Rust Beta 测试版的尝鲜占比（零遥测、免服务器）。
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Check-BetaAdoption.ps1
#>
param(
    [string]$Repo = 'WinterKk2/MorphCursor',
    [string]$StableBaselineTag = 'v7.3.10'
)

$ErrorActionPreference = 'Stop'
$headers = @{
    'User-Agent' = 'MorphCursor-Release-Stats'
    'Accept'     = 'application/vnd.github+json'
}
if ($env:GITHUB_TOKEN) {
    $headers['Authorization'] = "Bearer $($env:GITHUB_TOKEN)"
}

$releases = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases?per_page=30" -Headers $headers

function Get-ZipDownloads($release) {
    if (-not $release -or -not $release.assets) { return 0 }
    return ($release.assets |
        Where-Object { $_.name -like 'MorphCursor-*-windows-x64.zip' } |
        Measure-Object -Property download_count -Sum).Sum
}

$stable = $releases | Where-Object { $_.tag_name -eq $StableBaselineTag } | Select-Object -First 1
$rustBetas = $releases | Where-Object { -not $_.draft -and $_.prerelease -and $_.tag_name -match '^R\d+\.\d+' }

$stableDownloads = [int64](Get-ZipDownloads $stable)
$betaDownloads = [int64]0

Write-Host ''
Write-Host "=== MorphCursor Beta 尝鲜下载统计 ($Repo) ===" -ForegroundColor Cyan
Write-Host ("正式版基准 ({0}): {1} 次下载" -f $StableBaselineTag, $stableDownloads)

if (-not $rustBetas) {
    Write-Host '当前仓库尚未发布 Rust Beta (R1.x) Pre-release。' -ForegroundColor Yellow
} else {
    foreach ($b in $rustBetas) {
        $count = [int64](Get-ZipDownloads $b)
        $betaDownloads += $count
        Write-Host ("Rust 测试版 ({0}): {1} 次下载" -f $b.tag_name, $count)
    }
}

$total = $stableDownloads + $betaDownloads
if ($stableDownloads -gt 0) {
    $vsStable = [Math]::Round(($betaDownloads * 100.0) / $stableDownloads, 2)
    $share = [Math]::Round(($betaDownloads * 100.0) / $total, 2)
    Write-Host ''
    Write-Host ("Beta / 正式版下载比: {0}% ({1} / {2})" -f $vsStable, $betaDownloads, $stableDownloads) -ForegroundColor Green
    Write-Host ("Beta 占总下载比例:   {0}% ({1} / {2})" -f $share, $betaDownloads, $total) -ForegroundColor Green
} else {
    Write-Host ''
    Write-Host ("总计 Rust Beta 下载: {0} 次（正式版基准 {1} 尚无下载量）" -f $betaDownloads, $StableBaselineTag) -ForegroundColor Yellow
}
Write-Host ''
