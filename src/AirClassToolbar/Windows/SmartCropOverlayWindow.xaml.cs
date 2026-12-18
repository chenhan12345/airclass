using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using AirClassToolbar.Services;

namespace AirClassToolbar.Windows;

public partial class SmartCropOverlayWindow : Window
{
    private const int DWM_TNP_RECTDESTINATION = 0x00000001;
    private const int DWM_TNP_RECTSOURCE = 0x00000002;
    private const int DWM_TNP_OPACITY = 0x00000004;
    private const int DWM_TNP_VISIBLE = 0x00000008;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSENDCHANGING = 0x0400;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PSIZE
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DWM_THUMBNAIL_PROPERTIES
    {
        public int dwFlags;
        public RECT rcDestination;
        public RECT rcSource;
        public byte opacity;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fSourceClientAreaOnly;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUnregisterThumbnail(IntPtr thumb);

    [DllImport("dwmapi.dll")]
    private static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out PSIZE size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private IntPtr _thumbHandle = IntPtr.Zero;

    public event Action? EscapePressed;

    public SmartCropOverlayWindow()
    {
        InitializeComponent();
    }

    public bool ShowCroppedSource(
        IntPtr sourceHwnd,
        System.Drawing.Rectangle contentInWindow,
        System.Drawing.Size capturedWinSize,
        SmartCropMode mode)
    {
        try
        {
            UnregisterThumb();

            int monX, monY, monW, monH;
            if (UxPlayWindowHelper.TryGetMonitorRect(sourceHwnd, out var monRect))
            {
                monX = monRect.Left;
                monY = monRect.Top;
                monW = monRect.Width;
                monH = monRect.Height;
            }
            else
            {
                var bounds = System.Windows.Forms.Screen.FromHandle(sourceHwnd).Bounds;
                monX = bounds.Left;
                monY = bounds.Top;
                monW = bounds.Width;
                monH = bounds.Height;
            }

            Show();
            IntPtr destHwnd = new WindowInteropHelper(this).Handle;
            if (destHwnd == IntPtr.Zero)
            {
                CloseOverlay();
                return false;
            }

            // 直接以實體像素定位全螢幕覆蓋，避開 125% / 150% DPI 邏輯像素換算錯位
            SetWindowPos(destHwnd, HWND_TOPMOST, monX, monY, monW, monH, SWP_NOSENDCHANGING);
            Activate();
            Focus();

            int hr = DwmRegisterThumbnail(destHwnd, sourceHwnd, out _thumbHandle);
            if (hr != 0 || _thumbHandle == IntPtr.Zero)
            {
                CloseOverlay();
                return false;
            }

            if (DwmQueryThumbnailSourceSize(_thumbHandle, out PSIZE srcSize) != 0 || srcSize.x <= 0 || srcSize.y <= 0)
            {
                CloseOverlay();
                return false;
            }

            GetClientRect(destHwnd, out RECT destClient);
            int destW = Math.Max(1, destClient.Right - destClient.Left);
            int destH = Math.Max(1, destClient.Bottom - destClient.Top);

            // 將擷取座標等比對應到 DWM Thumbnail 來源實體像素座標
            double rx = (double)srcSize.x / Math.Max(1, capturedWinSize.Width);
            double ry = (double)srcSize.y / Math.Max(1, capturedWinSize.Height);

            int cLeft = Math.Clamp((int)Math.Round(contentInWindow.Left * rx), 0, Math.Max(0, srcSize.x - 10));
            int cTop = Math.Clamp((int)Math.Round(contentInWindow.Top * ry), 0, Math.Max(0, srcSize.y - 10));
            int cRight = Math.Clamp((int)Math.Round(contentInWindow.Right * rx), cLeft + 10, srcSize.x);
            int cBottom = Math.Clamp((int)Math.Round(contentInWindow.Bottom * ry), cTop + 10, srcSize.y);

            int contentW = Math.Max(1, cRight - cLeft);
            int contentH = Math.Max(1, cBottom - cTop);

            int sLeft = cLeft;
            int sRight = cRight;
            int sTop = cTop;
            int sBottom = cBottom;

            int dLeft = 0;
            int dTop = 0;
            int dRight = destW;
            int dBottom = destH;

            if (mode == SmartCropMode.AutoBlackBars)
            {
                // A 模式：等比例撐滿螢幕寬度（絕不切左右），若高度溢出則上方切 20%、下方切 80%
                int neededH = Math.Max(10, (int)Math.Round(contentW * ((double)destH / destW)));
                if (contentH > neededH)
                {
                    int overflowH = contentH - neededH;
                    sTop = cTop + (int)Math.Round(overflowH * 0.20);
                    sBottom = Math.Min(cBottom, sTop + neededH);
                }
                else
                {
                    // 來源本身已等於或寬於目標螢幕比例，等比例置中放大
                    double scale = Math.Min((double)destW / contentW, (double)destH / contentH);
                    int targetW = Math.Max(1, (int)Math.Round(contentW * scale));
                    int targetH = Math.Max(1, (int)Math.Round(contentH * scale));
                    dLeft = (destW - targetW) / 2;
                    dTop = (destH - targetH) / 2;
                    dRight = dLeft + targetW;
                    dBottom = dTop + targetH;
                }
            }
            // B 模式 (StretchFull16By9)：sLeft/sTop/sRight/sBottom 保持完整內容不裁切，直接映射到 (0, 0, destW, destH) 滿版 16:9

            var props = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DWM_TNP_VISIBLE | DWM_TNP_RECTSOURCE | DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY,
                fVisible = true,
                opacity = 255,
                rcSource = new RECT { Left = sLeft, Top = sTop, Right = sRight, Bottom = sBottom },
                rcDestination = new RECT { Left = dLeft, Top = dTop, Right = dRight, Bottom = dBottom }
            };

            if (DwmUpdateThumbnailProperties(_thumbHandle, ref props) != 0)
            {
                CloseOverlay();
                return false;
            }

            return true;
        }
        catch
        {
            CloseOverlay();
            return false;
        }
    }

    public void CloseOverlay()
    {
        UnregisterThumb();
        try
        {
            if (IsVisible) Hide();
        }
        catch { }
    }

    private void UnregisterThumb()
    {
        if (_thumbHandle != IntPtr.Zero)
        {
            try { DwmUnregisterThumbnail(_thumbHandle); } catch { }
            _thumbHandle = IntPtr.Zero;
        }
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            EscapePressed?.Invoke();
            e.Handled = true;
        }
    }
}
