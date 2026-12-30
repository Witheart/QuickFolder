using System.Runtime.InteropServices;
using System.Text;

namespace QuickFolder.Native;

internal static class Win32
{
    public const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int SW_RESTORE = 9;
    public const int SW_SHOWMINIMIZED = 2;
    public const int WM_ACTIVATE = 0x0006;
    public const int WA_INACTIVE = 0;
    public const uint GA_ROOT = 2;
    public const int VK_LBUTTON = 0x01;
    public const int VK_RBUTTON = 0x02;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT Point);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SetCurrentProcessExplicitAppUserModelID(string AppID);

    public static string GetWindowClassName(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return string.Empty;
        var sb = new StringBuilder(256);
        _ = GetClassName(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public static bool IsTaskbarWindow(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return false;
        var root = GetAncestor(hWnd, GA_ROOT);
        if (root == IntPtr.Zero) root = hWnd;
        var cls = GetWindowClassName(root);
        return cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow";
    }

    public static bool IsExplorerOrDesktop(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return false;
        var root = GetAncestor(hWnd, GA_ROOT);
        if (root == IntPtr.Zero) root = hWnd;
        var cls = GetWindowClassName(root);
        return cls is "CabinetWClass" or "ExploreWClass" or "Progman" or "WorkerW";
    }

    public static bool IsForegroundTaskbar() => IsTaskbarWindow(GetForegroundWindow());

    public static bool IsMouseOverTaskbar()
    {
        if (!GetCursorPos(out var pt)) return false;
        var h = WindowFromPoint(pt);
        return IsTaskbarWindow(h);
    }

    public static bool IsMouseOverExplorerOrDesktop()
    {
        if (!GetCursorPos(out var pt)) return false;
        var h = WindowFromPoint(pt);
        return IsExplorerOrDesktop(h);
    }

    public static bool IsLeftMouseDown() => (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
    public static bool IsAnyMouseDragButtonDown() =>
        ((GetAsyncKeyState(VK_LBUTTON) | GetAsyncKeyState(VK_RBUTTON)) & 0x8000) != 0;

    public static void SetTopmostNoActivate(IntPtr hwnd, bool topmost)
    {
        if (hwnd == IntPtr.Zero) return;
        _ = SetWindowPos(hwnd, topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void ConfigureWindowDwm(IntPtr hwnd)
    {
        int disableTransitions = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_TRANSITIONS_FORCEDISABLED, ref disableTransitions, sizeof(int));

        int darkMode = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
    }
}
