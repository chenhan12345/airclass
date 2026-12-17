using System;
using System.Windows;
using System.Windows.Input;
using AirClassToolbar.Services;

namespace AirClassToolbar.Windows;

public partial class SettingsWindow : Window
{
    public event Action<AppSettings>? SettingsApplied;

    public SettingsWindow()
    {
        InitializeComponent();
    }

    public void LoadFrom(AppSettings settings)
    {
        DeviceNameBox.Text = settings.DeviceName;
        PinCheck.IsChecked = settings.EnablePin;
        HlsCheck.IsChecked = settings.EnableHls;
        FsCheck.IsChecked = settings.AutoFullscreen;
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
        var updated = new AppSettings
        {
            DeviceName = string.IsNullOrWhiteSpace(DeviceNameBox.Text) ? $"AirClass-{Environment.MachineName}" : DeviceNameBox.Text.Trim(),
            EnablePin = PinCheck.IsChecked == true,
            EnableHls = HlsCheck.IsChecked == true,
            AutoFullscreen = FsCheck.IsChecked == true
        };
        SettingsStore.Save(updated);
        Hide();
        SettingsApplied?.Invoke(updated);
    }
}
