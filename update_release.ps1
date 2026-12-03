param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"

if (-not $Version) {
    $latestTag = git describe --tags --abbrev=0 2>$null
    if ($latestTag -match "^v(\d+)\.(\d+)\.(\d+)$") {
        $major = [int]$Matches[1]
        $minor = [int]$Matches[2]
        $patch = [int]$Matches[3] + 1
        $Version = "v$major.$minor.$patch"
    } else {
        $Version = "v1.0.0"
    }
}

Write-Host "准备发布版本: $Version" -ForegroundColor Cyan

git add .
$status = git status --porcelain
if ($status) {
    git commit -m "chore: release $Version"
}

git push origin HEAD
git tag $Version
git push origin $Version

Write-Host "已推送 $Version，GitHub Actions 将自动构建 MyRes.exe 并发布 Release！" -ForegroundColor Green
