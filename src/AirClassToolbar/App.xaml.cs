using System;
using System.Windows;
using System.Windows.Threading;
using AirClassToolbar.Services;

namespace AirClassToolbar;

public partial class App : System.Windows.Application
{
    public static UxPlayService UxPlay { get; } = new();
    public static SmartCropService SmartCrop { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { SmartCrop.Restore(silent: true); } catch { }
            UxPlay.Dispose();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try { SmartCrop.Restore(silent: true); } catch { }
        UxPlay.Stop();
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        try { SmartCrop.Restore(silent: true); } catch { }
        UxPlay.Dispose();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { SmartCrop.Restore(silent: true); } catch { }
        UxPlay.Dispose();
        base.OnExit(e);
    }
}
