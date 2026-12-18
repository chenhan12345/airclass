using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AirClassToolbar.Services;

namespace AirClassToolbar.Windows;

public partial class QuickLinksWindow : Window
{
    private AppSettings? _settings;
    private readonly List<(System.Windows.Controls.TextBox NameBox, System.Windows.Controls.TextBox UrlBox)> _editRows = new();

    public event Action<AppSettings>? QuickLinksSaved;

    public QuickLinksWindow()
    {
        InitializeComponent();
        BuildEditRows();
    }

    public void LoadFrom(AppSettings settings)
    {
        _settings = settings;
        _settings.QuickLinks ??= AppSettings.CreateDefaultLinks();
        while (_settings.QuickLinks.Count < 5)
            _settings.QuickLinks.Add(new QuickLinkItem());

        ShowLaunchMode();
    }

    private void BuildEditRows()
    {
        EditRowsPanel.Children.Clear();
        _editRows.Clear();

        var bg = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#1E293B")!;
        var fg = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#F8FAFC")!;
        var bd = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#475569")!;
        var lblFg = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString("#94A3B8")!;

        for (int i = 0; i < 5; i++)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var idx = new TextBlock
            {
                Text = $"{i + 1}.",
                Foreground = lblFg,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(idx, 0);

            var nameBox = new System.Windows.Controls.TextBox
            {
                Height = 30,
                FontSize = 12.5,
                Padding = new Thickness(7, 0, 7, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = bg,
                Foreground = fg,
                BorderBrush = bd,
                ToolTip = "顯示在選單上的按鈕名稱"
            };
            Grid.SetColumn(nameBox, 1);

            var urlBox = new System.Windows.Controls.TextBox
            {
                Height = 30,
                FontSize = 12.5,
                Padding = new Thickness(7, 0, 7, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = bg,
                Foreground = fg,
                BorderBrush = bd,
                ToolTip = "網址（例如 https://kahoot.it）"
            };
            Grid.SetColumn(urlBox, 3);

            row.Children.Add(idx);
            row.Children.Add(nameBox);
            row.Children.Add(urlBox);
            EditRowsPanel.Children.Add(row);
            _editRows.Add((nameBox, urlBox));
        }
    }

    private void ShowLaunchMode()
    {
        TitleText.Text = "🔗 常用教學網站";
        LaunchPanel.Visibility = Visibility.Visible;
        EditPanel.Visibility = Visibility.Collapsed;

        LinksListPanel.Children.Clear();
        int count = 0;
        if (_settings?.QuickLinks != null)
        {
            foreach (var item in _settings.QuickLinks)
            {
                if (string.IsNullOrWhiteSpace(item.Url)) continue;
                string label = string.IsNullOrWhiteSpace(item.Name) ? item.Url.Trim() : item.Name.Trim();
                string url = NormalizeUrl(item.Url);

                var btn = new System.Windows.Controls.Button
                {
                    Content = $"🌐  {label}",
                    Tag = url,
                    Style = (Style)FindResource("LinkBtn"),
                    ToolTip = url
                };
                btn.Click += OnOpenLinkClick;
                LinksListPanel.Children.Add(btn);
                count++;
            }
        }
        EmptyHint.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string NormalizeUrl(string raw)
    {
        string u = raw.Trim();
        if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            u = "https://" + u;
        }
        return u;
    }

    private void OnOpenLinkClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                Hide();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"無法開啟網址：{url}\n{ex.Message}", "AirClass", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void OnEnterEditClick(object sender, RoutedEventArgs e)
    {
        TitleText.Text = "✎ 編輯常用網站 (最多 5 個)";
        LaunchPanel.Visibility = Visibility.Collapsed;
        EditPanel.Visibility = Visibility.Visible;

        for (int i = 0; i < 5; i++)
        {
            var item = (_settings?.QuickLinks != null && i < _settings.QuickLinks.Count) ? _settings.QuickLinks[i] : new QuickLinkItem();
            _editRows[i].NameBox.Text = item.Name;
            _editRows[i].UrlBox.Text = item.Url;
        }
    }

    private void OnCancelEditClick(object sender, RoutedEventArgs e) => ShowLaunchMode();

    private void OnSaveEditClick(object sender, RoutedEventArgs e)
    {
        if (_settings == null) return;
        var list = new List<QuickLinkItem>(5);
        for (int i = 0; i < 5; i++)
        {
            string name = _editRows[i].NameBox.Text.Trim();
            string rawUrl = _editRows[i].UrlBox.Text.Trim();
            string url = string.IsNullOrEmpty(rawUrl) ? "" : NormalizeUrl(rawUrl);
            list.Add(new QuickLinkItem { Name = name, Url = url });
        }
        _settings.QuickLinks = list;
        SettingsStore.Save(_settings);
        QuickLinksSaved?.Invoke(_settings);
        ShowLaunchMode();
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
