using System;
using System.Collections.Generic;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace AirClassToolbar.Windows;

public partial class LotteryWindow : Window
{
    private readonly List<int> _drawn = new();
    private readonly Random _rng = new();
    private readonly DispatcherTimer _rollTimer = new() { Interval = TimeSpan.FromMilliseconds(55) };
    private int _rollStep;
    private int[] _finalPick = Array.Empty<int>();
    private int _curStart = 1;
    private int _curEnd = 30;

    public LotteryWindow()
    {
        InitializeComponent();
        _rollTimer.Tick += OnRollTick;
        RefreshStatus();
    }

    private (int start, int end) GetRange()
    {
        if (!int.TryParse(LStart.Text, out int s)) s = 1;
        if (!int.TryParse(LEnd.Text, out int e)) e = 30;
        if (e < s) e = s;
        return (s, e);
    }

    public void RefreshStatus()
    {
        var (s, e) = GetRange();
        bool noRep = LNoRepeat.IsChecked == true;
        int remain = Enumerable.Range(s, e - s + 1).Count(n => !noRep || !_drawn.Contains(n));
        LRemain.Text = $"剩餘：{remain} 人";
        LHistory.Text = _drawn.Count > 0 ? "已抽出：" + string.Join("、", _drawn) : "已抽出：尚無";
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { }
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _drawn.Clear();
        LResult.Text = "準備抽籤";
        RefreshStatus();
    }

    private void OnDrawClick(object sender, RoutedEventArgs e)
    {
        var (s, end) = GetRange();
        _curStart = s;
        _curEnd = end;
        if (!int.TryParse(LCount.Text, out int cnt)) cnt = 1;
        cnt = Math.Max(1, Math.Min(10, cnt));
        bool noRep = LNoRepeat.IsChecked == true;

        var pool = Enumerable.Range(s, end - s + 1).Where(n => !noRep || !_drawn.Contains(n)).ToList();
        if (pool.Count == 0)
        {
            LResult.Text = "已全部抽完";
            return;
        }

        int take = Math.Min(cnt, pool.Count);
        _finalPick = pool.OrderBy(_ => _rng.Next()).Take(take).ToArray();
        _rollStep = 0;
        LDraw.IsEnabled = false;
        _rollTimer.Start();
    }

    private void OnRollTick(object? sender, EventArgs e)
    {
        _rollStep++;
        if (_rollStep < 16)
        {
            var fake = Enumerable.Range(0, _finalPick.Length).Select(_ => _rng.Next(_curStart, _curEnd + 1));
            LResult.Text = string.Join("、", fake) + " 號";
        }
        else
        {
            _rollTimer.Stop();
            LResult.Text = string.Join("、", _finalPick) + " 號";
            LDraw.IsEnabled = true;
            if (LNoRepeat.IsChecked == true)
            {
                foreach (int n in _finalPick)
                {
                    if (!_drawn.Contains(n)) _drawn.Add(n);
                }
            }
            RefreshStatus();
            SystemSounds.Asterisk.Play();
        }
    }
}
