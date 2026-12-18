using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace AirClassToolbar.Services;

public enum SmartCropMode
{
    AutoBlackBars,
    IPadBrowserTopBar
}

public sealed class SmartCropService : IDisposable
{
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, [MarshalAs(UnmanagedType.Bool)] bool bRedraw);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromMilliseconds(1000) };
    private IntPtr _targetHwnd = IntPtr.Zero;
    private UxPlayWindowHelper.RECT _originalRect;
    private UxPlayWindowHelper.RECT _appliedRect;
    private double _expectedAspect;

    public bool IsActive { get; private set; }
    public SmartCropMode CurrentMode { get; set; } = SmartCropMode.AutoBlackBars;

    public event Action<bool, string>? StateChanged;

    public SmartCropService()
    {
        _monitorTimer.Tick += OnMonitorTick;
    }

    public (bool Success, string Message) ToggleOrApply(SmartCropMode? modeOverride = null)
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

            if (!UxPlayWindowHelper.GetWindowRect(hwnd, out var origRect) ||
                origRect.Width < 120 || origRect.Height < 120)
            {
                return (false, "無法取得投影視窗尺寸");
            }

            var (cropLeft, cropTop, cropRight, cropBottom) = DetectCropMargins(origRect, CurrentMode);

            int cropW = origRect.Width - cropLeft - cropRight;
            int cropH = origRect.Height - cropTop - cropBottom;

            if (cropW < origRect.Width * 0.35 || cropH < origRect.Height * 0.35)
            {
                return (false, "有效畫面區域過小，已取消裁切以防誤裁");
            }

            if (cropLeft + cropRight < 16 && cropTop + cropBottom < 16)
            {
                return (false, "目前畫面沒有偵測到明顯黑邊");
            }

            var workArea = System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea;
            double scale = Math.Min((double)workArea.Width / cropW, (double)workArea.Height / cropH);
            if (scale <= 0 || double.IsNaN(scale) || double.IsInfinity(scale)) scale = 1.0;

            int newW = Math.Max(120, (int)Math.Round(origRect.Width * scale));
            int newH = Math.Max(120, (int)Math.Round(origRect.Height * scale));

            int rLeft = (int)Math.Round(cropLeft * scale);
            int rTop = (int)Math.Round(cropTop * scale);
            int rRight = (int)Math.Round((cropLeft + cropW) * scale);
            int rBottom = (int)Math.Round((cropTop + cropH) * scale);

            int visibleW = rRight - rLeft;
            int visibleH = rBottom - rTop;

            int newX = workArea.Left + (workArea.Width - visibleW) / 2 - rLeft;
            int newY = workArea.Top + (workArea.Height - visibleH) / 2 - rTop;

            _originalRect = origRect;
            _targetHwnd = hwnd;

            SetWindowPos(hwnd, IntPtr.Zero, newX, newY, newW, newH, SWP_NOZORDER | SWP_NOACTIVATE);

            IntPtr rgn = CreateRectRgn(rLeft, rTop, rRight, rBottom);
            if (rgn != IntPtr.Zero)
            {
                if (SetWindowRgn(hwnd, rgn, true) == 0)
                {
                    DeleteObject(rgn);
                }
            }

            if (!UxPlayWindowHelper.GetWindowRect(hwnd, out _appliedRect))
            {
                _appliedRect = new UxPlayWindowHelper.RECT
                {
                    Left = newX,
                    Top = newY,
                    Right = newX + newW,
                    Bottom = newY + newH
                };
            }
            _expectedAspect = (double)_appliedRect.Width / Math.Max(1, _appliedRect.Height);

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

    private static (int Left, int Top, int Right, int Bottom) DetectCropMargins(UxPlayWindowHelper.RECT rect, SmartCropMode mode)
    {
        int w = rect.Width;
        int h = rect.Height;

        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        }

        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = bd.Stride;
            byte[] buf = new byte[stride * h];
            Marshal.Copy(bd.Scan0, buf, 0, buf.Length);

            int stepX = Math.Max(1, w / 160);
            int stepY = Math.Max(1, h / 120);

            int top = 0;
            int maxTop = (int)(h * 0.45);
            for (int y = 0; y < maxTop; y++)
            {
                if (IsRowBlack(buf, stride, y, w, stepX)) top = y + 1;
                else break;
            }

            int bottom = 0;
            int maxBottom = (int)(h * 0.45);
            for (int y = h - 1; y >= h - maxBottom; y--)
            {
                if (IsRowBlack(buf, stride, y, w, stepX)) bottom = h - y;
                else break;
            }

            int left = 0;
            int maxLeft = (int)(w * 0.45);
            for (int x = 0; x < maxLeft; x++)
            {
                if (IsColBlack(buf, stride, x, h, stepY)) left = x + 1;
                else break;
            }

            int right = 0;
            int maxRight = (int)(w * 0.45);
            for (int x = w - 1; x >= w - maxRight; x--)
            {
                if (IsColBlack(buf, stride, x, h, stepY)) right = w - x;
                else break;
            }

            if (mode == SmartCropMode.IPadBrowserTopBar)
            {
                int browserTop = (int)Math.Round(h * 0.10);
                top = Math.Max(top, browserTop);
            }

            return (left, top, right, bottom);
        }
        finally
        {
            bmp.UnlockBits(bd);
        }
    }

    private static bool IsRowBlack(byte[] buf, int stride, int y, int w, int stepX)
    {
        int total = 0;
        int black = 0;
        int rowOffset = y * stride;
        for (int x = 0; x < w; x += stepX)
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

    private static bool IsColBlack(byte[] buf, int stride, int x, int h, int stepY)
    {
        int total = 0;
        int black = 0;
        int colOffset = x * 4;
        for (int y = 0; y < h; y += stepY)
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
                if (Math.Abs(cur.Width - _appliedRect.Width) > 25 ||
                    Math.Abs(cur.Height - _appliedRect.Height) > 25 ||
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

        try
        {
            if (_targetHwnd != IntPtr.Zero && UxPlayWindowHelper.IsWindow(_targetHwnd))
            {
                SetWindowRgn(_targetHwnd, IntPtr.Zero, true);
                if (_originalRect.Width >= 100 && _originalRect.Height >= 100)
                {
                    SetWindowPos(_targetHwnd, IntPtr.Zero,
                        _originalRect.Left, _originalRect.Top,
                        _originalRect.Width, _originalRect.Height,
                        SWP_NOZORDER | SWP_NOACTIVATE);
                }
            }
        }
        catch { }

        _targetHwnd = IntPtr.Zero;
        if (wasActive && !silent)
        {
            StateChanged?.Invoke(false, reason);
        }
    }

    public void Dispose() => Restore(silent: true);
}
