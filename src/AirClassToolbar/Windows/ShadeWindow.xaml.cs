using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AirClassToolbar.Windows;

public partial class ShadeWindow : Window
{
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public ShadeWindow()
    {
        InitializeComponent();
        _clockTimer.Tick += (_, _) => UpdateClock();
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

    private void OnThemeBlue(object sender, RoutedEventArgs e) => SetTheme("#0F172A", "#1E3A8A");
    private void OnThemeGreen(object sender, RoutedEventArgs e) => SetTheme("#06281E", "#065F46");
    private void OnThemeWarm(object sender, RoutedEventArgs e) => SetTheme("#1C1917", "#78350F");
    private void OnExitClick(object sender, RoutedEventArgs e) => HideShade();

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) HideShade();
    }
}
