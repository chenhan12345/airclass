using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AirClassToolbar.Windows;

public partial class BigClockWindow : Window
{
    public BigClockWindow()
    {
        InitializeComponent();
    }

    public void SetDisplay(string text, System.Windows.Media.Brush brush)
    {
        BigTxt.Text = text;
        BigTxt.Foreground = brush;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => Hide();
}
