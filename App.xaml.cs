using System;
using System.Windows;
using System.Windows.Threading;
using CefSharp;
using CefSharp.Wpf;

namespace Browser;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ThemeManager.Init();
        AppSettings.Load();
        InitializeCef();

        var main = new MainWindow();
        MainWindow = main;
        main.Show();
    }

    private static void InitializeCef()
    {
        var settings = new CefSettings
        {
            CachePath = AppSettings.Current.CacheDir,
            BrowserSubprocessPath = System.IO.Path.Combine(AppContext.BaseDirectory, "CefSharp.BrowserSubprocess.exe"),
            LogFile = System.IO.Path.Combine(AppSettings.Dir, "debug.log"),
            Locale = "zh-CN",
            MultiThreadedMessageLoop = false,
        };

        settings.CefCommandLineArgs.Add("locale", "zh-CN");
        settings.CefCommandLineArgs.Add("enable-extensions", "1");
        settings.CefCommandLineArgs.Add("disable-pinch", "1");

        if (!string.IsNullOrWhiteSpace(AppSettings.Current.ProxyServer))
            settings.CefCommandLineArgs.Add("proxy-server", AppSettings.Current.ProxyServer);

        Cef.Initialize(settings, performDependencyCheck: false);

        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(8)
        };
        timer.Tick += (_, _) => Cef.DoMessageLoopWork();
        timer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { Cef.Shutdown(); } catch { }
        base.OnExit(e);
    }
}
