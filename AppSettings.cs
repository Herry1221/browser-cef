using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Browser;

public sealed class AppSettings
{
    [JsonIgnore]
    public static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser");

    [JsonIgnore]
    private static string FilePath => Path.Combine(Dir, "settings.json");

    public string SearchTemplate { get; set; } = "https://www.bing.com/search?q={q}";
    public string HomeUrl { get; set; } = "";
    public string DownloadDir { get; set; } = "";
    public string CacheDir { get; set; } = "";
    public string ProxyServer { get; set; } = "";

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var s = JsonSerializer.Deserialize<AppSettings>(json);
                if (s != null) Current = s;
            }
        }
        catch
        {
            Current = new AppSettings();
        }
        if (string.IsNullOrWhiteSpace(Current.CacheDir)) Current.CacheDir = Path.Combine(Dir, "Cache");
        if (string.IsNullOrWhiteSpace(Current.DownloadDir))
            Current.DownloadDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public string BuildSearchUrl(string keyword) =>
        SearchTemplate.Replace("{q}", Uri.EscapeDataString(keyword));

    public string HomePageUrl()
    {
        if (!string.IsNullOrWhiteSpace(HomeUrl)) return HomeUrl;
        var local = Path.Combine(AppContext.BaseDirectory, "Home", "home.html");
        return new Uri(local).AbsoluteUri;
    }
}
