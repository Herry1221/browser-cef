using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Browser;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            MessageBox.Show("程序出现异常：\r\n\r\n" + args.Exception.Message +
                            "\r\n\r\n详细信息已写入 " + Path.Combine(AppSettings.Dir, "error.log"),
                            "浏览器", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) LogError(ex);
        };

        ThemeManager.Init();
        AppSettings.Load();
        InitializeCef();

        var main = new MainWindow();
        MainWindow = main;
        main.Show();
    }

    private static void LogError(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Dir);
            File.AppendAllText(Path.Combine(AppSettings.Dir, "error.log"),
                "==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ====\r\n" + ex + "\r\n\r\n");
        }
        catch { }
    }

    private static void InitializeCef()
    {
        var settings = new CefSharp.CefSettings
        {
            CachePath = AppSettings.Current.CacheDir,
            BrowserSubprocessPath = Path.Combine(AppContext.BaseDirectory, "CefSharp.BrowserSubprocess.exe"),
            LogFile = Path.Combine(AppSettings.Dir, "debug.log"),
            Locale = "zh-CN",
            MultiThreadedMessageLoop = false,
        };

        settings.CefCommandLineArgs.Add("locale", "zh-CN");
        settings.CefCommandLineArgs.Add("enable-extensions", "1");
        settings.CefCommandLineArgs.Add("disable-pinch", "1");

        if (!string.IsNullOrWhiteSpace(AppSettings.Current.ProxyServer))
            settings.CefCommandLineArgs.Add("proxy-server", AppSettings.Current.ProxyServer);

        CefSharp.Cef.Initialize(settings, performDependencyCheck: false);

        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(8)
        };
        timer.Tick += (_, _) => CefSharp.Cef.DoMessageLoopWork();
        timer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { CefSharp.Cef.Shutdown(); } catch { }
        base.OnExit(e);
    }
}
