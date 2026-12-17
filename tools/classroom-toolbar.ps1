# AirClass - 現代化 WPF 課堂浮動工具列 (大墩國中 Hank 老師)
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Windows.Forms, System.Drawing

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win32Focus {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@

$rootDir = Split-Path -Parent $PSScriptRoot
$coreDir = Join-Path $rootDir "core"
$studioExe = Join-Path $coreDir "uxplay-studio.exe"

function Parse-Xaml([string]$xamlText) {
    $sr = New-Object System.IO.StringReader $xamlText
    $xr = [System.Xml.XmlReader]::Create($sr)
    return [Windows.Markup.XamlReader]::Load($xr)
}

# ============================================================
# 1. 主浮動工具列 (Topmost 圓角膠囊)
# ============================================================
$mainXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="AirClass 課堂工具列"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" SizeToContent="WidthAndHeight" ShowInTaskbar="False"
        FontFamily="Microsoft JhengHei UI">
  <Window.Resources>
    <Style x:Key="PillBtn" TargetType="Button">
      <Setter Property="Foreground" Value="#F8FAFC"/>
      <Setter Property="FontSize" Value="13"/>
      <Setter Property="FontWeight" Value="SemiBold"/>
      <Setter Property="Height" Value="34"/>
      <Setter Property="Padding" Value="11,0"/>
      <Setter Property="Margin" Value="3,0"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="BorderThickness" Value="0"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="bd" Background="{TemplateBinding Background}" CornerRadius="17" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter TargetName="bd" Property="Opacity" Value="0.86"/>
              </Trigger>
              <Trigger Property="IsPressed" Value="True">
                <Setter TargetName="bd" Property="Opacity" Value="0.72"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>

  <Border CornerRadius="24" Background="#EB0F172A" BorderBrush="#475569" BorderThickness="1.2" Padding="8,6">
    <Border.Effect>
      <DropShadowEffect BlurRadius="16" ShadowDepth="3" Opacity="0.45" Color="#000000"/>
    </Border.Effect>
    <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
      <TextBlock x:Name="Grip" Text="⋮⋮" Foreground="#94A3B8" FontSize="15" FontWeight="Bold"
                 VerticalAlignment="Center" Margin="6,0,6,0" Cursor="SizeAll" ToolTip="按住拖曳移動工具列"/>
      <StackPanel x:Name="ToolGroup" Orientation="Horizontal">
        <Button x:Name="BtnFull" Content="⛶ 全螢幕" Background="#0284C7" Style="{StaticResource PillBtn}" ToolTip="切換 UxPlay Studio 無邊框全螢幕 (F11)"/>
        <Button x:Name="BtnBoard" Content="白板" Background="#2563EB" Style="{StaticResource PillBtn}" ToolTip="開啟線上課堂白板"/>
        <Button x:Name="BtnTimer" Content="倒數" Background="#0F766E" Style="{StaticResource PillBtn}" ToolTip="開啟可調時間倒數計時器"/>
        <Button x:Name="BtnLottery" Content="★ 抽籤" Background="#B45309" Style="{StaticResource PillBtn}" ToolTip="課堂隨機抽籤"/>
        <Button x:Name="BtnShade" Content="遮罩" Background="#334155" Style="{StaticResource PillBtn}" ToolTip="開啟質感課堂休息/暫停遮罩"/>
      </StackPanel>
      <Button x:Name="BtnMin" Content="—" Background="#1E293B" Width="32" Padding="0" Style="{StaticResource PillBtn}" ToolTip="收合/展開工具列"/>
      <Button x:Name="BtnClose" Content="✕" Background="#7F1D1D" Width="32" Padding="0" Style="{StaticResource PillBtn}" ToolTip="關閉工具列"/>
    </StackPanel>
  </Border>
</Window>
"@

$win = Parse-Xaml $mainXaml
$btnFull    = $win.FindName("BtnFull")
$btnBoard   = $win.FindName("BtnBoard")
$btnTimer   = $win.FindName("BtnTimer")
$btnLottery = $win.FindName("BtnLottery")
$btnShade   = $win.FindName("BtnShade")
$btnMin     = $win.FindName("BtnMin")
$btnClose   = $win.FindName("BtnClose")
$toolGroup  = $win.FindName("ToolGroup")
$grip       = $win.FindName("Grip")

$workArea = [System.Windows.SystemParameters]::WorkArea
$win.Left = [Math]::Max(10, ($workArea.Width - 490) / 2)
$win.Top  = 10

$win.Add_MouseLeftButtonDown({
    if ($_.ButtonState -eq [System.Windows.Input.MouseButtonState]::Pressed) {
        try { $win.DragMove() } catch {}
    }
})

$script:collapsed = $false
$btnMin.Add_Click({
    $script:collapsed = -not $script:collapsed
    if ($script:collapsed) {
        $toolGroup.Visibility = "Collapsed"
        $btnMin.Content = "＋"
    } else {
        $toolGroup.Visibility = "Visible"
        $btnMin.Content = "—"
    }
})

# ============================================================
# 2. 方案 A：全螢幕切換 (鎖定 UxPlay Studio 並送出 F11)
# ============================================================
$btnFull.Add_Click({
    $proc = Get-Process -Name "uxplay-studio" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
    if (-not $proc) {
        if (Test-Path $studioExe) {
            Start-Process $studioExe -WorkingDirectory $coreDir
            Start-Sleep -Milliseconds 900
            $proc = Get-Process -Name "uxplay-studio" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
        } else {
            [System.Windows.MessageBox]::Show("找不到 core\uxplay-studio.exe，請確認已完整解壓縮 AirClass-Classroom-Pack.zip。", "AirClass", "OK", "Information") | Out-Null
            return
        }
    }
    if ($proc -and $proc.MainWindowHandle -ne [IntPtr]::Zero) {
        [Win32Focus]::ShowWindow($proc.MainWindowHandle, 9) | Out-Null
        [Win32Focus]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
        Start-Sleep -Milliseconds 120
        [System.Windows.Forms.SendKeys]::SendWait("{F11}")
    }
})

$btnBoard.Add_Click({
    Start-Process "https://chenhan12345.github.io/note/"
})

# ============================================================
# 3. 進階可調時間倒數計時器 + 懸浮大字鐘
# ============================================================
$timerXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="課堂倒數計時器" WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" SizeToContent="WidthAndHeight" ShowInTaskbar="False" FontFamily="Microsoft JhengHei UI">
  <Window.Resources>
    <Style x:Key="TBtn" TargetType="Button">
      <Setter Property="Foreground" Value="#F8FAFC"/>
      <Setter Property="Background" Value="#334155"/>
      <Setter Property="FontSize" Value="13"/>
      <Setter Property="FontWeight" Value="SemiBold"/>
      <Setter Property="Padding" Value="10,6"/>
      <Setter Property="Margin" Value="3"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="BorderThickness" Value="0"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="b" Background="{TemplateBinding Background}" CornerRadius="8" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Border CornerRadius="16" Background="#F20F172A" BorderBrush="#475569" BorderThickness="1.2" Padding="16" Width="320">
    <Border.Effect><DropShadowEffect BlurRadius="18" ShadowDepth="4" Opacity="0.5" Color="#000000"/></Border.Effect>
    <StackPanel>
      <DockPanel Margin="0,0,0,8">
        <TextBlock Text="課堂倒數計時器" Foreground="#E2E8F0" FontSize="14" FontWeight="Bold" VerticalAlignment="Center"/>
        <Button x:Name="TClose" Content="✕" DockPanel.Dock="Right" HorizontalAlignment="Right" Width="26" Height="26" Padding="0" Background="#475569" Style="{StaticResource TBtn}"/>
      </DockPanel>
      <TextBlock x:Name="TDisplay" Text="03:00" Foreground="#38BDF8" FontSize="54" FontWeight="Bold" HorizontalAlignment="Center" Margin="0,2,0,4"/>
      <TextBlock x:Name="TStatus" Text="" Foreground="#F87171" FontSize="14" FontWeight="Bold" HorizontalAlignment="Center" Height="20"/>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,4,0,8">
        <TextBox x:Name="InMin" Text="3" Width="46" Height="30" FontSize="15" TextAlignment="Center" VerticalContentAlignment="Center" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#475569"/>
        <TextBlock Text=" 分 " Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="14"/>
        <TextBox x:Name="InSec" Text="0" Width="46" Height="30" FontSize="15" TextAlignment="Center" VerticalContentAlignment="Center" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#475569"/>
        <TextBlock Text=" 秒 " Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="14"/>
        <Button x:Name="TApply" Content="設定" Background="#0284C7" Style="{StaticResource TBtn}"/>
      </StackPanel>
      <WrapPanel HorizontalAlignment="Center" Margin="0,0,0,8">
        <Button x:Name="P1" Content="1分" Style="{StaticResource TBtn}"/>
        <Button x:Name="P3" Content="3分" Style="{StaticResource TBtn}"/>
        <Button x:Name="P5" Content="5分" Style="{StaticResource TBtn}"/>
        <Button x:Name="P10" Content="10分" Style="{StaticResource TBtn}"/>
        <Button x:Name="PPlus30" Content="+30秒" Style="{StaticResource TBtn}"/>
        <Button x:Name="PMinus30" Content="-30秒" Style="{StaticResource TBtn}"/>
      </WrapPanel>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center">
        <Button x:Name="TStart" Content="▶ 開始" Background="#0F766E" Width="92" Style="{StaticResource TBtn}"/>
        <Button x:Name="TReset" Content="重設" Background="#475569" Width="68" Style="{StaticResource TBtn}"/>
        <Button x:Name="TBig" Content="大字置頂" Background="#1E40AF" Width="80" Style="{StaticResource TBtn}"/>
      </StackPanel>
    </StackPanel>
  </Border>
</Window>
"@

$bigClockXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="大字倒數" WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" SizeToContent="WidthAndHeight" ShowInTaskbar="False" FontFamily="Microsoft JhengHei UI">
  <Border CornerRadius="18" Background="#E60F172A" BorderBrush="#38BDF8" BorderThickness="1.5" Padding="20,10" Cursor="SizeAll">
    <StackPanel>
      <TextBlock x:Name="BigTxt" Text="03:00" Foreground="#38BDF8" FontSize="68" FontWeight="Bold" HorizontalAlignment="Center"/>
      <TextBlock Text="按兩下關閉大字顯示" Foreground="#94A3B8" FontSize="11" HorizontalAlignment="Center"/>
    </StackPanel>
  </Border>
</Window>
"@

$script:timerWin = $null
$script:bigWin = $null
$script:shadeWin = $null
$script:shadeTimerPill = $null
$script:shadeTimerText = $null
$script:totalSec = 180
$script:leftSec = 180
$script:timerRunning = $false

function Format-MMSS([int]$sec) {
    if ($sec -lt 0) { $sec = 0 }
    $m = [Math]::Floor($sec / 60)
    $s = $sec % 60
    return ("{0:00}:{1:00}" -f $m, $s)
}

function Update-TimerUI {
    $txt = Format-MMSS $script:leftSec
    $urgent = ($script:leftSec -le 10 -and $script:leftSec -gt 0 -and $script:timerRunning)
    $color = if ($script:leftSec -eq 0) { "#F87171" } elseif ($urgent) { "#EF4444" } else { "#38BDF8" }
    $brush = [System.Windows.Media.BrushConverter]::new().ConvertFromString($color)

    if ($script:timerRunning) {
        $btnTimer.Content = $txt
        $btnTimer.Background = [System.Windows.Media.BrushConverter]::new().ConvertFromString($(if ($urgent) { "#B91C1C" } else { "#0F766E" }))
    } else {
        $btnTimer.Content = "倒數"
        $btnTimer.Background = [System.Windows.Media.BrushConverter]::new().ConvertFromString("#0F766E")
    }

    if ($script:timerWin -and $script:timerWin.IsVisible) {
        $script:timerWin.FindName("TDisplay").Text = $txt
        $script:timerWin.FindName("TDisplay").Foreground = $brush
        $script:timerWin.FindName("TStart").Content = $(if ($script:timerRunning) { "暫停" } else { "▶ 開始" })
    }
    if ($script:bigWin -and $script:bigWin.IsVisible) {
        $script:bigWin.FindName("BigTxt").Text = $txt
        $script:bigWin.FindName("BigTxt").Foreground = $brush
    }
    if ($script:shadeWin -and $script:shadeWin.IsVisible -and $script:shadeTimerPill) {
        if ($script:timerRunning -or $script:leftSec -ne $script:totalSec) {
            $script:shadeTimerPill.Visibility = "Visible"
            $script:shadeTimerText.Text = "倒數計時：$txt"
            $script:shadeTimerText.Foreground = $brush
        } else {
            $script:shadeTimerPill.Visibility = "Collapsed"
        }
    }
}

$cdTimer = New-Object System.Windows.Threading.DispatcherTimer
$cdTimer.Interval = [TimeSpan]::FromSeconds(1)
$cdTimer.Add_Tick({
    if ($script:timerRunning -and $script:leftSec -gt 0) {
        $script:leftSec--
        Update-TimerUI
        if ($script:leftSec -eq 0) {
            $script:timerRunning = $false
            $cdTimer.Stop()
            Update-TimerUI
            if ($script:timerWin -and $script:timerWin.IsVisible) {
                $script:timerWin.FindName("TStatus").Text = "時間到！"
            }
            [System.Media.SystemSounds]::Exclamation.Play()
        }
    }
})

function Set-CountdownSeconds([int]$sec) {
    $sec = [Math]::Max(5, [Math]::Min(5999, $sec))
    $script:totalSec = $sec
    $script:leftSec = $sec
    if ($script:timerWin) {
        $script:timerWin.FindName("TStatus").Text = ""
        $script:timerWin.FindName("InMin").Text = [string][Math]::Floor($sec / 60)
        $script:timerWin.FindName("InSec").Text = [string]($sec % 60)
    }
    Update-TimerUI
}

$btnTimer.Add_Click({
    if ($script:timerWin -and $script:timerWin.IsVisible) {
        $script:timerWin.Hide()
        return
    }
    if (-not $script:timerWin) {
        $script:timerWin = Parse-Xaml $timerXaml
        $script:timerWin.Left = [Math]::Max(10, $win.Left + 80)
        $script:timerWin.Top  = $win.Top + 56
        $script:timerWin.Add_MouseLeftButtonDown({ try { $script:timerWin.DragMove() } catch {} })
        $script:timerWin.FindName("TClose").Add_Click({ $script:timerWin.Hide() })
        $script:timerWin.FindName("TApply").Add_Click({
            $m = 0; $s = 0
            [void][int]::TryParse($script:timerWin.FindName("InMin").Text, [ref]$m)
            [void][int]::TryParse($script:timerWin.FindName("InSec").Text, [ref]$s)
            $script:timerRunning = $false; $cdTimer.Stop()
            Set-CountdownSeconds ($m * 60 + $s)
        })
        $script:timerWin.FindName("P1").Add_Click({ $script:timerRunning = $false; $cdTimer.Stop(); Set-CountdownSeconds 60 })
        $script:timerWin.FindName("P3").Add_Click({ $script:timerRunning = $false; $cdTimer.Stop(); Set-CountdownSeconds 180 })
        $script:timerWin.FindName("P5").Add_Click({ $script:timerRunning = $false; $cdTimer.Stop(); Set-CountdownSeconds 300 })
        $script:timerWin.FindName("P10").Add_Click({ $script:timerRunning = $false; $cdTimer.Stop(); Set-CountdownSeconds 600 })
        $script:timerWin.FindName("PPlus30").Add_Click({
            $script:leftSec = [Math]::Min(5999, $script:leftSec + 30)
            if ($script:leftSec -gt $script:totalSec) { $script:totalSec = $script:leftSec }
            $script:timerWin.FindName("TStatus").Text = ""
            Update-TimerUI
        })
        $script:timerWin.FindName("PMinus30").Add_Click({
            $script:leftSec = [Math]::Max(5, $script:leftSec - 30)
            Update-TimerUI
        })
        $script:timerWin.FindName("TStart").Add_Click({
            if ($script:leftSec -le 0) { $script:leftSec = $script:totalSec }
            $script:timerWin.FindName("TStatus").Text = ""
            $script:timerRunning = -not $script:timerRunning
            if ($script:timerRunning) { $cdTimer.Start() } else { $cdTimer.Stop() }
            Update-TimerUI
        })
        $script:timerWin.FindName("TReset").Add_Click({
            $script:timerRunning = $false; $cdTimer.Stop()
            $script:leftSec = $script:totalSec
            $script:timerWin.FindName("TStatus").Text = ""
            Update-TimerUI
        })
        $script:timerWin.FindName("TBig").Add_Click({
            if ($script:bigWin -and $script:bigWin.IsVisible) {
                $script:bigWin.Hide()
            } else {
                if (-not $script:bigWin) {
                    $script:bigWin = Parse-Xaml $bigClockXaml
                    $script:bigWin.Left = $workArea.Width - 280
                    $script:bigWin.Top  = 64
                    $script:bigWin.Add_MouseLeftButtonDown({ try { $script:bigWin.DragMove() } catch {} })
                    $script:bigWin.Add_MouseDoubleClick({ $script:bigWin.Hide() })
                }
                $script:bigWin.Show()
                Update-TimerUI
            }
        })
    }
    $script:timerWin.Show()
    Update-TimerUI
})

# ============================================================
# 4. 課堂隨機抽籤 (支援座號範圍、抽多人、不重複與動畫)
# ============================================================
$lotXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="課堂抽籤" WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" SizeToContent="WidthAndHeight" ShowInTaskbar="False" FontFamily="Microsoft JhengHei UI">
  <Window.Resources>
    <Style x:Key="LBtn" TargetType="Button">
      <Setter Property="Foreground" Value="#F8FAFC"/>
      <Setter Property="Background" Value="#334155"/>
      <Setter Property="FontSize" Value="13"/>
      <Setter Property="FontWeight" Value="SemiBold"/>
      <Setter Property="Padding" Value="10,6"/>
      <Setter Property="Margin" Value="3"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="BorderThickness" Value="0"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="b" Background="{TemplateBinding Background}" CornerRadius="8" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Border CornerRadius="16" Background="#F20F172A" BorderBrush="#475569" BorderThickness="1.2" Padding="16" Width="340">
    <Border.Effect><DropShadowEffect BlurRadius="18" ShadowDepth="4" Opacity="0.5" Color="#000000"/></Border.Effect>
    <StackPanel>
      <DockPanel Margin="0,0,0,8">
        <TextBlock Text="課堂隨機抽籤" Foreground="#E2E8F0" FontSize="14" FontWeight="Bold" VerticalAlignment="Center"/>
        <Button x:Name="LClose" Content="✕" DockPanel.Dock="Right" HorizontalAlignment="Right" Width="26" Height="26" Padding="0" Background="#475569" Style="{StaticResource LBtn}"/>
      </DockPanel>
      <Border Background="#1E293B" CornerRadius="12" Padding="12,14" Margin="0,2,0,10">
        <TextBlock x:Name="LResult" Text="準備抽籤" Foreground="#FBBF24" FontSize="44" FontWeight="Bold" HorizontalAlignment="Center" TextWrapping="Wrap" TextAlignment="Center"/>
      </Border>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,0,0,8">
        <TextBlock Text="座號 " Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="13"/>
        <TextBox x:Name="LStart" Text="1" Width="42" Height="28" FontSize="14" TextAlignment="Center" VerticalContentAlignment="Center" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#475569"/>
        <TextBlock Text=" 到 " Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="13"/>
        <TextBox x:Name="LEnd" Text="30" Width="42" Height="28" FontSize="14" TextAlignment="Center" VerticalContentAlignment="Center" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#475569"/>
        <TextBlock Text="  抽 " Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="13"/>
        <TextBox x:Name="LCount" Text="1" Width="36" Height="28" FontSize="14" TextAlignment="Center" VerticalContentAlignment="Center" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#475569"/>
        <TextBlock Text=" 位" Foreground="#CBD5E1" VerticalAlignment="Center" FontSize="13"/>
      </StackPanel>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,0,0,8">
        <CheckBox x:Name="LNoRepeat" Content="不重複抽籤" IsChecked="True" Foreground="#E2E8F0" FontSize="13" VerticalContentAlignment="Center" Margin="0,0,14,0"/>
        <TextBlock x:Name="LRemain" Text="剩餘：30 人" Foreground="#94A3B8" VerticalAlignment="Center" FontSize="12"/>
      </StackPanel>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,0,0,6">
        <Button x:Name="LDraw" Content="★ 開始抽籤" Background="#D97706" Width="130" Style="{StaticResource LBtn}"/>
        <Button x:Name="LReset" Content="重置名單" Background="#475569" Width="90" Style="{StaticResource LBtn}"/>
      </StackPanel>
      <TextBlock x:Name="LHistory" Text="已抽出：尚無" Foreground="#94A3B8" FontSize="12" TextWrapping="Wrap" MaxHeight="52"/>
    </StackPanel>
  </Border>
</Window>
"@

$script:lotWin = $null
$script:rollTimer = $null
$script:drawnList = New-Object System.Collections.Generic.List[int]
$script:rng = New-Object System.Random

function Refresh-LotteryStatus {
    if (-not $script:lotWin) { return }
    $s = 1; $e = 30
    [void][int]::TryParse($script:lotWin.FindName("LStart").Text, [ref]$s)
    [void][int]::TryParse($script:lotWin.FindName("LEnd").Text, [ref]$e)
    if ($e -lt $s) { $e = $s }
    $noRep = [bool]$script:lotWin.FindName("LNoRepeat").IsChecked
    $pool = @($s..$e | Where-Object { -not ($noRep -and $script:drawnList.Contains($_)) })
    $script:lotWin.FindName("LRemain").Text = "剩餘：$($pool.Count) 人"
    $script:lotWin.FindName("LHistory").Text = if ($script:drawnList.Count -gt 0) { "已抽出：" + ($script:drawnList -join "、") } else { "已抽出：尚無" }
}

$btnLottery.Add_Click({
    if ($script:lotWin -and $script:lotWin.IsVisible) {
        $script:lotWin.Hide()
        return
    }
    if (-not $script:lotWin) {
        $script:lotWin = Parse-Xaml $lotXaml
        $script:lotWin.Left = [Math]::Max(10, $win.Left + 150)
        $script:lotWin.Top  = $win.Top + 56
        $script:lotWin.Add_MouseLeftButtonDown({ try { $script:lotWin.DragMove() } catch {} })
        $script:lotWin.FindName("LClose").Add_Click({ $script:lotWin.Hide() })

        $script:lotWin.FindName("LReset").Add_Click({
            $script:drawnList.Clear()
            $script:lotWin.FindName("LResult").Text = "準備抽籤"
            Refresh-LotteryStatus
        })

        $script:rollTimer = New-Object System.Windows.Threading.DispatcherTimer
        $script:rollTimer.Interval = [TimeSpan]::FromMilliseconds(55)
        $script:rollStep = 0
        $script:finalPick = @()

        $script:rollTimer.Add_Tick({
            $script:rollStep++
            $s = 1; $e = 30
            [void][int]::TryParse($script:lotWin.FindName("LStart").Text, [ref]$s)
            [void][int]::TryParse($script:lotWin.FindName("LEnd").Text, [ref]$e)
            if ($e -lt $s) { $e = $s }
            if ($script:rollStep -lt 16) {
                $fake = for ($i = 0; $i -lt $script:finalPick.Count; $i++) { $script:rng.Next($s, $e + 1) }
                $script:lotWin.FindName("LResult").Text = ($fake -join "、") + " 號"
            } else {
                $script:rollTimer.Stop()
                $script:lotWin.FindName("LResult").Text = ($script:finalPick -join "、") + " 號"
                $script:lotWin.FindName("LDraw").IsEnabled = $true
                if ($script:lotWin.FindName("LNoRepeat").IsChecked) {
                    foreach ($n in $script:finalPick) { if (-not $script:drawnList.Contains($n)) { $script:drawnList.Add($n) } }
                }
                Refresh-LotteryStatus
                [System.Media.SystemSounds]::Asterisk.Play()
            }
        })

        $script:lotWin.FindName("LDraw").Add_Click({
            $s = 1; $e = 30; $cnt = 1
            [void][int]::TryParse($script:lotWin.FindName("LStart").Text, [ref]$s)
            [void][int]::TryParse($script:lotWin.FindName("LEnd").Text, [ref]$e)
            [void][int]::TryParse($script:lotWin.FindName("LCount").Text, [ref]$cnt)
            if ($e -lt $s) { $e = $s }
            $cnt = [Math]::Max(1, [Math]::Min(10, $cnt))
            $noRep = [bool]$script:lotWin.FindName("LNoRepeat").IsChecked
            $pool = @($s..$e | Where-Object { -not ($noRep -and $script:drawnList.Contains($_)) })
            if ($pool.Count -eq 0) {
                $script:lotWin.FindName("LResult").Text = "已全部抽完"
                return
            }
            $take = [Math]::Min($cnt, $pool.Count)
            $script:finalPick = @($pool | Get-Random -Count $take)
            $script:rollStep = 0
            $script:lotWin.FindName("LDraw").IsEnabled = $false
            $script:rollTimer.Start()
        })
    }
    $script:lotWin.Show()
    Refresh-LotteryStatus
})

# ============================================================
# 5. 質感課堂休息/暫停遮罩 (非全黑：星空藍/森林綠/暖琥珀 + 時鐘 + 標語)
# ============================================================
$shadeXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="課堂遮罩" WindowStyle="None" WindowState="Maximized"
        Topmost="True" ShowInTaskbar="False" FontFamily="Microsoft JhengHei UI">
  <Window.Resources>
    <Style x:Key="SBtn" TargetType="Button">
      <Setter Property="Foreground" Value="#E2E8F0"/>
      <Setter Property="Background" Value="#33FFFFFF"/>
      <Setter Property="FontSize" Value="13"/>
      <Setter Property="Padding" Value="12,6"/>
      <Setter Property="Margin" Value="4"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="BorderThickness" Value="0"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="b" Background="{TemplateBinding Background}" CornerRadius="14" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.82"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Grid x:Name="ShadeBg">
    <Grid.Background>
      <LinearGradientBrush StartPoint="0,0" EndPoint="1,1">
        <GradientStop Color="#0F172A" Offset="0"/>
        <GradientStop Color="#1E3A8A" Offset="0.55"/>
        <GradientStop Color="#0F172A" Offset="1"/>
      </LinearGradientBrush>
    </Grid.Background>

    <StackPanel VerticalAlignment="Center" HorizontalAlignment="Center" MaxWidth="980" Margin="40">
      <TextBlock x:Name="ShadeDate" Text="" Foreground="#94A3B8" FontSize="22" HorizontalAlignment="Center" Margin="0,0,0,6"/>
      <TextBlock x:Name="ShadeClock" Text="12:00:00" Foreground="#F8FAFC" FontSize="96" FontWeight="Bold" HorizontalAlignment="Center" Margin="0,0,0,22"/>

      <Border x:Name="ShadeTimerPill" Visibility="Collapsed" Background="#33000000" BorderBrush="#38BDF8" BorderThickness="1.5" CornerRadius="22" Padding="24,10" HorizontalAlignment="Center" Margin="0,0,0,22">
        <TextBlock x:Name="ShadeTimerText" Text="倒數計時：03:00" Foreground="#38BDF8" FontSize="34" FontWeight="Bold"/>
      </Border>

      <Border Background="#26FFFFFF" CornerRadius="20" Padding="34,22" HorizontalAlignment="Center">
        <TextBlock x:Name="ShadeMsg" Text="請先完成習作，稍後檢討" Foreground="#F8FAFC" FontSize="38" FontWeight="Bold" TextWrapping="Wrap" TextAlignment="Center"/>
      </Border>

      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,28,0,8">
        <Button x:Name="Msg1" Content="完成習作" Style="{StaticResource SBtn}"/>
        <Button x:Name="Msg2" Content="下課休息" Style="{StaticResource SBtn}"/>
        <Button x:Name="Msg3" Content="小組討論中" Style="{StaticResource SBtn}"/>
        <Button x:Name="Msg4" Content="安靜閱讀" Style="{StaticResource SBtn}"/>
      </StackPanel>

      <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,6,0,0">
        <TextBox x:Name="CustomMsgBox" Text="請先完成習作，稍後檢討" Width="320" Height="34" FontSize="14" Padding="10,0" VerticalContentAlignment="Center" Background="#33000000" Foreground="#F8FAFC" BorderBrush="#64748B"/>
        <Button x:Name="ApplyMsg" Content="套用文字" Background="#0284C7" Style="{StaticResource SBtn}"/>
      </StackPanel>
    </StackPanel>

    <StackPanel Orientation="Horizontal" VerticalAlignment="Bottom" HorizontalAlignment="Center" Margin="0,0,0,28">
      <Button x:Name="ThemeBlue" Content="星空藍" Background="#1D4ED8" Style="{StaticResource SBtn}"/>
      <Button x:Name="ThemeGreen" Content="森林綠" Background="#047857" Style="{StaticResource SBtn}"/>
      <Button x:Name="ThemeWarm" Content="暖琥珀" Background="#B45309" Style="{StaticResource SBtn}"/>
      <Button x:Name="ShadeExit" Content="解除遮罩 (Esc)" Background="#991B1B" Style="{StaticResource SBtn}"/>
    </StackPanel>
  </Grid>
</Window>
"@

function Set-ShadeTheme($grid, [string]$c1, [string]$c2) {
    $lg = New-Object System.Windows.Media.LinearGradientBrush
    $lg.StartPoint = New-Object System.Windows.Point(0, 0)
    $lg.EndPoint   = New-Object System.Windows.Point(1, 1)
    $conv = New-Object System.Windows.Media.BrushConverter
    $col1 = ([System.Windows.Media.ColorConverter]::ConvertFromString($c1))
    $col2 = ([System.Windows.Media.ColorConverter]::ConvertFromString($c2))
    $lg.GradientStops.Add((New-Object System.Windows.Media.GradientStop($col1, 0)))
    $lg.GradientStops.Add((New-Object System.Windows.Media.GradientStop($col2, 0.55)))
    $lg.GradientStops.Add((New-Object System.Windows.Media.GradientStop($col1, 1)))
    $grid.Background = $lg
}

$clockTimer = New-Object System.Windows.Threading.DispatcherTimer
$clockTimer.Interval = [TimeSpan]::FromSeconds(1)
$clockTimer.Add_Tick({
    if ($script:shadeWin -and $script:shadeWin.IsVisible) {
        $now = Get-Date
        $script:shadeWin.FindName("ShadeClock").Text = $now.ToString("HH:mm:ss")
        $script:shadeWin.FindName("ShadeDate").Text  = $now.ToString("yyyy/MM/dd dddd")
    }
})

$script:shadeBg  = $null
$script:shadeMsg = $null
$script:shadeBox = $null

$btnShade.Add_Click({
    if ($script:shadeWin -and $script:shadeWin.IsVisible) {
        $script:shadeWin.Hide()
        $clockTimer.Stop()
        return
    }
    if (-not $script:shadeWin) {
        $script:shadeWin       = Parse-Xaml $shadeXaml
        $script:shadeBg        = $script:shadeWin.FindName("ShadeBg")
        $script:shadeMsg       = $script:shadeWin.FindName("ShadeMsg")
        $script:shadeBox       = $script:shadeWin.FindName("CustomMsgBox")
        $script:shadeTimerPill = $script:shadeWin.FindName("ShadeTimerPill")
        $script:shadeTimerText = $script:shadeWin.FindName("ShadeTimerText")

        $script:shadeWin.FindName("Msg1").Add_Click({ $script:shadeMsg.Text = "請先完成習作，稍後檢討"; $script:shadeBox.Text = $script:shadeMsg.Text })
        $script:shadeWin.FindName("Msg2").Add_Click({ $script:shadeMsg.Text = "下課休息時間，請記得喝水走動"; $script:shadeBox.Text = $script:shadeMsg.Text })
        $script:shadeWin.FindName("Msg3").Add_Click({ $script:shadeMsg.Text = "小組討論進行中，請輕聲交流"; $script:shadeBox.Text = $script:shadeMsg.Text })
        $script:shadeWin.FindName("Msg4").Add_Click({ $script:shadeMsg.Text = "請安靜閱讀，準備開始上課"; $script:shadeBox.Text = $script:shadeMsg.Text })
        $script:shadeWin.FindName("ApplyMsg").Add_Click({ if ($script:shadeBox.Text.Trim()) { $script:shadeMsg.Text = $script:shadeBox.Text.Trim() } })

        $script:shadeWin.FindName("ThemeBlue").Add_Click({ Set-ShadeTheme $script:shadeBg "#0F172A" "#1E3A8A" })
        $script:shadeWin.FindName("ThemeGreen").Add_Click({ Set-ShadeTheme $script:shadeBg "#06281E" "#065F46" })
        $script:shadeWin.FindName("ThemeWarm").Add_Click({ Set-ShadeTheme $script:shadeBg "#1C1917" "#78350F" })
        $script:shadeWin.FindName("ShadeExit").Add_Click({ $script:shadeWin.Hide(); $clockTimer.Stop() })
        $script:shadeWin.Add_KeyDown({ if ($_.Key -eq "Escape") { $script:shadeWin.Hide(); $clockTimer.Stop() } })
    }
    $now = Get-Date
    $script:shadeWin.FindName("ShadeClock").Text = $now.ToString("HH:mm:ss")
    $script:shadeWin.FindName("ShadeDate").Text  = $now.ToString("yyyy/MM/dd dddd")
    $clockTimer.Start()
    $script:shadeWin.Show()
    Update-TimerUI
    $win.Activate() | Out-Null
})

# ============================================================
# 6. 關閉工具列
# ============================================================
$btnClose.Add_Click({
    $cdTimer.Stop()
    $clockTimer.Stop()
    if ($script:timerWin) { $script:timerWin.Close() }
    if ($script:bigWin)   { $script:bigWin.Close() }
    if ($script:lotWin)   { $script:lotWin.Close() }
    if ($script:shadeWin) { $script:shadeWin.Close() }
    $win.Close()
})

[void]$win.ShowDialog()
