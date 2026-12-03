using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CefSharp;

namespace Browser;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();

        HomeBox.Text = AppSettings.Current.HomeUrl;
        DownloadBox.Text = AppSettings.Current.DownloadDir;
        CacheBox.Text = AppSettings.Current.CacheDir;
        ProxyBox.Text = AppSettings.Current.ProxyServer;
        EngineTemplateBox.Text = AppSettings.Current.SearchTemplate;

        SelectEngine(AppSettings.Current.SearchTemplate);

        AboutBox.Text =
            $"浏览器 —— WPF 外壳 + Chromium 内核（CefSharp / CEF）\n" +
            $"CEF 版本：{Cef.CefVersion}\n" +
            $"Chromium 版本：{Cef.ChromiumVersion}\n" +
            $"配置目录：{AppSettings.Dir}";
    }

    private void SelectEngine(string template)
    {
        foreach (var obj in EngineBox.Items)
        {
            if (obj is ComboBoxItem ci && (ci.Tag as string) == template)
            {
                EngineBox.SelectedItem = ci;
                return;
            }
        }
        EngineBox.SelectedIndex = EngineBox.Items.Count - 1;
        EngineTemplateBox.IsEnabled = true;
    }

    private void OnEngineChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EngineBox.SelectedItem is not ComboBoxItem ci) return;
        var tag = ci.Tag as string ?? "";
        if (tag == "custom")
        {
            EngineTemplateBox.IsEnabled = true;
        }
        else
        {
            EngineTemplateBox.IsEnabled = false;
            EngineTemplateBox.Text = tag;
        }
    }

    private void OnPickDownload(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "选择下载目录" };
        if (dlg.ShowDialog(this) == true) DownloadBox.Text = dlg.FolderName;
    }

    private void OnOpenCache(object sender, RoutedEventArgs e)
    {
        var dir = CacheBox.Text;
        if (Directory.Exists(dir))
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void OnClearCache(object sender, RoutedEventArgs e)
    {
        var dir = CacheBox.Text;
        if (!Directory.Exists(dir)) return;

        if (MessageBox.Show(this, "要删除缓存目录中的全部文件吗？", "清除缓存",
                MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

        try
        {
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.Delete(f);
            MessageBox.Show(this, "缓存已清除。", "完成");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "部分缓存文件正在被占用，请关闭浏览器后重试：\n" + ex.Message, "清除缓存");
        }
    }

    private void OnLoadExtension(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "选择已解压的扩展目录（含 manifest.json）" };
        if (dlg.ShowDialog(this) != true) return;

        var dir = dlg.FolderName;
        if (!File.Exists(Path.Combine(dir, "manifest.json")))
        {
            ExtensionLog.Text = "该目录里找不到 manifest.json。";
            return;
        }

        try
        {
            var ctx = Cef.GetGlobalRequestContext();
            var mi = ctx.GetType().GetMethod("LoadExtension");
            if (mi == null)
            {
                ExtensionLog.Text =
                    $"当前 CefSharp（CEF {Cef.CefVersion}）未暴露 LoadExtension，无法加载扩展。\n" +
                    "扩展支持在不同 CefSharp 版本间反复变动，这个版本下该功能不可用。";
                return;
            }

            var ps = mi.GetParameters();
            var args = new object[ps.Length];
            if (ps.Length > 0) args[0] = dir;
            mi.Invoke(ctx, args);
            ExtensionLog.Text = $"已提交加载：{dir}";
        }
        catch (Exception ex)
        {
            ExtensionLog.Text = "加载失败：" + (ex.InnerException?.Message ?? ex.Message);
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var t = EngineTemplateBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(t) || !t.Contains("{q}"))
        {
            MessageBox.Show(this, "搜索模板必须包含 {q} 占位符。", "设置",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        AppSettings.Current.SearchTemplate = t;
        AppSettings.Current.HomeUrl = HomeBox.Text?.Trim() ?? "";
        AppSettings.Current.DownloadDir = DownloadBox.Text?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(CacheBox.Text?.Trim())) AppSettings.Current.CacheDir = CacheBox.Text.Trim();
        AppSettings.Current.ProxyServer = ProxyBox.Text?.Trim() ?? "";
        AppSettings.Current.Save();

        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
