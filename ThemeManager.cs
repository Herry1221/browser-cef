using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Browser;

/// <summary>跟着 Windows 的浅色/深色设置切换配色，并通过事件通知外壳重绘</summary>
public static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsDark { get; private set; }

    public static event Action Changed;

    private static ResourceDictionary FindPalette()
    {
        foreach (var d in Application.Current.Resources.MergedDictionaries)
        {
            if (d.Contains("WindowBg")) return d;
        }
        return null;
    }

    public static void Init()
    {
        Apply(ReadSystemDark(), raiseEvent: false);

        try
        {
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category != UserPreferenceCategory.General) return;
                var app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(new Action(() => Apply(ReadSystemDark(), raiseEvent: true)));
            };
        }
        catch { /* 无权限时忽略 */ }
    }

    private static bool ReadSystemDark()
    {
        try
        {
            var v = Registry.GetValue($"HKEY_CURRENT_USER\\{PersonalizeKey}", "AppsUseLightTheme", 1);
            return Convert.ToInt32(v ?? 1) == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void Apply(bool dark, bool raiseEvent)
    {
        IsDark = dark;

        var uri = dark ? "/Themes/Dark.xaml" : "/Themes/Light.xaml";
        var palette = new ResourceDictionary { Source = new Uri(uri, UriKind.Relative) };

        var existing = FindPalette();
        if (existing != null)
        {
            var idx = Application.Current.Resources.MergedDictionaries.IndexOf(existing);
            Application.Current.Resources.MergedDictionaries.Remove(existing);
            Application.Current.Resources.MergedDictionaries.Insert(idx, palette);
        }
        else
        {
            Application.Current.Resources.MergedDictionaries.Add(palette);
        }

        if (raiseEvent) Changed?.Invoke();
    }

    /// <summary>从当前调色板取画笔，供代码里创建的控件使用</summary>
    public static Brush Brush(string key)
    {
        var v = Application.Current.TryFindResource(key);
        return v as Brush ?? Brushes.Transparent;
    }
}
