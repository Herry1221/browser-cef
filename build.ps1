#Requires -Version 7.0
<#
.SYNOPSIS
    一键构建「浏览器」：解析最新 CefSharp(>=135) 版本 -> 还原 -> 编译 -> 校验 CEF 运行时文件 -> 输出 dist
.EXAMPLE
    pwsh -File .\build.ps1
.EXAMPLE
    pwsh -File .\build.ps1 -Mirror "https://mirrors.huaweicloud.com/repository/nuget/v3/index.json" -Clean
#>
param(
    [switch]$Clean,
    [string]$Mirror = "",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "Browser.csproj"
$tf   = "net8.0-windows10.0.19041.0"
$rid  = "win-x64"

function Step($text) { Write-Host "`n=== $text ===" -ForegroundColor Cyan }

Step "1/6 环境检查"
if ($env:OS -ne "Windows_NT") { throw "这个脚本必须在 Windows 上运行（WPF + CEF 都是 Windows 专属）。" }

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue)?.Source
if (-not $dotnet) { throw "没找到 dotnet SDK。装 .NET 8 SDK。" }
$sdks = & dotnet --list-sdks
Write-Host "dotnet: $dotnet"
Write-Host ($sdks -join "`n")
if (-not ($sdks -match "8\.|\b9\.|\b10\.")) { throw "需要 .NET 8 或更高版本的 SDK。" }
if (-not (Test-Path (Join-Path $root "Home\home.html"))) { throw "缺少 Home\home.html。" }

Step "2/6 解析 CefSharp(Chromium >= 135) 版本"
$pkgIndex = "https://api.nuget.org/v3-flatcontainer/cefsharp.wpf.netcore/index.json"
try {
    $resp = Invoke-RestMethod -Uri $pkgIndex -TimeoutSec 30
} catch {
    throw "拉取 nuget 版本索引失败：$($_.Exception.Message)（可加 -Mirror 指定镜像后再试）"
}

$versions = @($resp.versions | Where-Object { $_ -notmatch "-" })
$ge135 = @($versions | Where-Object { [int](($_ -split "\.")[0]) -ge 135 })
if ($ge135.Count -eq 0) { throw "nuget 上没有 >=135 的 CefSharp.Wpf.NETCore 版本。" }

$sorted = $ge135 | Sort-Object { try { [version]$_ } catch { [version]"0.0.1" } }
$target = $sorted[-1]

$gpLine = (& dotnet nuget locals global-packages --list) -join ""
$globalPackages = ($gpLine -replace "global-packages: ", "").Trim()

Write-Host "选中版本: CefSharp.Wpf.NETCore $target" -ForegroundColor Green
Write-Host "nuget 包目录: $globalPackages"

$content = Get-Content $proj -Raw
$content = [regex]::Replace($content, '(Include="CefSharp\.Wpf\.NETCore" Version=")[^"]+(")', "`${1}$target`${2}")
Set-Content -Path $proj -Value $content -Encoding UTF8

if ($Mirror) {
    Step "3/6 写入 nuget.config 镜像: $Mirror"
    $cfg = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="mirror" value="$Mirror" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
    Set-Content -Path (Join-Path $root "nuget.config") -Value $cfg -Encoding UTF8
}

Step "4/6 还原 + 编译"
Push-Location $root
try {
    if ($Clean) {
        Write-Host "清理 bin / obj ..."
        Remove-Item -Recurse -Force (Join-Path $root "bin"), (Join-Path $root "obj") -ErrorAction SilentlyContinue
    }
    & dotnet restore $proj -r $rid | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "restore 失败" }
    & dotnet build $proj -c $Configuration -r $rid --self-contained true -p:Platform=x64 --no-restore | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "编译失败" }
} finally {
    Pop-Location
}

$outDir = Join-Path $root "bin\$Configuration\$tf\$rid"
if (-not (Test-Path (Join-Path $outDir "Browser.exe"))) { throw "没找到输出 Browser.exe：$outDir" }

Step "5/6 校验 CEF 运行时文件"
$required = @(
    "Browser.exe", "CefSharp.dll", "CefSharp.Core.dll", "CefSharp.Core.Runtime.dll",
    "CefSharp.Wpf.dll", "CefSharp.BrowserSubprocess.exe", "CefSharp.BrowserSubprocess.Core.dll",
    "libcef.dll", "chrome_elf.dll", "icudtl.dat", "v8_context_snapshot.bin", "snapshot_blob.bin",
    "resources.pak", "chrome_100_percent.pak", "chrome_200_percent.pak", "d3dcompiler_47.dll", "libGLESv2.dll", "libEGL.dll"
)

$nugetPkg = Join-Path $globalPackages "cefsharp.wpf.netcore\$target\runtimes\win-x64\native"
$missing = @()
foreach ($f in $required) {
    if (-not (Test-Path (Join-Path $outDir $f))) { $missing += $f }
}
if (-not (Test-Path (Join-Path $outDir "locales"))) { $missing += "locales" }

if ($missing.Count -gt 0) {
    Write-Host "缺失以下 CEF 文件，尝试从 nuget 缓存补齐：" -ForegroundColor Yellow
    $missing | ForEach-Object { Write-Host "  - $_" }
    if (Test-Path $nugetPkg) {
        Copy-Item (Join-Path $nugetPkg "*") $outDir -Recurse -Force
        $localesSrc = Join-Path $nugetPkg "locales"
        if (Test-Path $localesSrc) { Copy-Item $localesSrc $outDir -Recurse -Force }
        Write-Host "已从 $nugetPkg 补齐。" -ForegroundColor Green
    } else {
        throw "nuget 缓存里没有 native 目录：$nugetPkg"
    }
} else {
    Write-Host "CEF 运行时文件齐全。" -ForegroundColor Green
}

Step "6/6 生成 dist"
$dist = Join-Path $root "dist"
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist | Out-Null
Copy-Item (Join-Path $outDir "*") $dist -Recurse -Force
Copy-Item (Join-Path $dist "Browser.exe") (Join-Path $dist "浏览器.exe") -Force

$sizeMb = [math]::Round(((Get-ChildItem $dist -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 1)
Write-Host ""
Write-Host "构建完成：" -ForegroundColor Green
Write-Host "  可执行文件：$(Join-Path $dist '浏览器.exe')"
Write-Host "  版本：CefSharp $target"
Write-Host "  目录体积：$sizeMb MB"
