# 获取读取器（vendor/tosu）

本仓库**不包含** `tosu.exe`（约 102MB 的二进制，且为 GPL-3.0 单独授权）。
运行或打包前先执行本脚本，把指定版本的读取器放到 `vendor/tosu/`。

```powershell
# 用法：pwsh -File tools/fetch-tosu.ps1 [-Source <本地已有的 vendor\tosu 目录>]
param(
    [string]$Source = "",
    [string]$Version = "2026.1117.0",
    [string]$ExpectedSha256 = "1D947EF34AC629995AB88764551566315B1D2F61AD3BEEEA2E36354DB9C207C7"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dest = Join-Path $root "vendor\tosu"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

if ($Source) {
    Copy-Item (Join-Path $Source "*") $dest -Recurse -Force
} else {
    Write-Host "请从发布页下载 AutOsu 读取器 $Version（含 tosu.exe、SOURCE.zip、许可与修改说明），"
    Write-Host "解压后把 vendor\tosu 目录内容放到：$dest"
    Write-Host "或再次运行并指定 -Source <解压出来的 vendor\tosu 路径>"
    exit 1
}

$exe = Join-Path $dest "tosu.exe"
if (-not (Test-Path $exe)) { throw "缺少 tosu.exe" }
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash
if ($hash -ne $ExpectedSha256) {
    throw "tosu.exe 校验不符：`n  期望 $ExpectedSha256`n  实际 $hash`n如确认是授权的新版本，请同时更新本脚本里的 ExpectedSha256。"
}
Write-Host "OK：tosu.exe 已就位并通过 SHA256 校验（$Version）"
Write-Host "注意：vendor/tosu 依 GPL-3.0 授权，分发时必须同时提供同目录的 SOURCE.zip。"
