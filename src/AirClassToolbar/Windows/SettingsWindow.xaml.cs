using System;
using System.Windows;
using System.Windows.Input;
using AirClassToolbar.Services;

namespace AirClassToolbar.Windows;

public partial class SettingsWindow : Window
{
    private AppSettings? _current;
    public event Action<AppSettings>? SettingsApplied;

    public SettingsWindow()
    {
        InitializeComponent();
    }

    public void LoadFrom(AppSettings settings)
    {
        _current = settings;
        DeviceNameBox.Text = settings.DeviceName;
        PinCheck.IsChecked = settings.EnablePin;
        HlsCheck.IsChecked = settings.EnableHls;
        HlsV2Check.IsChecked = settings.UseHlsPlaybin2;
        HlsV2Check.IsEnabled = settings.EnableHls;
        FsCheck.IsChecked = settings.AutoFullscreen;
    }

    private void OnHlsCheckedChanged(object sender, RoutedEventArgs e)
    {
        HlsV2Check.IsEnabled = HlsCheck.IsChecked == true;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Hide();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var updated = _current ?? SettingsStore.Load();
        updated.DeviceName = string.IsNullOrWhiteSpace(DeviceNameBox.Text) ? $"AirClass-{Environment.MachineName}" : DeviceNameBox.Text.Trim();
        updated.EnablePin = PinCheck.IsChecked == true;
        updated.EnableHls = HlsCheck.IsChecked == true;
        updated.UseHlsPlaybin2 = HlsV2Check.IsChecked == true;
        updated.AutoFullscreen = FsCheck.IsChecked == true;
        SettingsStore.Save(updated);
        Hide();
        SettingsApplied?.Invoke(updated);
    }
}
