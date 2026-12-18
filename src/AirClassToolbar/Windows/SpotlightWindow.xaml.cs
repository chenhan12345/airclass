using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AirClassToolbar.Windows;

public partial class SpotlightWindow : Window
{
    private bool _isCircle = true;
    private bool _locked = false;
    private double _radius = 180;
    private System.Windows.Point _center = new(400, 300);

    public event Action<bool>? SpotlightStateChanged;

    public SpotlightWindow()
    {
        InitializeComponent();
    }

    public void ShowOnTargetScreen(Window ownerToolbar)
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

            _locked = false;
            var cursor = System.Windows.Forms.Cursor.Position;
            double cx = (cursor.X / scaleX) - Left;
            double cy = (cursor.Y / scaleY) - Top;
            if (cx >= 0 && cx <= Width && cy >= 0 && cy <= Height)
                _center = new System.Windows.Point(cx, cy);
            else
                _center = new System.Windows.Point(Width / 2.0, Height / 2.0);

            Show();
            Activate();
            Focus();
            SyncSizeChecks();
            UpdateSpotlightGeometry();
            SpotlightStateChanged?.Invoke(true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"聚光燈開啟失敗：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void HideSpotlight()
    {
        try
        {
            if (IsVisible) Hide();
            SpotlightStateChanged?.Invoke(false);
        }
        catch { }
    }

    private void UpdateSpotlightGeometry()
    {
        if (Width <= 0 || Height <= 0) return;

        var outer = new RectangleGeometry(new System.Windows.Rect(0, 0, Width, Height));
        Geometry hole = _isCircle
            ? new EllipseGeometry(_center, _radius, _radius)
            : new RectangleGeometry(
                new System.Windows.Rect(
                    _center.X - _radius * 1.35,
                    _center.Y - _radius * 0.85,
                    _radius * 2.7,
                    _radius * 1.7),
                12, 12);

        OverlayPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, outer, hole);
    }

    private void OnOverlayMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_locked) return;
        _center = e.GetPosition(this);
        UpdateSpotlightGeometry();
    }

    private void OnOverlayLeftClick(object sender, MouseButtonEventArgs e)
    {
        _locked = !_locked;
        if (!_locked)
        {
            _center = e.GetPosition(this);
            UpdateSpotlightGeometry();
        }
    }

    private void OnOverlayMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _radius = Math.Clamp(_radius + (e.Delta > 0 ? 22 : -22), 60, 600);
        SyncSizeChecks();
        UpdateSpotlightGeometry();
        e.Handled = true;
    }

    private void OnSizePresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem item && double.TryParse(item.Tag?.ToString(), out double r))
        {
            _radius = Math.Clamp(r, 60, 600);
            SyncSizeChecks();
            UpdateSpotlightGeometry();
        }
    }

    private void SyncSizeChecks()
    {
        MenuSize90.IsChecked = Math.Abs(_radius - 90) < 12;
        MenuSize130.IsChecked = Math.Abs(_radius - 130) < 12;
        MenuSize180.IsChecked = Math.Abs(_radius - 180) < 12;
        MenuSize280.IsChecked = Math.Abs(_radius - 280) < 12;
        MenuSize400.IsChecked = Math.Abs(_radius - 400) < 12;
    }

    private void OnOverlayKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            HideSpotlight();
        }
    }

    private void OnCircleClick(object sender, RoutedEventArgs e)
    {
        _isCircle = true;
        MenuCircle.IsChecked = true;
        MenuRect.IsChecked = false;
        UpdateSpotlightGeometry();
    }

    private void OnRectClick(object sender, RoutedEventArgs e)
    {
        _isCircle = false;
        MenuCircle.IsChecked = false;
        MenuRect.IsChecked = true;
        UpdateSpotlightGeometry();
    }

    private void SetDimOpacity(string hex, System.Windows.Controls.MenuItem active)
    {
        OverlayPath.Fill = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(hex)!;
        MenuDim50.IsChecked = ReferenceEquals(active, MenuDim50);
        MenuDim72.IsChecked = ReferenceEquals(active, MenuDim72);
        MenuDim88.IsChecked = ReferenceEquals(active, MenuDim88);
    }

    private void OnDim50Click(object sender, RoutedEventArgs e) => SetDimOpacity("#80000000", MenuDim50);
    private void OnDim72Click(object sender, RoutedEventArgs e) => SetDimOpacity("#B8000000", MenuDim72);
    private void OnDim88Click(object sender, RoutedEventArgs e) => SetDimOpacity("#E0000000", MenuDim88);
    private void OnCloseMenuClick(object sender, RoutedEventArgs e) => HideSpotlight();
}
