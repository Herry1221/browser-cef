# 浏览器（WPF 外壳 + Chromium 内核）

WPF 做外壳，CefSharp（Chromium Embedded Framework，Chromium 135+）做内核。

## 结构

```
Browser.csproj          # net8.0-windows + WPF + CefSharp.Wpf.NETCore
App.xaml / App.xaml.cs   # 启动时 InitializeCef，用 DispatcherTimer 驱动 CEF 消息泵
MainWindow.xaml(.cs)     # 工具栏 + TabControl 多标签
SettingsWindow.xaml(.cs) # 设置页
AppSettings.cs           # settings.json 读写
Home/home.html           # 极简首页
build.ps1                # 一键：解析版本 -> restore -> build -> 校验 CEF -> dist
.github/workflows/build.yml  # windows-latest 自动编译并发布 release
```

## 功能

- 多标签页：TabControl，每标签一个 ChromiumWebBrowser；Ctrl+T / Ctrl+W / Ctrl+L
- 地址栏：完整地址直达，关键字走默认搜索引擎；前进/后退/刷新
- 极简首页：一个居中的搜索框
- 设置页：搜索引擎、主页、下载目录、缓存目录、代理、扩展加载、版本信息

## 构建

```powershell
pwsh -File .\build.ps1
```

或直接用 GitHub Actions：push 后自动在 windows-latest 编译，产物发布在 Releases。

## 三个边界

1. 没有 chrome://settings，设置页是本工程自写的 WPF 页面；要原版 Chrome 设置页只能改 Chromium 源码。
2. 扩展是 CEF 的实验性支持，只能加载未打包扩展，chrome.* API 仅支持子集。
3. CEF 不等于 Chrome：编解码、同步、自动更新、沙箱策略都不同。

首次启动会在 %LOCALAPPDATA%\Browser 建 settings.json、Cache、debug.log，白屏优先看 debug.log。
