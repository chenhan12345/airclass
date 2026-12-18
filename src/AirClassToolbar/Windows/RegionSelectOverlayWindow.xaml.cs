using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AirClassToolbar.Windows;

public partial class RegionSelectOverlayWindow : Window
{
    private bool _dragging;
    private System.Windows.Point _startDip;
    private System.Windows.Point _endDip;

    public event Action<System.Drawing.Rectangle>? RegionSelected;
    public event Action? SelectionCancelled;

    public RegionSelectOverlayWindow()
    {
        InitializeComponent();
    }

    public void ShowOnScreen(Window ownerToolbar)
    {
        try
        {
            var handle = new WindowInteropHelper(ownerToolbar).Handle;
            var screen = System.Windows.Forms.Screen.FromHandle(handle);
            var bounds = screen.Bounds;

            var dpi = VisualTreeHelper.GetDpi(ownerToolbar);
            double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

            Left = bounds.Left / scaleX;
            Top = bounds.Top / scaleY;
            Width = bounds.Width / scaleX;
            Height = bounds.Height / scaleY;

            _dragging = false;
            SelectRectBorder.Visibility = Visibility.Collapsed;
            UpdateMask(new System.Windows.Rect(0, 0, 0, 0));

            Show();
            Activate();
            Focus();
        }
        catch
        {
            CancelSelection();
        }
    }

    public void CancelSelection()
    {
        _dragging = false;
        SelectRectBorder.Visibility = Visibility.Collapsed;
        ReleaseMouseCapture();
        if (IsVisible) Hide();
        SelectionCancelled?.Invoke();
    }

    private void UpdateMask(System.Windows.Rect selectionDip)
    {
        if (Width <= 0 || Height <= 0) return;
        var full = new RectangleGeometry(new System.Windows.Rect(0, 0, Width, Height));
        if (selectionDip.Width > 0 && selectionDip.Height > 0)
        {
            var hole = new RectangleGeometry(selectionDip);
            DimPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, hole);
        }
        else
        {
            DimPath.Data = full;
        }
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _startDip = e.GetPosition(this);
        _endDip = _startDip;
        CaptureMouse();
        SelectRectBorder.Visibility = Visibility.Visible;
        UpdateSelectionVisual();
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_dragging) return;
        _endDip = e.GetPosition(this);
        UpdateSelectionVisual();
    }

    private void UpdateSelectionVisual()
    {
        double x = Math.Min(_startDip.X, _endDip.X);
        double y = Math.Min(_startDip.Y, _endDip.Y);
        double w = Math.Abs(_endDip.X - _startDip.X);
        double h = Math.Abs(_endDip.Y - _startDip.Y);

        Canvas.SetLeft(SelectRectBorder, x);
        Canvas.SetTop(SelectRectBorder, y);
        SelectRectBorder.Width = w;
        SelectRectBorder.Height = h;

        UpdateMask(new System.Windows.Rect(x, y, w, h));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        _endDip = e.GetPosition(this);
        ReleaseMouseCapture();

        double x1 = Math.Min(_startDip.X, _endDip.X);
        double y1 = Math.Min(_startDip.Y, _endDip.Y);
        double x2 = Math.Max(_startDip.X, _endDip.X);
        double y2 = Math.Max(_startDip.Y, _endDip.Y);

        // 使用 WPF 原生 PointToScreen 換算精準螢幕實體像素，避免高 DPI 偏移
        var p1 = PointToScreen(new System.Windows.Point(x1, y1));
        var p2 = PointToScreen(new System.Windows.Point(x2, y2));

        int srcX = (int)Math.Round(Math.Min(p1.X, p2.X));
        int srcY = (int)Math.Round(Math.Min(p1.Y, p2.Y));
        int srcW = (int)Math.Round(Math.Abs(p2.X - p1.X));
        int srcH = (int)Math.Round(Math.Abs(p2.Y - p1.Y));

        SelectRectBorder.Visibility = Visibility.Collapsed;
        if (IsVisible) Hide();

        if (srcW < 20 || srcH < 20)
        {
            SelectionCancelled?.Invoke();
            return;
        }

        RegionSelected?.Invoke(new System.Drawing.Rectangle(srcX, srcY, srcW, srcH));
    }

    private void OnMouseRightDown(object sender, MouseButtonEventArgs e)
    {
        CancelSelection();
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelSelection();
            e.Handled = true;
        }
    }
}
