using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickFolder.Models;

public class FolderItem : INotifyPropertyChanged
{
    private string _name = "";
    private string _path = "";

    public string Name
    {
        get => _name;
        set { if (_name != value) { _name = value; OnPropertyChanged(); } }
    }

    public string Path
    {
        get => _path;
        set
        {
            if (_path != value)
            {
                _path = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNetworkPath));
                OnPropertyChanged(nameof(IsFile));
            }
        }
    }

    [JsonIgnore]
    public bool IsNetworkPath =>
        _path.StartsWith(@"\\", StringComparison.Ordinal) ||
        (_path.Length >= 2 && char.ToUpperInvariant(_path[0]) == 'Z' && _path[1] == ':');

    [JsonIgnore]
    public bool IsFile =>
        !string.IsNullOrEmpty(_path) &&
        !_path.StartsWith(@"\\", StringComparison.Ordinal) &&
        File.Exists(_path);

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public class CategoryGroup : INotifyPropertyChanged
{
    private string _name = "";

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    public string Name
    {
        get => _name;
        set { if (_name != value) { _name = value; OnPropertyChanged(); } }
    }

    public ObservableCollection<FolderItem> Items { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public class AppConfig
{
    public ObservableCollection<CategoryGroup> Categories { get; set; } = new();
    public string SelectedCategoryId { get; set; } = "";
    public string ViewMode { get; set; } = "Grid"; // "Grid" or "List"
    public string SkinId { get; set; } = "dark"; // "dark", "shenmemao", "batiao", "yushao"
    public bool AutoHideOnDeactivate { get; set; } = true;
    public double WindowWidth { get; set; } = 740;
    public double WindowHeight { get; set; } = 560;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
}

public static class DataStore
{
    public static string DataFilePath =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "folders.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(DataFilePath))
            {
                var json = File.ReadAllText(DataFilePath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json, JsonOpts);
                if (cfg != null && cfg.Categories.Count > 0)
                {
                    if (string.IsNullOrEmpty(cfg.SelectedCategoryId) ||
                        !cfg.Categories.Any(c => c.Id == cfg.SelectedCategoryId))
                    {
                        cfg.SelectedCategoryId = cfg.Categories[0].Id;
                    }
                    return cfg;
                }
            }
        }
        catch
        {
            // Fall through to default seed
        }

        var seeded = CreateInitialConfig();
        Save(seeded);
        return seeded;
    }

    public static void Save(AppConfig config)
    {
        try
        {
            var json = JsonSerializer.Serialize(config, JsonOpts);
            var tmp = DataFilePath + ".tmp";
            File.WriteAllText(tmp, json, new System.Text.UTF8Encoding(false));
            File.Move(tmp, DataFilePath, overwrite: true);
        }
        catch
        {
            // Best-effort save
        }
    }

    private static AppConfig CreateInitialConfig()
    {
        var common = new CategoryGroup
        {
            Id = "common",
            Name = "常用",
            Items = new ObservableCollection<FolderItem>
            {
                new() { Name = "0000_CODE", Path = @"F:\0000_CODE" },
                new() { Name = "0001_NOTE", Path = @"F:\0001_NOTE" },
                new() { Name = "0003_DATA", Path = @"F:\0003_DATA" },
                new() { Name = "0011_DEBUG", Path = @"F:\0011_DEBUG" },
                new() { Name = "0013_Ubuntu_develop", Path = @"D:\0013_Ubuntu_develop" },
                new() { Name = "0014_Android_develop", Path = @"D:\0014_Android_develop" },
                new() { Name = "0015_Server_develop", Path = @"F:\0015_Server_develop" },
                new() { Name = "0016_rootfs", Path = @"F:\0016_rootfs" },
                new() { Name = "0018_rk标准附件", Path = @"F:\0018_rk标准附件" },
                new() { Name = "0020_Spacemit", Path = @"F:\0020_Spacemit" },
                new() { Name = "RKDevTool_v3", Path = @"F:\0002_TOOL\devtool\burn_image_tool\Android 11\RKDevTool_v3.13_for_window" },
                new() { Name = "ARM系统镜像", Path = @"\\192.168.0.210\测试2\ARM\ARM系统镜像" },
                new() { Name = "版型", Path = @"F:\0003_DATA\版型" },
            }
        };

        var quick = new CategoryGroup
        {
            Id = "quick",
            Name = "快速访问",
            Items = new ObservableCollection<FolderItem>
            {
                new() { Name = "下载", Path = @"F:\download" },
                new() { Name = "临时文件", Path = @"F:\临时文件" },
                new() { Name = "dtb", Path = @"F:\dtb" },
                new() { Name = "RK3588_linux_5.10.160", Path = @"Z:\RK3588_linux_5.10.160\RK3588_linux_5.10.160" },
                new() { Name = "rk3568_linux_4.19", Path = @"Z:\rk3568_linux_4.19" },
                new() { Name = "spacemit_test", Path = @"F:\0020_Spacemit\K1\spacemit_test" },
                new() { Name = "RK3568 文档 —— 正点原子", Path = @"F:\0003_DATA\RK3568 文档 —— 正点原子" },
                new() { Name = "witheart.github.io", Path = @"F:\myblog\witheart.github.io" },
            }
        };

        return new AppConfig
        {
            Categories = new ObservableCollection<CategoryGroup> { common, quick },
            SelectedCategoryId = common.Id,
            ViewMode = "Grid",
            WindowWidth = 740,
            WindowHeight = 560
        };
    }
}
