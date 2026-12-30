using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickFolder.Models;

public sealed record SkinDefinition(
    string Id,
    string DisplayName,
    string DefaultStatus,
    string? MascotAssetName,
    bool IsDark,
    string BgBase,
    string BgTitleBar,
    string BgSidebar,
    string BgStatusBar,
    string BgCard,
    string BgCardHover,
    string BgInput,
    string BgButton,
    string BgButtonHover,
    string BgButtonPressed,
    string BgCategorySelected,
    string BgMenu,
    string BgMenuHover,
    string BorderOuter,
    string BorderSubtle,
    string BorderCard,
    string BorderCardHover,
    string Accent,
    string AccentHover,
    string TextPrimary,
    string TextSecondary,
    string TextMuted,
    string ScrollThumb,
    string DropOverlayBg,
    string DropOverlayBorder,
    string DropOverlayTitle,
    string DropOverlaySub
);

public static class ThemeManager
{
    public static readonly SkinDefinition Dark = new(
        Id: "dark",
        DisplayName: "默认暗黑",
        DefaultStatus: "直接拖入文件夹即可添加 · 拖到任务栏图标悬停也可弹出",
        MascotAssetName: null,
        IsDark: true,
        BgBase: "#1A1A1E",
        BgTitleBar: "#151519",
        BgSidebar: "#151519",
        BgStatusBar: "#141418",
        BgCard: "#23232A",
        BgCardHover: "#2D2D37",
        BgInput: "#222229",
        BgButton: "#28282F",
        BgButtonHover: "#34343E",
        BgButtonPressed: "#3E3E4A",
        BgCategorySelected: "#2A2A36",
        BgMenu: "#23232A",
        BgMenuHover: "#353542",
        BorderOuter: "#383844",
        BorderSubtle: "#2A2A32",
        BorderCard: "#2E2E37",
        BorderCardHover: "#484858",
        Accent: "#3A96DD",
        AccentHover: "#4AA8F0",
        TextPrimary: "#F2F2F5",
        TextSecondary: "#C8C8D2",
        TextMuted: "#7E7E8E",
        ScrollThumb: "#42424E",
        DropOverlayBg: "#CC1A2636",
        DropOverlayBorder: "#4CC2FF",
        DropOverlayTitle: "#7CD4FF",
        DropOverlaySub: "#B8DCF0"
    );

    public static readonly SkinDefinition Shenmemao = new(
        Id: "shenmemao",
        DisplayName: "什么猫",
        DefaultStatus: "什么猫 (• ‿ •) ？？？ · 拖入文件夹即可添加",
        MascotAssetName: "shenmemao.png",
        IsDark: false,
        BgBase: "#F8F8F6",
        BgTitleBar: "#EFEFED",
        BgSidebar: "#F1F1EE",
        BgStatusBar: "#EBEBE8",
        BgCard: "#FFFFFF",
        BgCardHover: "#FFF3F5",
        BgInput: "#FFFFFF",
        BgButton: "#FFFFFF",
        BgButtonHover: "#F5F5F2",
        BgButtonPressed: "#E8E8E4",
        BgCategorySelected: "#FFE8EC",
        BgMenu: "#FFFFFF",
        BgMenuHover: "#FFE8EC",
        BorderOuter: "#262626",
        BorderSubtle: "#DFDFDA",
        BorderCard: "#D6D6D0",
        BorderCardHover: "#262626",
        Accent: "#FF6B81",
        AccentHover: "#FF8295",
        TextPrimary: "#1E1E1E",
        TextSecondary: "#4E4E4E",
        TextMuted: "#868686",
        ScrollThumb: "#C8C8C2",
        DropOverlayBg: "#E6FFF4F6",
        DropOverlayBorder: "#FF6B81",
        DropOverlayTitle: "#E04F67",
        DropOverlaySub: "#6A5558"
    );

    public static readonly SkinDefinition Batiao = new(
        Id: "batiao",
        DisplayName: "呆猫八条",
        DefaultStatus: "呆猫八条 ฅ^•ﻌ•^ฅ 正在斜眼盯着你的文件夹 · 拖入即可添加",
        MascotAssetName: "batiao.png",
        IsDark: false,
        BgBase: "#F2F4F7",
        BgTitleBar: "#E5E9F0",
        BgSidebar: "#E9EDF3",
        BgStatusBar: "#E1E6EE",
        BgCard: "#FFFFFF",
        BgCardHover: "#FFFAE6",
        BgInput: "#FFFFFF",
        BgButton: "#FAFBFC",
        BgButtonHover: "#FFF6D6",
        BgButtonPressed: "#F7EAB8",
        BgCategorySelected: "#FFF3C4",
        BgMenu: "#FFFFFF",
        BgMenuHover: "#FFF3C4",
        BorderOuter: "#2B2D34",
        BorderSubtle: "#D4DAE3",
        BorderCard: "#CFD6E0",
        BorderCardHover: "#E5B832",
        Accent: "#E2B228",
        AccentHover: "#ECC244",
        TextPrimary: "#22252C",
        TextSecondary: "#4F5665",
        TextMuted: "#838B9B",
        ScrollThumb: "#BCC4D1",
        DropOverlayBg: "#E6FFFBE8",
        DropOverlayBorder: "#E2B228",
        DropOverlayTitle: "#B88B14",
        DropOverlaySub: "#6B6249"
    );

    public static readonly SkinDefinition Yushao = new(
        Id: "yushao",
        DisplayName: "鱼烧",
        DefaultStatus: "鱼烧：对不起，一次接不了那么多单 · 拖入文件夹即可添加",
        MascotAssetName: "yushao.png",
        IsDark: false,
        BgBase: "#FBF6EE",
        BgTitleBar: "#F3E8D8",
        BgSidebar: "#F5ECE0",
        BgStatusBar: "#EFE3D1",
        BgCard: "#FFFFFF",
        BgCardHover: "#FFF3E0",
        BgInput: "#FFFFFF",
        BgButton: "#FFFDF9",
        BgButtonHover: "#FDEBD2",
        BgButtonPressed: "#F7DBB5",
        BgCategorySelected: "#FDE7C8",
        BgMenu: "#FFFDF9",
        BgMenuHover: "#FDE7C8",
        BorderOuter: "#6E4E32",
        BorderSubtle: "#E5D5BF",
        BorderCard: "#E2D0B8",
        BorderCardHover: "#D9822B",
        Accent: "#D9822B",
        AccentHover: "#E8943D",
        TextPrimary: "#2E2218",
        TextSecondary: "#5E4936",
        TextMuted: "#947D68",
        ScrollThumb: "#D3BDA2",
        DropOverlayBg: "#E6FFF4E3",
        DropOverlayBorder: "#D9822B",
        DropOverlayTitle: "#B56414",
        DropOverlaySub: "#75583D"
    );

    public static readonly IReadOnlyList<SkinDefinition> All = new[] { Dark, Shenmemao, Batiao, Yushao };

    public static SkinDefinition GetById(string? id) =>
        All.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? Dark;

    public static void ApplyToApplication(SkinDefinition skin)
    {
        var res = Application.Current.Resources;
        SetBrush(res, "BgBase", skin.BgBase);
        SetBrush(res, "BgTitleBar", skin.BgTitleBar);
        SetBrush(res, "BgSidebar", skin.BgSidebar);
        SetBrush(res, "BgStatusBar", skin.BgStatusBar);
        SetBrush(res, "BgCard", skin.BgCard);
        SetBrush(res, "BgCardHover", skin.BgCardHover);
        SetBrush(res, "BgInput", skin.BgInput);
        SetBrush(res, "BgButton", skin.BgButton);
        SetBrush(res, "BgButtonHover", skin.BgButtonHover);
        SetBrush(res, "BgButtonPressed", skin.BgButtonPressed);
        SetBrush(res, "BgCategorySelected", skin.BgCategorySelected);
        SetBrush(res, "BgMenu", skin.BgMenu);
        SetBrush(res, "BgMenuHover", skin.BgMenuHover);
        SetBrush(res, "BorderOuter", skin.BorderOuter);
        SetBrush(res, "BorderSubtle", skin.BorderSubtle);
        SetBrush(res, "BorderCard", skin.BorderCard);
        SetBrush(res, "BorderCardHover", skin.BorderCardHover);
        SetBrush(res, "AccentBrush", skin.Accent);
        SetBrush(res, "AccentHoverBrush", skin.AccentHover);
        SetBrush(res, "TextPrimary", skin.TextPrimary);
        SetBrush(res, "TextSecondary", skin.TextSecondary);
        SetBrush(res, "TextMuted", skin.TextMuted);
        SetBrush(res, "ScrollThumb", skin.ScrollThumb);
        SetBrush(res, "DropOverlayBg", skin.DropOverlayBg);
        SetBrush(res, "DropOverlayBorder", skin.DropOverlayBorder);
        SetBrush(res, "DropOverlayTitle", skin.DropOverlayTitle);
        SetBrush(res, "DropOverlaySub", skin.DropOverlaySub);
    }

    public static ImageSource? LoadMascotImage(SkinDefinition skin)
    {
        if (string.IsNullOrEmpty(skin.MascotAssetName)) return null;

        // 1. Allow user custom override in <AppDir>\skins\<name>.png
        var customPath = Path.Combine(AppContext.BaseDirectory, "skins", skin.MascotAssetName);
        if (File.Exists(customPath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(customPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { }
        }

        // 2. Fallback to built-in embedded WPF resource
        try
        {
            var packUri = new Uri($"pack://application:,,,/Assets/Skins/{skin.MascotAssetName}", UriKind.Absolute);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = packUri;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
