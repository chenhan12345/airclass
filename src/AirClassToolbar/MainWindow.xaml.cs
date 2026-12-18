using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AirClassToolbar.Services;
using AirClassToolbar.Windows;

namespace AirClassToolbar;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    private readonly PinWindow _pinWin = new();
    private readonly SettingsWindow _settingsWin = new();
    private readonly TimerWindow _timerWin = new();
    private readonly LotteryWindow _lotteryWin = new();
    private readonly ShadeWindow _shadeWin = new();
    private readonly QuickLinksWindow _quickLinksWin = new();
    private readonly SpotlightWindow _spotlightWin = new();
    private readonly DispatcherTimer _topmostGuard = new() { Interval = TimeSpan.FromMilliseconds(900) };

    private AppSettings _settings;
    private bool _collapsed;

    public MainWindow()
    {
        InitializeComponent();

        var wa = SystemParameters.WorkArea;
        Left = Math.Max(10, (wa.Width - 720) / 2);
        Top = 10;

        _settings = SettingsStore.Load();
        _shadeWin.LoadSettings(_settings);

        App.UxPlay.StateChanged += OnUxPlayStateChanged;
        App.UxPlay.PinDetected += OnPinDetected;
        App.UxPlay.Connected += OnUxPlayConnected;
        _settingsWin.SettingsApplied += OnSettingsApplied;
        _shadeWin.ShadeSettingsSaved += s => _settings = s;
        _quickLinksWin.QuickLinksSaved += s => _settings = s;
        _spotlightWin.SpotlightStateChanged += OnSpotlightStateChanged;
        App.SmartCrop.StateChanged += OnSmartCropStateChanged;
        _timerWin.TimerTicked += OnTimerTicked;
        _timerWin.AlarmStateChanged += OnTimerAlarmChanged;

        _topmostGuard.Tick += (_, _) =>
        {
            if (IsVisible && !Topmost) Topmost = true;
        };
        _topmostGuard.Start();

        App.UxPlay.Start(_settings);
    }

    private void OnUxPlayStateChanged(UxPlayState state, string msg)
    {
        Dispatcher.BeginInvoke(() =>
        {
            string hex = state switch
            {
                UxPlayState.Standby => "#F59E0B",
                UxPlayState.Connected => "#22C55E",
                UxPlayState.Error => "#EF4444",
                _ => "#64748B"
            };
            StatusDot.Fill = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(hex)!;
            string stateLabel = state switch
            {
                UxPlayState.Standby => "待命中",
                UxPlayState.Connected => "已連線",
                UxPlayState.Error => "異常",
                _ => "已停止"
            };
            StatusDot.ToolTip = $"目前投影名稱：{_settings.DeviceName}\n狀態：{stateLabel}（{msg}）";
        });
    }

    private void OnPinDetected(string pin)
    {
        Dispatcher.BeginInvoke(() => _pinWin.ShowPin(pin));
    }

    private void OnUxPlayConnected()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_pinWin.IsVisible) _pinWin.Hide();
            Topmost = true;
        });
    }

    private void OnSettingsApplied(AppSettings updated)
    {
        _settings = updated;
        App.UxPlay.Start(_settings);
    }

    private void OnTimerTicked(string txt, bool running, bool urgent, System.Windows.Media.Brush brush)
    {
        if (_timerWin.IsAlarming)
        {
            BtnTimer.Content = "🔕 停鈴";
            BtnTimer.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#DC2626")!;
        }
        else if (running)
        {
            BtnTimer.Content = txt;
            BtnTimer.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(urgent ? "#B91C1C" : "#0F766E")!;
        }
        else
        {
            BtnTimer.Content = "倒數";
            BtnTimer.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#0F766E")!;
        }

        if (_shadeWin.IsVisible)
        {
            bool showPill = running || _timerWin.LeftSeconds != _timerWin.TotalSeconds;
            _shadeWin.UpdateCountdown(showPill, txt, brush);
        }
    }

    private void OnTimerAlarmChanged(bool alarming)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (alarming)
            {
                BtnTimer.Content = "🔕 停鈴";
                BtnTimer.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#DC2626")!;
            }
            else
            {
                BtnTimer.Content = _timerWin.IsRunning ? $"{_timerWin.LeftSeconds / 60:00}:{_timerWin.LeftSeconds % 60:00}" : "倒數";
                BtnTimer.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#0F766E")!;
            }
        });
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_settingsWin.IsVisible) { _settingsWin.Hide(); return; }
        _settingsWin.LoadFrom(_settings);
        _settingsWin.Left = Math.Max(10, Left);
        _settingsWin.Top = Top + 56;
        _settingsWin.Show();
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (_pinWin.IsVisible) _pinWin.Hide();
        App.UxPlay.Start(_settings);
    }

    private void OnFullscreenClick(object sender, RoutedEventArgs e)
    {
        var proc = Process.GetProcessesByName("uxplay")
            .FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);

        if (proc != null)
        {
            ShowWindow(proc.MainWindowHandle, 9);
            SetForegroundWindow(proc.MainWindowHandle);
            SendKeys.SendWait("%{ENTER}");
            Topmost = true;
        }
        else
        {
            System.Windows.MessageBox.Show("目前尚未偵測到投影畫面視窗（請先從 iPad 連線鏡像）。", "AirClass", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnBoardClick(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://chenhan12345.github.io/note/") { UseShellExecute = true });
    }

    private void OnQuickLinksClick(object sender, RoutedEventArgs e)
    {
        if (_quickLinksWin.IsVisible) { _quickLinksWin.Hide(); return; }
        _quickLinksWin.LoadFrom(_settings);
        _quickLinksWin.Left = Math.Max(10, Left + 90);
        _quickLinksWin.Top = Top + 56;
        _quickLinksWin.Show();
    }

    private void OnTimerClick(object sender, RoutedEventArgs e)
    {
        if (_timerWin.IsAlarming)
        {
            _timerWin.StopAlarm();
            return;
        }
        if (_timerWin.IsVisible) { _timerWin.Hide(); return; }
        _timerWin.Left = Math.Max(10, Left + 120);
        _timerWin.Top = Top + 56;
        _timerWin.Show();
        _timerWin.UpdateUI();
    }

    private void OnLotteryClick(object sender, RoutedEventArgs e)
    {
        if (_lotteryWin.IsVisible) { _lotteryWin.Hide(); return; }
        _lotteryWin.Left = Math.Max(10, Left + 180);
        _lotteryWin.Top = Top + 56;
        _lotteryWin.Show();
        _lotteryWin.RefreshStatus();
    }

    private void OnShadeClick(object sender, RoutedEventArgs e)
    {
        if (_shadeWin.IsVisible)
        {
            _shadeWin.HideShade();
            return;
        }
        if (_spotlightWin.IsVisible) _spotlightWin.HideSpotlight();
        _shadeWin.ShowShade();
        bool showPill = _timerWin.IsRunning || _timerWin.LeftSeconds != _timerWin.TotalSeconds;
        var brush = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#38BDF8")!;
        _shadeWin.UpdateCountdown(showPill, $"{_timerWin.LeftSeconds / 60:00}:{_timerWin.LeftSeconds % 60:00}", brush);
        Activate();
    }

    private void BringToolbarAboveWithoutFocus()
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }
        catch { }
    }

    private void OnSpotlightClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_spotlightWin.IsVisible)
            {
                _spotlightWin.HideSpotlight();
                return;
            }
            if (_shadeWin.IsVisible) _shadeWin.HideShade();
            _spotlightWin.ShowOnTargetScreen(this);
            BringToolbarAboveWithoutFocus();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"聚光燈切換異常：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSpotlightStateChanged(bool active)
    {
        Dispatcher.BeginInvoke(() =>
        {
            BtnSpotlight.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(active ? "#D97706" : "#334155")!;
        });
    }

    private void OnSmartCropClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var (ok, msg) = App.SmartCrop.ToggleOrApply(this);
            if (ok && App.SmartCrop.IsActive) BringToolbarAboveWithoutFocus();
            else if (!ok)
            {
                System.Windows.MessageBox.Show(msg, "AirClass 智慧去黑邊", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"去黑邊操作異常：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSmartCropModeAClick(object sender, RoutedEventArgs e)
    {
        try
        {
            MenuCropAuto.Header = "✓ 模式 A：等比例滿版（只切上下 20%/80%）";
            MenuCropBrowser.Header = "模式 B：強制拉滿 16:9（不裁切）";
            var (ok, msg) = App.SmartCrop.ToggleOrApply(this, SmartCropMode.AutoBlackBars);
            if (ok && App.SmartCrop.IsActive) BringToolbarAboveWithoutFocus();
            else if (!ok)
            {
                System.Windows.MessageBox.Show(msg, "AirClass 智慧去黑邊", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"去黑邊模式切換異常：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSmartCropModeBClick(object sender, RoutedEventArgs e)
    {
        try
        {
            MenuCropAuto.Header = "模式 A：等比例滿版（只切上下 20%/80%）";
            MenuCropBrowser.Header = "✓ 模式 B：強制拉滿 16:9（不裁切）";
            var (ok, msg) = App.SmartCrop.ToggleOrApply(this, SmartCropMode.StretchFull16By9);
            if (ok && App.SmartCrop.IsActive) BringToolbarAboveWithoutFocus();
            else if (!ok)
            {
                System.Windows.MessageBox.Show(msg, "AirClass 智慧去黑邊", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"去黑邊模式切換異常：{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSmartCropRestoreClick(object sender, RoutedEventArgs e)
    {
        try
        {
            App.SmartCrop.Restore(silent: false);
        }
        catch { }
    }

    private void OnSmartCropStateChanged(bool active, string msg)
    {
        Dispatcher.BeginInvoke(() =>
        {
            BtnSmartCrop.Background = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(active ? "#0D9488" : "#334155")!;
            BtnSmartCrop.Content = active ? "✂️ 還原" : "✂️ 去黑邊";
        });
    }

    private void OnCollapseClick(object sender, RoutedEventArgs e)
    {
        _collapsed = !_collapsed;
        ToolGroup.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        BtnMin.Content = _collapsed ? "＋" : "—";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _topmostGuard.Stop();
        try { App.SmartCrop.Restore(silent: true); } catch { }
        App.UxPlay.Dispose();
        _pinWin.Close();
        _settingsWin.Close();
        _timerWin.ShutdownAll();
        _lotteryWin.Close();
        _shadeWin.Close();
        _quickLinksWin.Close();
        _spotlightWin.Close();
    }
}
