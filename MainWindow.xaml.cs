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
        public string PendingUrl;
    }

    private const double MaxTabWidth = 220;
    private const double MinTabWidth = 66;

    private readonly List<TabEntry> _tabs = new();
    private TabEntry _active;

    private TabEntry _dragTab;
    private Point _dragStart;
    private bool _dragging;

    private bool _addressFocused;

    public MainWindow()
    {
        InitializeComponent();

        ThemeManager.Changed += OnThemeChanged;
        TabScroll.PreviewMouseWheel += OnTabWheel;

        AddTab(AppSettings.Current.HomePageUrl(), true);
        RelayoutTabs();
    }

    // ---------------- 标签页 ----------------

    private TabEntry CreateTab(string url)
    {
        var browser = new ChromiumWebBrowser(url) { Visibility = Visibility.Collapsed };
        var entry = new TabEntry { Browser = browser };

        var title = new TextBlock
        {
            Text = "新标签页",
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ThemeManager.Brush("TextSecondary"),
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
            Foreground = ThemeManager.Brush("TextSecondary"),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "关闭标签页",
        };
        close.MouseEnter += (_, _) => close.Background = ThemeManager.Brush("HoverBg");
        close.MouseLeave += (_, _) => close.Background = Brushes.Transparent;
        close.Click += (_, _) => CloseTab(entry);

        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        stack.Children.Add(title);
        stack.Children.Add(close);

        var container = new Border
        {
            Child = stack,
            Height = 32,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 0, 8, 0),
            Margin = new Thickness(0, 0, 6, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
        };

        container.MouseEnter += (_, _) =>
        {
            if (!ReferenceEquals(entry, _active))
                container.Background = ThemeManager.Brush("HoverBg");
        };
        container.MouseLeave += (_, _) => ApplyTabVisual(entry);
        container.MouseLeftButtonDown += (_, e) => BeginDrag(entry, e);
        container.MouseMove += (_, e) => ContinueDrag(entry, e);
        container.MouseLeftButtonUp += (_, _) => EndDrag();
        container.LostMouseCapture += (_, _) => EndDrag();

        entry.Container = container;
        entry.TitleText = title;
        entry.CloseButton = close;

        browser.TitleChanged += (_, _) =>
        {
            var t = browser.Title;
            entry.Title = string.IsNullOrWhiteSpace(t) ? "新标签页" : t;
            title.Text = entry.Title;
            title.ToolTip = entry.Title;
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

        // CEF 浏览器是异步创建的：初始化完成之前不能碰 GetBrowser()
        browser.IsBrowserInitializedChanged += (_, _) =>
        {
            if (!browser.IsBrowserInitialized) return;

            var pending = entry.PendingUrl;
            if (!string.IsNullOrEmpty(pending))
            {
                entry.PendingUrl = null;
                try { browser.Load(pending); } catch { }
            }

            if (ReferenceEquals(entry, _active))
            {
                AddressBar.Text = browser.Address ?? "";
                ReloadBtn.Content = SafeIsLoading(browser) ? "\uE711" : "\uE72C";
                SetNavEnabled(browser);
            }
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
        RelayoutTabs();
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
        ReloadBtn.Content = SafeIsLoading(entry.Browser) ? "\uE711" : "\uE72C";
        SetNavEnabled(entry.Browser);
        entry.Browser.Focus();

        try { entry.Container.BringIntoView(); } catch { }
    }

    private void ApplyTabVisual(TabEntry entry)
    {
        var isActive = ReferenceEquals(entry, _active);
        entry.Container.Background = isActive ? ThemeManager.Brush("TabSelectedBg") : Brushes.Transparent;
        entry.Container.BorderBrush = isActive ? ThemeManager.Brush("TabSelectedBorder") : Brushes.Transparent;
        entry.TitleText.Foreground = ThemeManager.Brush(isActive ? "TextPrimary" : "TextSecondary");
    }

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

        RelayoutTabs();
    }

    // ---------------- 拖拽重排 ----------------

    private void BeginDrag(TabEntry entry, MouseButtonEventArgs e)
    {
        SelectTab(entry);
        e.Handled = true;

        if (e.LeftButton != MouseButtonState.Pressed) return;
        _dragTab = entry;
        _dragStart = e.GetPosition(TabStrip);
        _dragging = false;
        entry.Container.CaptureMouse();
    }

    private void ContinueDrag(TabEntry entry, MouseEventArgs e)
    {
        if (!ReferenceEquals(_dragTab, entry)) return;
        if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }

        var p = e.GetPosition(TabStrip);
        if (!_dragging && Math.Abs(p.X - _dragStart.X) > 10)
        {
            _dragging = true;
            entry.Container.Opacity = 0.55;
        }

        if (!_dragging) return;

        var target = TabIndexAt(p.X, entry);
        if (target >= 0) MoveTab(entry, target);
    }

    private void EndDrag()
    {
        if (_dragTab != null)
        {
            _dragTab.Container.Opacity = 1;
            if (_dragTab.Container.IsMouseCaptured) _dragTab.Container.ReleaseMouseCapture();
        }
        _dragging = false;
        _dragTab = null;
    }

    private int TabIndexAt(double x, TabEntry moving)
    {
        for (var i = 0; i < _tabs.Count; i++)
        {
            var t = _tabs[i];
            if (t == moving) continue;

            var offset = t.Container.TransformToAncestor(TabStrip).Transform(new Point(0, 0));
            var center = offset.X + t.Container.ActualWidth / 2;
            if (x < center) return i;
        }
        return _tabs.Count - 1;
    }

    private void MoveTab(TabEntry entry, int target)
    {
        var from = _tabs.IndexOf(entry);
        if (from == target || target < 0 || target >= _tabs.Count) return;

        _tabs.RemoveAt(from);
        _tabs.Insert(target, entry);

        TabStrip.Children.Remove(entry.Container);
        TabStrip.Children.Insert(target, entry.Container);
    }

    // ---------------- 标签宽度自适应 + 滚动 ----------------

    private void RelayoutTabs()
    {
        if (_tabs.Count == 0) return;

        var avail = TabScroll.ActualWidth;
        if (avail < 80) return;

        var per = avail / _tabs.Count;
        var w = Math.Min(MaxTabWidth, Math.Max(MinTabWidth, per - 14));

        foreach (var t in _tabs)
        {
            t.Container.Width = w;
            var showTitle = w >= 92;
            t.TitleText.Visibility = showTitle ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnTabStripSizeChanged(object sender, SizeChangedEventArgs e) => RelayoutTabs();

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e) => RelayoutTabs();

    private void OnTabWheel(object sender, MouseWheelEventArgs e)
    {
        TabScroll.ScrollToHorizontalOffset(TabScroll.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    // ---------------- 工具栏与导航 ----------------

    private ChromiumWebBrowser ActiveBrowser => _active?.Browser;

    private static bool SafeIsLoading(ChromiumWebBrowser browser)
    {
        try { return browser != null && browser.IsBrowserInitialized && browser.IsLoading; }
        catch { return false; }
    }

    private void SetNavEnabled(ChromiumWebBrowser browser)
    {
        if (browser == null || !browser.IsBrowserInitialized)
        {
            BackBtn.IsEnabled = false;
            ForwardBtn.IsEnabled = false;
            return;
        }

        try
        {
            var b = browser.GetBrowser();
            BackBtn.IsEnabled = b != null && b.CanGoBack;
            ForwardBtn.IsEnabled = b != null && b.CanGoForward;
        }
        catch
        {
            BackBtn.IsEnabled = false;
            ForwardBtn.IsEnabled = false;
        }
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

        var entry = _active;
        if (entry == null) return;
        var browser = entry.Browser;

        var target = LooksLikeUrl(text)
            ? (text.Contains("://") ? text : "https://" + text)
            : AppSettings.Current.BuildSearchUrl(text);

        if (!browser.IsBrowserInitialized)
        {
            entry.PendingUrl = target;
            AddressBar.Text = target;
            return;
        }

        try { browser.Load(target); }
        catch { entry.PendingUrl = target; }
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
        var browser = ActiveBrowser;
        if (browser == null || !browser.IsBrowserInitialized) return;

        try { browser.GetBrowser()?.GoBack(); } catch { }
        SetNavEnabled(browser);
    }

    private void OnForward(object sender, RoutedEventArgs e)
    {
        var browser = ActiveBrowser;
        if (browser == null || !browser.IsBrowserInitialized) return;

        try { browser.GetBrowser()?.GoForward(); } catch { }
        SetNavEnabled(browser);
    }

    private void OnReload(object sender, RoutedEventArgs e)
    {
        var browser = ActiveBrowser;
        if (browser == null || !browser.IsBrowserInitialized) return;

        try
        {
            var b = browser.GetBrowser();
            if (b == null) return;
            if (SafeIsLoading(browser)) b.StopLoad();
            else b.Reload();
        }
        catch { }
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        var win = new SettingsWindow { Owner = this };
        win.ShowDialog();
    }

    private void OnAddressGotFocus(object sender, RoutedEventArgs e)
    {
        _addressFocused = true;
        AddressBorder.BorderBrush = ThemeManager.Brush("AccentColor");
        AddressBar.SelectAll();
    }

    private void OnAddressLostFocus(object sender, RoutedEventArgs e)
    {
        _addressFocused = false;
        AddressBorder.BorderBrush = ThemeManager.Brush("LineColor");
    }

    // ---------------- 主题与窗口外框 ----------------

    private void OnThemeChanged()
    {
        foreach (var t in _tabs)
        {
            t.TitleText.Foreground = ThemeManager.Brush(ReferenceEquals(t, _active) ? "TextPrimary" : "TextSecondary");
            t.CloseButton.Foreground = ThemeManager.Brush("TextSecondary");
            ApplyTabVisual(t);
        }
        AddressBorder.BorderBrush = ThemeManager.Brush(_addressFocused ? "AccentColor" : "LineColor");
    }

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

        RootBorder.Margin = maximized ? new Thickness(7) : new Thickness(0);
        RootBorder.CornerRadius = new CornerRadius(maximized ? 0 : 8);

        if (WindowChrome.GetWindowChrome(this) is WindowChrome wc)
            wc.ResizeBorderThickness = maximized ? new Thickness(0) : new Thickness(6);

        MaxBtn.Content = maximized ? "\uE923" : "\uE922";
        MaxBtn.ToolTip = maximized ? "还原" : "最大化";
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeManager.Changed -= OnThemeChanged;
        foreach (var t in _tabs.ToArray())
        {
            try { t.Browser.Dispose(); } catch { }
        }
        _tabs.Clear();
        base.OnClosed(e);
    }
}
