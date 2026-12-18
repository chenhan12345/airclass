using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AirClassToolbar.Windows;

public partial class SmartCropOverlayWindow : Window
{
    private const int DWM_TNP_RECTDESTINATION = 0x00000001;
    private const int DWM_TNP_RECTSOURCE = 0x00000002;
    private const int DWM_TNP_OPACITY = 0x00000004;
    private const int DWM_TNP_VISIBLE = 0x00000008;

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

    private IntPtr _thumbHandle = IntPtr.Zero;

    public event Action? EscapePressed;

    public SmartCropOverlayWindow()
    {
        InitializeComponent();
    }

    public bool ShowCroppedSource(IntPtr sourceHwnd, System.Drawing.Rectangle cropRectInSource, Window ownerToolbar)
    {
        try
        {
            UnregisterThumb();

            var screen = System.Windows.Forms.Screen.FromHandle(sourceHwnd);
            var bounds = screen.Bounds;

            var dpi = VisualTreeHelper.GetDpi(ownerToolbar);
            double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

            Left = bounds.Left / scaleX;
            Top = bounds.Top / scaleY;
            Width = bounds.Width / scaleX;
            Height = bounds.Height / scaleY;

            Show();
            Activate();
            Focus();

            IntPtr destHwnd = new WindowInteropHelper(this).Handle;
            if (destHwnd == IntPtr.Zero)
            {
                CloseOverlay();
                return false;
            }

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

            int sLeft = Math.Clamp(cropRectInSource.Left, 0, Math.Max(0, srcSize.x - 10));
            int sTop = Math.Clamp(cropRectInSource.Top, 0, Math.Max(0, srcSize.y - 10));
            int sRight = Math.Clamp(cropRectInSource.Right, sLeft + 10, srcSize.x);
            int sBottom = Math.Clamp(cropRectInSource.Bottom, sTop + 10, srcSize.y);

            int cropW = Math.Max(1, sRight - sLeft);
            int cropH = Math.Max(1, sBottom - sTop);

            double scale = Math.Min((double)destW / cropW, (double)destH / cropH);
            int targetW = Math.Max(1, (int)Math.Round(cropW * scale));
            int targetH = Math.Max(1, (int)Math.Round(cropH * scale));
            int offX = (destW - targetW) / 2;
            int offY = (destH - targetH) / 2;

            var props = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DWM_TNP_VISIBLE | DWM_TNP_RECTSOURCE | DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY,
                fVisible = true,
                opacity = 255,
                rcSource = new RECT { Left = sLeft, Top = sTop, Right = sRight, Bottom = sBottom },
                rcDestination = new RECT { Left = offX, Top = offY, Right = offX + targetW, Bottom = offY + targetH }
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
