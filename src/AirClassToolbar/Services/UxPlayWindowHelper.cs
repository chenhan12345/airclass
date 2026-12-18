using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AirClassToolbar.Services;

public static class UxPlayWindowHelper
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(IntPtr hWnd);

    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    public static bool TryGetMonitorRect(IntPtr hwnd, out RECT monitorRect)
    {
        monitorRect = default;
        try
        {
            IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMon, ref mi) && mi.rcMonitor.Width > 0 && mi.rcMonitor.Height > 0)
                {
                    monitorRect = mi.rcMonitor;
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    public static IntPtr FindUxPlayWindow()
    {
        try
        {
            var pids = new HashSet<uint>();
            foreach (var p in Process.GetProcessesByName("uxplay"))
            {
                try { pids.Add((uint)p.Id); } catch { }
            }
            if (pids.Count == 0) return IntPtr.Zero;

            IntPtr preferred = IntPtr.Zero;
            IntPtr largest = IntPtr.Zero;
            long largestArea = 0;

            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (!pids.Contains(pid)) return true;

                if (!GetWindowRect(hwnd, out RECT rect)) return true;
                if (rect.Width < 100 || rect.Height < 100) return true;

                int len = GetWindowTextLength(hwnd);
                string title = "";
                if (len > 0)
                {
                    var sb = new StringBuilder(len + 1);
                    GetWindowText(hwnd, sb, sb.Capacity);
                    title = sb.ToString();
                }

                if (title.Contains("UxPlay", StringComparison.OrdinalIgnoreCase) ||
                    title.Contains("Direct3D", StringComparison.OrdinalIgnoreCase) ||
                    title.Contains("GStreamer", StringComparison.OrdinalIgnoreCase))
                {
                    preferred = hwnd;
                    return false;
                }

                long area = (long)rect.Width * rect.Height;
                if (area > largestArea)
                {
                    largestArea = area;
                    largest = hwnd;
                }
                return true;
            }, IntPtr.Zero);

            return preferred != IntPtr.Zero ? preferred : largest;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }
}
