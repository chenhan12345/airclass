using System;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AirClassToolbar.Windows;

public partial class TimerWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly BigClockWindow _bigClock = new();
    private int _totalSec = 180;
    private int _leftSec = 180;
    private bool _running;

    public event Action<string, bool, bool, System.Windows.Media.Brush>? TimerTicked;

    public bool IsRunning => _running;
    public int LeftSeconds => _leftSec;
    public int TotalSeconds => _totalSec;

    public TimerWindow()
    {
        InitializeComponent();
        _timer.Tick += OnTick;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_running || _leftSec <= 0) return;
        _leftSec--;
        UpdateUI();
        if (_leftSec == 0)
        {
            _running = false;
            _timer.Stop();
            TStatus.Text = "時間到！";
            UpdateUI();
            SystemSounds.Exclamation.Play();
        }
    }

    private static string FormatMMSS(int sec)
    {
        if (sec < 0) sec = 0;
        return $"{sec / 60:00}:{sec % 60:00}";
    }

    public void UpdateUI()
    {
        string txt = FormatMMSS(_leftSec);
        bool urgent = _leftSec <= 10 && _leftSec > 0 && _running;
        string colorHex = _leftSec == 0 ? "#F87171" : (urgent ? "#EF4444" : "#38BDF8");
        var brush = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(colorHex)!;

        TDisplay.Text = txt;
        TDisplay.Foreground = brush;
        TStart.Content = _running ? "暫停" : "▶ 開始";

        if (_bigClock.IsVisible) _bigClock.SetDisplay(txt, brush);
        TimerTicked?.Invoke(txt, _running, urgent, brush);
    }

    private void SetSeconds(int sec)
    {
        sec = Math.Max(5, Math.Min(5999, sec));
        _totalSec = sec;
        _leftSec = sec;
        TStatus.Text = "";
        InMin.Text = (sec / 60).ToString();
        InSec.Text = (sec % 60).ToString();
        UpdateUI();
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        int.TryParse(InMin.Text, out int m);
        int.TryParse(InSec.Text, out int s);
        _running = false;
        _timer.Stop();
        SetSeconds(m * 60 + s);
    }

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && int.TryParse(btn.Tag?.ToString(), out int sec))
        {
            _running = false;
            _timer.Stop();
            SetSeconds(sec);
        }
    }

    private void OnDeltaClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && int.TryParse(btn.Tag?.ToString(), out int delta))
        {
            _leftSec = Math.Max(5, Math.Min(5999, _leftSec + delta));
            if (_leftSec > _totalSec) _totalSec = _leftSec;
            TStatus.Text = "";
            UpdateUI();
        }
    }

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_leftSec <= 0) _leftSec = _totalSec;
        TStatus.Text = "";
        _running = !_running;
        if (_running) _timer.Start(); else _timer.Stop();
        UpdateUI();
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _running = false;
        _timer.Stop();
        _leftSec = _totalSec;
        TStatus.Text = "";
        UpdateUI();
    }

    private void OnBigClick(object sender, RoutedEventArgs e)
    {
        if (_bigClock.IsVisible) _bigClock.Hide();
        else
        {
            var wa = SystemParameters.WorkArea;
            _bigClock.Left = wa.Width - 280;
            _bigClock.Top = 64;
            _bigClock.Show();
            UpdateUI();
        }
    }

    public void ShutdownAll()
    {
        _timer.Stop();
        _bigClock.Close();
        Close();
    }
}
