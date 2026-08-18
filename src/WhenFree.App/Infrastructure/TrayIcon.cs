using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace WhenFree.App.Infrastructure;

internal sealed class TrayIcon : IDisposable
{
    private const int WmApp = 0x8000;
    private const int TrayMessage = WmApp + 41;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmRButtonUp = 0x0205;
    private const uint NimAdd = 0x00000000;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmReturnCmd = 0x0100;
    private const uint ImageIcon = 1;
    private const uint LoadFromFile = 0x0010;
    private const uint LoadDefaultSize = 0x0040;
    private static readonly nuint SubclassId = 0x5746;
    private readonly IntPtr _window;
    private readonly SubclassProc _subclassProc;
    private NotifyIconData _data;
    private readonly Action _open;
    private readonly Action _settings;
    private readonly Action _exit;

    public TrayIcon(Window window, Action open, Action settings, Action exit)
    {
        _window = WinRT.Interop.WindowNative.GetWindowHandle(window);
        _open = open;
        _settings = settings;
        _exit = exit;
        _subclassProc = WindowProc;
        SetWindowSubclass(_window, _subclassProc, SubclassId, 0);

        _data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _window,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = TrayMessage,
            hIcon = LoadImage(IntPtr.Zero, Path.Combine(AppContext.BaseDirectory, "Assets", "WhenFree.ico"), ImageIcon, 0, 0, LoadFromFile | LoadDefaultSize),
            szTip = "WhenFree — waiting quietly"
        };
        ShellNotifyIcon(NimAdd, ref _data);
    }

    private IntPtr WindowProc(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam, nuint id, nuint data)
    {
        if (message == TrayMessage)
        {
            var mouseMessage = unchecked((int)(long)lParam);
            if (mouseMessage == WmLButtonDblClk) _open();
            else if (mouseMessage == WmRButtonUp) ShowMenu();
        }
        return DefSubclassProc(hWnd, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, MfString, 1, "Open WhenFree");
        AppendMenu(menu, MfString, 2, "Operations");
        AppendMenu(menu, MfString, 3, "Settings");
        AppendMenu(menu, MfSeparator, 0, null);
        AppendMenu(menu, MfString, 4, "Exit");
        GetCursorPos(out var point);
        SetForegroundWindow(_window);
        var command = TrackPopupMenu(menu, TpmReturnCmd, point.X, point.Y, 0, _window, IntPtr.Zero);
        DestroyMenu(menu);
        if (command is 1 or 2) _open();
        else if (command == 3) _settings();
        else if (command == 4) _exit();
    }

    public void Dispose()
    {
        ShellNotifyIcon(NimDelete, ref _data);
        RemoveWindowSubclass(_window, _subclassProc, SubclassId);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize; public IntPtr hWnd; public uint uID; public uint uFlags; public uint uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState; public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion; public uint dwInfoFlags;
        public Guid guidItem; public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X; public int Y; }
    private delegate IntPtr SubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, nuint id, nuint data);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")] private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadImageW")] private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int x, int y, uint flags);
    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string? text);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
}
