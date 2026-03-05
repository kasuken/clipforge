using System.Runtime.InteropServices;
using System.Text;

namespace ClipForge.Interop;

/// <summary>
/// Centralized P/Invoke declarations for Win32 API calls.
/// </summary>
internal static partial class NativeMethods
{
    #region Delegates

    /// <summary>
    /// Delegate for EnumWindows callback.
    /// </summary>
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    /// <summary>
    /// Delegate for EnumDisplayMonitors callback.
    /// </summary>
    public delegate bool MonitorEnumDelegate(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    #endregion

    #region Structures

    /// <summary>
    /// Win32 RECT structure.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>
    /// Win32 MONITORINFOEX structure with device name.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    #endregion

    #region Constants - Window Messages

    /// <summary>
    /// Hotkey message.
    /// </summary>
    public const int WM_HOTKEY = 0x0312;

    /// <summary>
    /// Get icon message.
    /// </summary>
    public const uint WM_GETICON = 0x007F;

    #endregion

    #region Constants - Virtual Key Codes

    /// <summary>
    /// F8 virtual key code.
    /// </summary>
    public const int VK_F8 = 0x77;

    /// <summary>
    /// F9 virtual key code.
    /// </summary>
    public const int VK_F9 = 0x78;

    #endregion

    #region Constants - Hotkey Modifiers

    /// <summary>
    /// No modifier key.
    /// </summary>
    public const int MOD_NONE = 0x0000;

    #endregion

    #region Constants - PrintWindow Flags

    /// <summary>
    /// Renders the full content of the window, including DirectComposition visual tree.
    /// </summary>
    public const uint PW_RENDERFULLCONTENT = 2;

    #endregion

    #region Constants - ShowWindow Commands

    /// <summary>
    /// Restores a minimized window.
    /// </summary>
    public const int SW_RESTORE = 9;

    #endregion

    #region Constants - Icon Sizes

    /// <summary>
    /// Small icon (16x16).
    /// </summary>
    public static readonly IntPtr ICON_SMALL = new IntPtr(0);

    /// <summary>
    /// Small icon (alternative).
    /// </summary>
    public static readonly IntPtr ICON_SMALL2 = new IntPtr(2);

    #endregion

    #region Constants - GetClassLong Indices

    /// <summary>
    /// Handle to the icon associated with the class.
    /// </summary>
    public const int GCL_HICON = -14;

    /// <summary>
    /// Handle to the small icon associated with the class.
    /// </summary>
    public const int GCL_HICONSM = -34;

    #endregion

    #region Constants - Monitor Info Flags

    /// <summary>
    /// Indicates this is the primary display monitor.
    /// </summary>
    public const int MONITORINFOF_PRIMARY = 0x00000001;

    #endregion

    #region Window Functions

    /// <summary>
    /// Retrieves the dimensions of the bounding rectangle of the specified window.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

    /// <summary>
    /// Enumerates all top-level windows on the screen.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

    /// <summary>
    /// Determines whether the specified window is visible.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    /// <summary>
    /// Determines whether the specified window is minimized (iconic).
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    /// <summary>
    /// Copies the text of the specified window's title bar into a buffer.
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    /// <summary>
    /// Retrieves the length of the specified window's title bar text.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    /// <summary>
    /// Retrieves the identifier of the thread that created the specified window.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>
    /// Copies a visual window into the specified device context.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    /// <summary>
    /// Sends the specified message to a window.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Sets the specified window's show state.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    /// <summary>
    /// Brings the thread that created the specified window into the foreground and activates the window.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>
    /// Brings the specified window to the top of the Z order.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    /// <summary>
    /// Retrieves a handle to the foreground window.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    /// <summary>
    /// Attaches or detaches the input processing mechanism of one thread to that of another thread.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    #endregion

    #region Class Information Functions

    /// <summary>
    /// Retrieves the specified value from the WNDCLASSEX structure (64-bit).
    /// </summary>
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtr")]
    private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);

    /// <summary>
    /// Retrieves the specified value from the WNDCLASSEX structure (32-bit).
    /// </summary>
    [DllImport("user32.dll", EntryPoint = "GetClassLong")]
    private static extern IntPtr GetClassLong32(IntPtr hWnd, int nIndex);

    /// <summary>
    /// Retrieves the specified value from the WNDCLASSEX structure (platform-aware).
    /// </summary>
    public static IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8
            ? GetClassLongPtr64(hWnd, nIndex)
            : GetClassLong32(hWnd, nIndex);
    }

    #endregion

    #region Hotkey Functions

    /// <summary>
    /// Defines a system-wide hot key.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

    /// <summary>
    /// Frees a hot key previously registered by the calling thread.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    #endregion

    #region Monitor Functions

    /// <summary>
    /// Enumerates display monitors that intersect a region.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumDelegate lpfnEnum, IntPtr dwData);

    /// <summary>
    /// Retrieves information about a display monitor.
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    #endregion

    #region Cursor Functions

    /// <summary>
    /// CURSORINFO structure for GetCursorInfo.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CURSORINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }

    /// <summary>
    /// POINT structure.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    /// <summary>
    /// ICONINFO structure for GetIconInfo.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    /// <summary>
    /// Cursor is showing.
    /// </summary>
    public const int CURSOR_SHOWING = 0x00000001;

    /// <summary>
    /// Retrieves information about the global cursor.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool GetCursorInfo(ref CURSORINFO pci);

    /// <summary>
    /// Retrieves the current cursor position.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    /// <summary>
    /// Retrieves information about the specified icon or cursor.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

    /// <summary>
    /// Draws an icon or cursor into the specified device context.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool DrawIcon(IntPtr hDC, int X, int Y, IntPtr hIcon);

    /// <summary>
    /// Draws an icon or cursor with extended options.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon,
        int cxWidth, int cyHeight, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

    /// <summary>
    /// Deletes a GDI object.
    /// </summary>
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr hObject);

    /// <summary>
    /// Copies an icon.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern IntPtr CopyIcon(IntPtr hIcon);

    /// <summary>
    /// Destroys an icon.
    /// </summary>
    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>
    /// DI_NORMAL flag for DrawIconEx - draws with default size and colors.
    /// </summary>
    public const uint DI_NORMAL = 0x0003;

    #endregion
}
