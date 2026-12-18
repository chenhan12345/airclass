using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using AirClassToolbar.Windows;

namespace AirClassToolbar.Services;

public enum SmartCropMode
{
    AutoBlackBars,
    IPadBrowserTopBar
}

public sealed class SmartCropService : IDisposable
{
    private const uint PW_RENDERFULLCONTENT = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hWnd, out UxPlayWindowHelper.RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromMilliseconds(1000) };
    private SmartCropOverlayWindow? _overlayWin;
    private IntPtr _targetHwnd = IntPtr.Zero;
    private UxPlayWindowHelper.RECT _sourceRect;
    private double _expectedAspect;

    public bool IsActive { get; private set; }
    public SmartCropMode CurrentMode { get; set; } = SmartCropMode.AutoBlackBars;

    public event Action<bool, string>? StateChanged;

    public SmartCropService()
    {
        _monitorTimer.Tick += OnMonitorTick;
    }

    public (bool Success, string Message) ToggleOrApply(Window ownerToolbar, SmartCropMode? modeOverride = null)
    {
        try
        {
            if (modeOverride.HasValue)
            {
                CurrentMode = modeOverride.Value;
                if (IsActive) Restore(silent: true);
            }
            else if (IsActive)
            {
                Restore(silent: false);
                return (true, "已還原投影畫面");
            }

            IntPtr hwnd = UxPlayWindowHelper.FindUxPlayWindow();
            if (hwnd == IntPtr.Zero)
            {
                return (false, "目前沒有偵測到投影畫面");
            }

            if (UxPlayWindowHelper.IsIconic(hwnd))
            {
                return (false, "投影視窗已最小化，請先恢復顯示");
            }

            if (!UxPlayWindowHelper.GetWindowRect(hwnd, out var winRect) ||
                winRect.Width < 120 || winRect.Height < 120)
            {
                return (false, "無法取得投影視窗尺寸");
            }

            Rectangle clientAreaInWindow = GetClientBoundsInWindow(hwnd, winRect);
            Rectangle cropRect = DetectCropRegion(hwnd, winRect, clientAreaInWindow, CurrentMode);

            if (cropRect.Width < clientAreaInWindow.Width * 0.35 ||
                cropRect.Height < clientAreaInWindow.Height * 0.35)
            {
                return (false, "有效畫面區域過小，已取消裁切以防誤裁");
            }

            int trimmedW = clientAreaInWindow.Width - cropRect.Width;
            int trimmedH = clientAreaInWindow.Height - cropRect.Height;
            if (trimmedW < 16 && trimmedH < 16)
            {
                return (false, "目前畫面沒有偵測到明顯黑邊");
            }

            _overlayWin ??= CreateOverlayWindow();
            _targetHwnd = hwnd;
            _sourceRect = winRect;
            _expectedAspect = (double)winRect.Width / Math.Max(1, winRect.Height);

            if (!_overlayWin.ShowCroppedSource(hwnd, cropRect, ownerToolbar))
            {
                Restore(silent: true);
                return (false, "DWM 畫面裁切啟動失敗，已恢復原畫面");
            }

            IsActive = true;
            _monitorTimer.Start();

            string modeName = CurrentMode == SmartCropMode.IPadBrowserTopBar
                ? "已套用模式 B（去頂欄＋黑邊）"
                : "已套用模式 A（智慧去黑邊）";
            StateChanged?.Invoke(true, modeName);
            return (true, modeName);
        }
        catch (Exception ex)
        {
            Restore(silent: true);
            return (false, $"去黑邊處理異常：{ex.Message}");
        }
    }

    private SmartCropOverlayWindow CreateOverlayWindow()
    {
        var w = new SmartCropOverlayWindow();
        w.EscapePressed += () => Restore(silent: false, reason: "已按 Esc 還原投影畫面");
        return w;
    }

    private static Rectangle GetClientBoundsInWindow(IntPtr hwnd, UxPlayWindowHelper.RECT winRect)
    {
        if (GetClientRect(hwnd, out var cli) && cli.Width >= 100 && cli.Height >= 100)
        {
            var pt = new POINT { X = 0, Y = 0 };
            if (ClientToScreen(hwnd, ref pt))
            {
                int offX = Math.Clamp(pt.X - winRect.Left, 0, Math.Max(0, winRect.Width - 100));
                int offY = Math.Clamp(pt.Y - winRect.Top, 0, Math.Max(0, winRect.Height - 100));
                int cw = Math.Min(cli.Width, winRect.Width - offX);
                int ch = Math.Min(cli.Height, winRect.Height - offY);
                return new Rectangle(offX, offY, cw, ch);
            }
        }
        return new Rectangle(0, 0, winRect.Width, winRect.Height);
    }

    private static Rectangle DetectCropRegion(IntPtr hwnd, UxPlayWindowHelper.RECT winRect, Rectangle clientArea, SmartCropMode mode)
    {
        int w = winRect.Width;
        int h = winRect.Height;

        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        bool captured = false;

        using (var g = Graphics.FromImage(bmp))
        {
            IntPtr hdc = g.GetHdc();
            try
            {
                captured = PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }

            if (!captured || IsMostlyBlack(bmp, clientArea))
            {
                g.CopyFromScreen(winRect.Left, winRect.Top, 0, 0, new System.Drawing.Size(w, h), CopyPixelOperation.SourceCopy);
            }
        }

        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = bd.Stride;
            byte[] buf = new byte[stride * h];
            Marshal.Copy(bd.Scan0, buf, 0, buf.Length);

            int cLeft = clientArea.Left;
            int cTop = clientArea.Top;
            int cRight = clientArea.Right;
            int cBottom = clientArea.Bottom;
            int cw = clientArea.Width;
            int ch = clientArea.Height;

            int stepX = Math.Max(1, cw / 160);
            int stepY = Math.Max(1, ch / 120);

            int top = 0;
            int maxTop = (int)(ch * 0.45);
            for (int y = cTop; y < cTop + maxTop; y++)
            {
                if (IsRowBlack(buf, stride, y, cLeft, cRight, stepX)) top = (y - cTop) + 1;
                else break;
            }

            int bottom = 0;
            int maxBottom = (int)(ch * 0.45);
            for (int y = cBottom - 1; y >= cBottom - maxBottom; y--)
            {
                if (IsRowBlack(buf, stride, y, cLeft, cRight, stepX)) bottom = cBottom - y;
                else break;
            }

            int left = 0;
            int maxLeft = (int)(cw * 0.45);
            for (int x = cLeft; x < cLeft + maxLeft; x++)
            {
                if (IsColBlack(buf, stride, x, cTop, cBottom, stepY)) left = (x - cLeft) + 1;
                else break;
            }

            int right = 0;
            int maxRight = (int)(cw * 0.45);
            for (int x = cRight - 1; x >= cRight - maxRight; x--)
            {
                if (IsColBlack(buf, stride, x, cTop, cBottom, stepY)) right = cRight - x;
                else break;
            }

            if (mode == SmartCropMode.IPadBrowserTopBar)
            {
                int browserTop = (int)Math.Round(ch * 0.10);
                top = Math.Max(top, browserTop);
            }

            return new Rectangle(
                cLeft + left,
                cTop + top,
                Math.Max(1, cw - left - right),
                Math.Max(1, ch - top - bottom));
        }
        finally
        {
            bmp.UnlockBits(bd);
        }
    }

    private static bool IsMostlyBlack(Bitmap bmp, Rectangle area)
    {
        int black = 0;
        int total = 0;
        int stepX = Math.Max(8, area.Width / 20);
        int stepY = Math.Max(8, area.Height / 15);
        for (int y = area.Top; y < area.Bottom; y += stepY)
        {
            for (int x = area.Left; x < area.Right; x += stepX)
            {
                var c = bmp.GetPixel(x, y);
                if (c.R < 16 && c.G < 16 && c.B < 16) black++;
                total++;
            }
        }
        return total > 0 && black == total;
    }

    private static bool IsRowBlack(byte[] buf, int stride, int y, int xStart, int xEnd, int stepX)
    {
        int total = 0;
        int black = 0;
        int rowOffset = y * stride;
        for (int x = xStart; x < xEnd; x += stepX)
        {
            int idx = rowOffset + x * 4;
            byte b = buf[idx];
            byte g = buf[idx + 1];
            byte r = buf[idx + 2];
            if (r < 16 && g < 16 && b < 16) black++;
            total++;
        }
        return total > 0 && (double)black / total >= 0.96;
    }

    private static bool IsColBlack(byte[] buf, int stride, int x, int yStart, int yEnd, int stepY)
    {
        int total = 0;
        int black = 0;
        int colOffset = x * 4;
        for (int y = yStart; y < yEnd; y += stepY)
        {
            int idx = y * stride + colOffset;
            byte b = buf[idx];
            byte g = buf[idx + 1];
            byte r = buf[idx + 2];
            if (r < 16 && g < 16 && b < 16) black++;
            total++;
        }
        return total > 0 && (double)black / total >= 0.96;
    }

    private void OnMonitorTick(object? sender, EventArgs e)
    {
        if (!IsActive) return;

        try
        {
            if (_targetHwnd == IntPtr.Zero ||
                !UxPlayWindowHelper.IsWindow(_targetHwnd) ||
                UxPlayWindowHelper.IsIconic(_targetHwnd))
            {
                Restore(silent: false, reason: "偵測到投影視窗關閉或最小化，已自動還原");
                return;
            }

            if (UxPlayWindowHelper.GetWindowRect(_targetHwnd, out var cur))
            {
                double curAspect = (double)cur.Width / Math.Max(1, cur.Height);
                if (Math.Abs(cur.Width - _sourceRect.Width) > 25 ||
                    Math.Abs(cur.Height - _sourceRect.Height) > 25 ||
                    Math.Abs(curAspect - _expectedAspect) > 0.08)
                {
                    Restore(silent: false, reason: "偵測到畫面比例變更，已自動還原");
                }
            }
        }
        catch
        {
            Restore(silent: true);
        }
    }

    public void Restore(bool silent = false, string reason = "已還原投影畫面")
    {
        _monitorTimer.Stop();
        bool wasActive = IsActive;
        IsActive = false;
        _targetHwnd = IntPtr.Zero;

        try { _overlayWin?.CloseOverlay(); } catch { }

        if (wasActive && !silent)
        {
            StateChanged?.Invoke(false, reason);
        }
    }

    public void Dispose()
    {
        Restore(silent: true);
        try { _overlayWin?.Close(); } catch { }
        _overlayWin = null;
    }
}
