using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AirClassToolbar.Services;

namespace AirClassToolbar.Windows;

public partial class ShadeWindow : Window
{
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private AppSettings? _settings;
    private bool _hideText;
    private string _textColorHex = "#F8FAFC";

    public event Action<AppSettings>? ShadeSettingsSaved;

    public ShadeWindow()
    {
        InitializeComponent();
        _clockTimer.Tick += (_, _) => UpdateClock();
    }

    public void LoadSettings(AppSettings settings)
    {
        _settings = settings;
        _hideText = settings.ShadeHideText;
        _textColorHex = string.IsNullOrWhiteSpace(settings.ShadeTextColor) ? "#F8FAFC" : settings.ShadeTextColor;
        ApplyImage(settings.ShadeImagePath);
        ApplyTextColor(_textColorHex);
        ApplyTextVisibility();
    }

    public void ShowShade()
    {
        UpdateClock();
        _clockTimer.Start();
        Show();
    }

    public void HideShade()
    {
        _clockTimer.Stop();
        Hide();
    }

    public void UpdateCountdown(bool visible, string text, System.Windows.Media.Brush brush)
    {
        ShadeTimerPill.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible)
        {
            ShadeTimerText.Text = $"倒數計時：{text}";
            ShadeTimerText.Foreground = brush;
        }
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        ShadeClock.Text = now.ToString("HH:mm:ss");
        ShadeDate.Text = now.ToString("yyyy/MM/dd dddd");
    }

    private void SetTheme(string c1, string c2)
    {
        var col1 = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c1);
        var col2 = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c2);
        var lg = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        lg.GradientStops.Add(new GradientStop(col1, 0));
        lg.GradientStops.Add(new GradientStop(col2, 0.55));
        lg.GradientStops.Add(new GradientStop(col1, 1));
        ShadeBg.Background = lg;
    }

    private void OnPresetMsgClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string txt)
        {
            ShadeMsg.Text = txt;
            CustomMsgBox.Text = txt;
        }
    }

    private void OnApplyCustomClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(CustomMsgBox.Text))
            ShadeMsg.Text = CustomMsgBox.Text.Trim();
    }

    private void ApplyImage(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();

                ShadeCustomImage.Source = bmp;
                ShadeCustomImage.Visibility = Visibility.Visible;
                BtnClearImage.Visibility = Visibility.Visible;
                ApplyTextVisibility();
                return;
            }
            catch { }
        }

        ShadeCustomImage.Source = null;
        ShadeCustomImage.Visibility = Visibility.Collapsed;
        ShadeImageOverlay.Visibility = Visibility.Collapsed;
        BtnClearImage.Visibility = Visibility.Collapsed;
    }

    private void ApplyTextVisibility()
    {
        ShadeContentPanel.Visibility = _hideText ? Visibility.Collapsed : Visibility.Visible;
        BtnToggleText.Content = _hideText ? "顯示文字" : "純淨看圖";
        bool hasImg = ShadeCustomImage.Visibility == Visibility.Visible;
        ShadeImageOverlay.Visibility = (hasImg && !_hideText) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyTextColor(string? hex)
    {
        string safeHex = string.IsNullOrWhiteSpace(hex) ? "#F8FAFC" : hex.Trim();
        try
        {
            var conv = new BrushConverter();
            var fg = (System.Windows.Media.Brush)conv.ConvertFromString(safeHex)!;
            ShadeClock.Foreground = fg;
            ShadeMsg.Foreground = fg;

            bool isDarkText = safeHex.Equals("#0F172A", StringComparison.OrdinalIgnoreCase);
            ShadeDate.Foreground = (System.Windows.Media.Brush)conv.ConvertFromString(isDarkText ? "#334155" : "#CBD5E1")!;
            ShadeMsgCard.Background = (System.Windows.Media.Brush)conv.ConvertFromString(isDarkText ? "#CCFFFFFF" : "#26FFFFFF")!;
            ShadeImageOverlay.Background = (System.Windows.Media.Brush)conv.ConvertFromString(isDarkText ? "#18FFFFFF" : "#66000000")!;
            _textColorHex = safeHex;
        }
        catch { }
    }

    private void OnTextColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            ApplyTextColor(hex);
            if (_settings != null) _settings.ShadeTextColor = _textColorHex;
            SaveShadeSettings();
        }
    }

    private void SaveShadeSettings()
    {
        if (_settings == null) return;
        SettingsStore.Save(_settings);
        ShadeSettingsSaved?.Invoke(_settings);
    }

    private void OnPickImageClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "選擇課堂休息遮罩背景圖片",
            Filter = "圖片檔案 (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|所有檔案 (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            if (_settings != null) _settings.ShadeImagePath = dlg.FileName;
            ApplyImage(dlg.FileName);
            SaveShadeSettings();
        }
    }

    private void OnClearImageClick(object sender, RoutedEventArgs e)
    {
        if (_settings != null) _settings.ShadeImagePath = "";
        ApplyImage(null);
        SaveShadeSettings();
    }

    private void OnToggleHideTextClick(object sender, RoutedEventArgs e)
    {
        _hideText = !_hideText;
        if (_settings != null) _settings.ShadeHideText = _hideText;
        ApplyTextVisibility();
        SaveShadeSettings();
    }

    private void OnThemeBlue(object sender, RoutedEventArgs e) => SetTheme("#0F172A", "#1E3A8A");
    private void OnThemeGreen(object sender, RoutedEventArgs e) => SetTheme("#06281E", "#065F46");
    private void OnThemeWarm(object sender, RoutedEventArgs e) => SetTheme("#1C1917", "#78350F");
    private void OnExitClick(object sender, RoutedEventArgs e) => HideShade();

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) HideShade();
    }
}
