using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CefSharp;
using CefSharp.Wpf;

namespace Browser;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddTab(AppSettings.Current.HomePageUrl(), select: true);
    }

    private ChromiumWebBrowser ActiveBrowser =>
        (Tabs.SelectedItem as TabItem)?.Content as ChromiumWebBrowser;

    private TabItem AddTab(string url, bool select)
    {
        var browser = new ChromiumWebBrowser(url);
        var item = new TabItem { Content = browser, Header = "新标签页" };

        browser.TitleChanged += (_, _) =>
        {
            var t = browser.Title;
            item.Header = string.IsNullOrWhiteSpace(t) ? "新标签页" : t;
        };

        browser.AddressChanged += (_, _) =>
        {
            if (ReferenceEquals(Tabs.SelectedItem, item))
                AddressBar.Text = browser.Address ?? "";
        };

        browser.LoadingStateChanged += (_, e) =>
        {
            if (ReferenceEquals(Tabs.SelectedItem, item))
                ReloadBtn.Content = e.IsLoading ? "✕" : "⟳";
        };

        Tabs.Items.Add(item);
        if (select) Tabs.SelectedItem = item;
        browser.Focus();
        return item;
    }

    private void OnNewTab(object sender, RoutedEventArgs e) => AddTab(AppSettings.Current.HomePageUrl(), true);

    private void OnCloseCurrentTab(object sender, RoutedEventArgs e)
    {
        if (Tabs.SelectedItem is TabItem item) CloseTab(item);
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
                    OnCloseCurrentTab(null, null);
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

    private void CloseTab(TabItem item)
    {
        if (item.Content is ChromiumWebBrowser b)
        {
            b.Dispose();
            item.Content = null;
        }
        Tabs.Items.Remove(item);
        if (Tabs.Items.Count == 0) AddTab(AppSettings.Current.HomePageUrl(), true);
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var b = ActiveBrowser;
        if (b == null) return;
        AddressBar.Text = b.Address ?? "";
        ReloadBtn.Content = b.IsLoading ? "✕" : "⟳";
        b.Focus();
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

    private void OnBack(object sender, RoutedEventArgs e) => ActiveBrowser?.GetBrowser()?.GoBack();
    private void OnForward(object sender, RoutedEventArgs e) => ActiveBrowser?.GetBrowser()?.GoForward();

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
}
