using System;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AirClassToolbar.Windows;

public partial class TimerWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _fallbackAlarmTimer = new() { Interval = TimeSpan.FromMilliseconds(1200) };
    private readonly BigClockWindow _bigClock = new();
    private SoundPlayer? _alarmPlayer;
    private MemoryStream? _alarmStream;
    private int _totalSec = 180;
    private int _leftSec = 180;
    private bool _running;
    private bool _alarming;

    public event Action<string, bool, bool, System.Windows.Media.Brush>? TimerTicked;
    public event Action<bool>? AlarmStateChanged;

    public bool IsRunning => _running;
    public bool IsAlarming => _alarming;
    public int LeftSeconds => _leftSec;
    public int TotalSeconds => _totalSec;

    public TimerWindow()
    {
        InitializeComponent();
        _timer.Tick += OnTick;
        _fallbackAlarmTimer.Tick += (_, _) => SystemSounds.Exclamation.Play();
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
            TStatus.Text = "時間到！請按「停止鈴聲」";
            StartAlarm();
            UpdateUI();
        }
    }

    private void StartAlarm()
    {
        if (_alarming) return;
        _alarming = true;
        TStopAlarm.Visibility = Visibility.Visible;
        AlarmStateChanged?.Invoke(true);

        try
        {
            _alarmStream?.Dispose();
            _alarmStream = BuildAlarmWavStream();
            _alarmPlayer?.Stop();
            _alarmPlayer?.Dispose();
            _alarmPlayer = new SoundPlayer(_alarmStream);
            _alarmPlayer.PlayLooping();
        }
        catch
        {
            SystemSounds.Exclamation.Play();
            _fallbackAlarmTimer.Start();
        }
    }

    public void StopAlarm()
    {
        if (!_alarming) return;
        _alarming = false;
        _fallbackAlarmTimer.Stop();
        try { _alarmPlayer?.Stop(); } catch { }
        TStopAlarm.Visibility = Visibility.Collapsed;
        if (TStatus.Text.StartsWith("時間到")) TStatus.Text = "";
        AlarmStateChanged?.Invoke(false);
        UpdateUI();
    }

    private static MemoryStream BuildAlarmWavStream()
    {
        const int sampleRate = 22050;
        const double durationSec = 1.05;
        int totalSamples = (int)(sampleRate * durationSec);
        var ms = new MemoryStream(44 + totalSamples * 2);
        using var bw = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true);

        bw.Write("RIFF".ToCharArray());
        bw.Write(36 + totalSamples * 2);
        bw.Write("WAVE".ToCharArray());
        bw.Write("fmt ".ToCharArray());
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data".ToCharArray());
        bw.Write(totalSamples * 2);

        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / sampleRate;
            double amp = 0.0;
            // 兩聲清脆教室電子鈴 (880Hz + 1175Hz) 後短暫停頓，循環播放清楚不刺耳
            if (t < 0.22)
                amp = Math.Sin(2 * Math.PI * 880 * t) * Math.Exp(-t * 4.5);
            else if (t >= 0.28 && t < 0.58)
            {
                double dt = t - 0.28;
                amp = Math.Sin(2 * Math.PI * 1174.66 * dt) * Math.Exp(-dt * 4.0);
            }
            short sample = (short)(Math.Clamp(amp * 0.55, -1.0, 1.0) * short.MaxValue);
            bw.Write(sample);
        }

        bw.Flush();
        ms.Position = 0;
        return ms;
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
        StopAlarm();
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
        StopAlarm();
        if (_leftSec <= 0) _leftSec = _totalSec;
        TStatus.Text = "";
        _running = !_running;
        if (_running) _timer.Start(); else _timer.Stop();
        UpdateUI();
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        StopAlarm();
        _running = false;
        _timer.Stop();
        _leftSec = _totalSec;
        TStatus.Text = "";
        UpdateUI();
    }

    private void OnStopAlarmClick(object sender, RoutedEventArgs e) => StopAlarm();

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
        StopAlarm();
        try { _alarmPlayer?.Dispose(); } catch { }
        try { _alarmStream?.Dispose(); } catch { }
        _timer.Stop();
        _bigClock.Close();
        Close();
    }
}
