using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AirClassToolbar.Windows;

public partial class LiveZoomWindow : Window
{
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    private readonly DispatcherTimer _captureTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private System.Drawing.Rectangle _srcRect;
    private Bitmap? _captureBmp;
    private Graphics? _captureGraphics;
    private WriteableBitmap? _writeableBmp;

    private double _aspect = 1.0;
    private double _maxDipW = 1400;
    private double _maxDipH = 900;
    private bool _frozen;

    public event Action<bool>? ZoomStateChanged;
    public event Action? ReselectRequested;

    public LiveZoomWindow()
    {
        InitializeComponent();
        _captureTimer.Tick += (_, _) => CaptureFrame();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                // 防止擷取時抓到放大視窗自己，避免無限鏡像重疊
                SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
            }
        }
        catch { }
    }

    public void StartZoom(System.Drawing.Rectangle srcPhysicalRect, Window ownerToolbar)
    {
        try
        {
            _captureTimer.Stop();
            ReleaseCaptureResources();

            if (srcPhysicalRect.Width < 20 || srcPhysicalRect.Height < 20) return;

            _srcRect = srcPhysicalRect;
            _aspect = (double)srcPhysicalRect.Width / srcPhysicalRect.Height;
            _frozen = false;
            BtnFreeze.Content = "⏸ 定格";
            BtnFreeze.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#334155")!;

            var centerPt = new System.Drawing.Point(
                srcPhysicalRect.Left + srcPhysicalRect.Width / 2,
                srcPhysicalRect.Top + srcPhysicalRect.Height / 2);
            var screen = System.Windows.Forms.Screen.FromPoint(centerPt);
            var work = screen.WorkingArea;

            var dpi = VisualTreeHelper.GetDpi(ownerToolbar);
            double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

            double waLeft = work.Left / scaleX;
            double waTop = work.Top / scaleY;
            double waW = work.Width / scaleX;
            double waH = work.Height / scaleY;

            _maxDipW = Math.Max(300, waW * 0.95);
            _maxDipH = Math.Max(220, waH * 0.95);

            double targetMaxW = waW * 0.75;
            double targetMaxH = waH * 0.80;

            double initW = targetMaxW;
            double initH = initW / _aspect;
            if (initH > targetMaxH)
            {
                initH = targetMaxH;
                initW = initH * _aspect;
            }
            if (initW < 220)
            {
                initW = 220;
                initH = initW / _aspect;
            }

            Width = Math.Round(initW);
            Height = Math.Round(initH);
            Left = Math.Round(waLeft + (waW - Width) / 2.0);
            Top = Math.Round(waTop + (waH - Height) / 2.0);

            _captureBmp = new Bitmap(_srcRect.Width, _srcRect.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            _captureGraphics = Graphics.FromImage(_captureBmp);
            _writeableBmp = new WriteableBitmap(_srcRect.Width, _srcRect.Height, 96, 96, PixelFormats.Pbgra32, null);
            ZoomImage.Source = _writeableBmp;

            Show();
            Activate();
            Focus();

            CaptureFrame();
            _captureTimer.Start();
            ZoomStateChanged?.Invoke(true);
        }
        catch (Exception ex)
        {
            StopZoom();
            System.Windows.MessageBox.Show($"放大鏡啟動失敗：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CaptureFrame()
    {
        if (_frozen || _captureBmp == null || _captureGraphics == null || _writeableBmp == null) return;

        try
        {
            _captureGraphics.CopyFromScreen(
                _srcRect.X, _srcRect.Y, 0, 0,
                _srcRect.Size, CopyPixelOperation.SourceCopy);

            var bd = _captureBmp.LockBits(
                new Rectangle(0, 0, _srcRect.Width, _srcRect.Height),
                ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                _writeableBmp.WritePixels(
                    new Int32Rect(0, 0, _srcRect.Width, _srcRect.Height),
                    bd.Scan0,
                    bd.Stride * _srcRect.Height,
                    bd.Stride);
            }
            finally
            {
                _captureBmp.UnlockBits(bd);
            }
        }
        catch { }
    }

    public void StopZoom()
    {
        _captureTimer.Stop();
        ReleaseCaptureResources();
        if (IsVisible) Hide();
        ZoomStateChanged?.Invoke(false);
    }

    public void ShutdownAll()
    {
        _captureTimer.Stop();
        ReleaseCaptureResources();
        Close();
    }

    private void ReleaseCaptureResources()
    {
        ZoomImage.Source = null;
        _writeableBmp = null;
        try { _captureGraphics?.Dispose(); } catch { }
        _captureGraphics = null;
        try { _captureBmp?.Dispose(); } catch { }
        _captureBmp = null;
    }

    private void OnImageDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void ApplyProportionalSize(double newW, bool anchorRight, bool anchorBottom)
    {
        double minW = Math.Max(200, 140 * _aspect);
        double maxW = Math.Min(_maxDipW, _maxDipH * _aspect);
        if (maxW < minW) maxW = minW;

        newW = Math.Clamp(newW, minW, maxW);
        double newH = newW / _aspect;

        double right = Left + Width;
        double bottom = Top + Height;

        Width = newW;
        Height = newH;

        if (anchorRight) Left = right - newW;
        if (anchorBottom) Top = bottom - newH;
    }

    private void OnResizeRight(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width + e.HorizontalChange, anchorRight: false, anchorBottom: false);

    private void OnResizeLeft(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width - e.HorizontalChange, anchorRight: true, anchorBottom: false);

    private void OnResizeBottom(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize((Height + e.VerticalChange) * _aspect, anchorRight: false, anchorBottom: false);

    private void OnResizeTop(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize((Height - e.VerticalChange) * _aspect, anchorRight: false, anchorBottom: true);

    private void OnResizeBottomRight(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width + e.HorizontalChange, anchorRight: false, anchorBottom: false);

    private void OnResizeTopRight(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width + e.HorizontalChange, anchorRight: false, anchorBottom: true);

    private void OnResizeBottomLeft(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width - e.HorizontalChange, anchorRight: true, anchorBottom: false);

    private void OnResizeTopLeft(object sender, DragDeltaEventArgs e) =>
        ApplyProportionalSize(Width - e.HorizontalChange, anchorRight: true, anchorBottom: true);

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        double factor = e.Delta > 0 ? 1.10 : 0.90;
        double cx = Left + Width / 2.0;
        double cy = Top + Height / 2.0;

        ApplyProportionalSize(Width * factor, anchorRight: false, anchorBottom: false);
        Left = cx - Width / 2.0;
        Top = cy - Height / 2.0;
        e.Handled = true;
    }

    private void OnFreezeClick(object sender, RoutedEventArgs e)
    {
        _frozen = !_frozen;
        BtnFreeze.Content = _frozen ? "▶ 即時" : "⏸ 定格";
        BtnFreeze.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(_frozen ? "#B45309" : "#334155")!;
        if (_frozen)
        {
            _captureTimer.Stop();
        }
        else
        {
            CaptureFrame();
            _captureTimer.Start();
        }
    }

    private void OnReselectClick(object sender, RoutedEventArgs e)
    {
        StopZoom();
        ReselectRequested?.Invoke();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => StopZoom();

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            StopZoom();
            e.Handled = true;
        }
    }
}
