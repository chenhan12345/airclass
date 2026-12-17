using System.Windows;

namespace AirClassToolbar.Windows;

public partial class PinWindow : Window
{
    public PinWindow()
    {
        InitializeComponent();
    }

    public void ShowPin(string pin)
    {
        PinText.Text = pin;
        if (!IsVisible) Show();
        Topmost = true;
        Activate();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
