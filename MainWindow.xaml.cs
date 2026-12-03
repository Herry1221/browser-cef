using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using CefSharp;
using CefSharp.Wpf;

namespace Browser;

public partial class MainWindow : Window
{
    private sealed class TabEntry
    {
        public ChromiumWebBrowser Browser;
        public Border Container;
        public TextBlock TitleText;
        public Button CloseButton;
        public string Title = "新标签页";
    }

    private readonly List<TabEntry> _tabs = new();
    private TabEntry _active;

    private static readonly Brush TabSelectedBg = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)));
    private static readonly Brush TabSelectedBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6)));
    private static readonly Brush TabHoverBg = Freeze(new SolidColorBrush(Color.FromRgb(0xE7, 0xEA, 0xED)));
    private static readonly Brush TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(0x1F, 0x23, 0x28)));
    private static readonly Brush TextSecondary = Freeze(new SolidColorBrush(Color.FromRgb(0x5C, 0x63, 0x6A)));
    private static readonly Brush AccentBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0x67, 0xC0)));
    private static readonly Brush LineBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xE1, 0xE4, 0xE8)));

    private static Brush Freeze(Brush b) { b.Freeze(); return b; }

    public MainWindow()
    {
        InitializeComponent();
        RootBorder.Margin = new Thickness(0);
        AddTab(AppSettings.Current.HomePageUrl(), select: true);
    }

    private TabEntry CreateTab(string url)
    {
        var browser = new ChromiumWebBrowser(url) { Visibility = Visibility.Collapsed };

        var entry = new TabEntry { Browser = browser };

        var title = new TextBlock
        {
            Text = "新标签页",
            FontSize = 12.5,
            Foreground = TextSecondary,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 150,
        };

        var close = new Button
        {
            Content = "\uE8BB",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 9,
            Width = 18,
            Height = 18,
            Margin = new Thickness(8, 0, 0, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = TextSecondary,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "关闭标签页",
        };
        close.Click += (_, _) => CloseTab(entry);

        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        stack.Children.Add(title);
        stack.Children.Add(close);

        var container = new Border
        {
            Child = stack,
            Height = 32,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 0, 10, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
        };

        container.MouseLeftButtonDown += (s, e) =>
        {
            SelectTab(entry);
            e.Handled = true;
        };
        container.MouseEnter += (_, _) =>
        {
            if (!ReferenceEquals(entry, _active))
                container.Background = TabHoverBg;
        };
        container.MouseLeave += (_, _) => ApplyTabVisual(entry);

        entry.Container = container;
        entry.TitleText = title;
        entry.CloseButton = close;

        browser.TitleChanged += (_, _) =>
        {
            var t = browser.Title;
            entry.Title = string.IsNullOrWhiteSpace(t) ? "新标签页" : t;
            title.Text = entry.Title;
            title.Foreground = ReferenceEquals(entry, _active) ? TextPrimary : TextSecondary;
        };

        browser.AddressChanged += (_, _) =>
        {
            if (ReferenceEquals(entry, _active))
                AddressBar.Text = browser.Address ?? "";
        };

        browser.LoadingStateChanged += (_, e) =>
        {
            if (ReferenceEquals(entry, _active))
                ReloadBtn.Content = e.IsLoading ? "\uE711" : "\uE72C";
        };

        _tabs.Add(entry);
        TabStrip.Children.Add(container);
        ContentHost.Children.Add(browser);
        return entry;
    }

    private void AddTab(string url, bool select)
    {
        var entry = CreateTab(url);
        if (select) SelectTab(entry);
    }

    private void SelectTab(TabEntry entry)
    {
        if (entry == null) return;
        _active = entry;

        foreach (var t in _tabs)
        {
            var isActive = ReferenceEquals(t, entry);
            t.Browser.Visibility = isActive ? Visibility.Visible : Visibility.Collapsed;
            ApplyTabVisual(t);
        }

        AddressBar.Text = entry.Browser.Address ?? "";
        ReloadBtn.Content = entry.Browser.IsLoading ? "\uE711" : "\uE72C";
        SetNavEnabled(entry.Browser);
        entry.Browser.Focus();
    }

    private void ApplyTabVisual(TabEntry entry)
    {
        var isActive = ReferenceEquals(entry, _active);
        entry.Container.Background = isActive ? TabSelectedBg : Brushes.Transparent;
        entry.Container.BorderBrush = isActive ? TabSelectedBorder : Brushes.Transparent;
        entry.TitleText.Foreground = isActive ? TextPrimary : TextSecondary;
    }

    private void SetNavEnabled(ChromiumWebBrowser browser)
    {
        var b = browser?.GetBrowser();
        BackBtn.IsEnabled = b != null && b.CanGoBack;
        ForwardBtn.IsEnabled = b != null && b.CanGoForward;
    }

    private ChromiumWebBrowser ActiveBrowser => _active?.Browser;

    private void CloseTab(TabEntry entry)
    {
        var index = _tabs.IndexOf(entry);
        _tabs.Remove(entry);
        TabStrip.Children.Remove(entry.Container);
        ContentHost.Children.Remove(entry.Browser);
        try { entry.Browser.Dispose(); } catch { }

        if (_tabs.Count == 0)
        {
            AddTab(AppSettings.Current.HomePageUrl(), true);
            return;
        }

        if (ReferenceEquals(entry, _active))
            SelectTab(_tabs[Math.Min(index, _tabs.Count - 1)]);
    }

    private void OnNewTab(object sender, RoutedEventArgs e) => AddTab(AppSettings.Current.HomePageUrl(), true);

    private void OnOpenInNewTab(object sender, RoutedEventArgs e)
    {
        var url = (AddressBar.Text ?? "").Trim();
        if (string.IsNullOrEmpty(url)) return;
        AddTab(url.Contains("://") ? url : "https://" + url, true);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.T:
                    AddTab(AppSettings.Current.HomePageUrl(), true);
                    e.Handled = true;
                    return;
                case Key.W:
                    if (_active != null) CloseTab(_active);
                    e.Handled = true;
                    return;
                case Key.L:
                    AddressBar.Focus();
                    AddressBar.SelectAll();
                    e.Handled = true;
                    return;
            }
        }
        base.OnPreviewKeyDown(e);
    }

    private void OnAddressKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        NavigateTo(AddressBar.Text);
        e.Handled = true;
    }

    private void NavigateTo(string input)
    {
        var text = (input ?? "").Trim();
        if (string.IsNullOrEmpty(text)) return;

        var b = ActiveBrowser;
        if (b == null) return;

        var target = LooksLikeUrl(text)
            ? (text.Contains("://") ? text : "https://" + text)
            : AppSettings.Current.BuildSearchUrl(text);

        b.Load(target);
    }

    private static bool LooksLikeUrl(string s) =>
        s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        s.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
        s.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ||
        s.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase) ||
        s.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) ||
        System.Text.RegularExpressions.Regex.IsMatch(s, @"^[\w.-]+\.\w{2,}(/|$)");

    private void OnBack(object sender, RoutedEventArgs e)
    {
        ActiveBrowser?.GetBrowser()?.GoBack();
        SetNavEnabled(ActiveBrowser);
    }

    private void OnForward(object sender, RoutedEventArgs e)
    {
        ActiveBrowser?.GetBrowser()?.GoForward();
        SetNavEnabled(ActiveBrowser);
    }

    private void OnReload(object sender, RoutedEventArgs e)
    {
        var b = ActiveBrowser?.GetBrowser();
        if (b == null) return;
        if (ActiveBrowser.IsLoading) b.StopLoad();
        else b.Reload();
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        var win = new SettingsWindow { Owner = this };
        win.ShowDialog();
    }

    private void OnAddressGotFocus(object sender, RoutedEventArgs e)
    {
        AddressBorder.BorderBrush = AccentBorder;
        AddressBar.SelectAll();
    }

    private void OnAddressLostFocus(object sender, RoutedEventArgs e)
    {
        AddressBorder.BorderBrush = LineBorder;
    }

    // ---------- 自定义窗口外层 ----------

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseWindow(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged(object sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;

        // WindowChrome 最大化时会把内容撑出屏幕，收紧边距并去掉调整边框
        RootBorder.Margin = maximized ? new Thickness(7) : new Thickness(0);
        RootBorder.CornerRadius = new CornerRadius(maximized ? 0 : 8);

        if (WindowChrome.GetWindowChrome(this) is WindowChrome wc)
            wc.ResizeBorderThickness = maximized ? new Thickness(0) : new Thickness(6);

        MaxBtn.Content = maximized ? "\uE923" : "\uE922";
        MaxBtn.ToolTip = maximized ? "还原" : "最大化";
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (var t in _tabs.ToArray())
        {
            try { t.Browser.Dispose(); } catch { }
        }
        _tabs.Clear();
        base.OnClosed(e);
    }
}
