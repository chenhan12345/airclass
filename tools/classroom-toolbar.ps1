# AirClass - 課堂輔助浮動工具列 (大墩國中 Hank 老師)
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$rootDir = Split-Path -Parent $PSScriptRoot
$coreDir = Join-Path $rootDir "core"

$form = New-Object System.Windows.Forms.Form
$form.Text = "AirClass 課堂工具列"
$form.Size = New-Object System.Drawing.Size(430, 54)
$form.FormBorderStyle = "None"
$form.TopMost = $true
$form.StartPosition = "Manual"
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$form.Location = New-Object System.Drawing.Point(([int](($screen.Width - 430) / 2)), 14)
$form.BackColor = [System.Drawing.Color]::FromArgb(15, 23, 42)

# 允許拖曳移動工具列
$dragging = $false
$dragCursor = [System.Drawing.Point]::Empty
$dragForm = [System.Drawing.Point]::Empty
$form.Add_MouseDown({
    $script:dragging = $true
    $script:dragCursor = [System.Windows.Forms.Cursor]::Position
    $script:dragForm = $form.Location
})
$form.Add_MouseMove({
    if ($script:dragging) {
        $diff = [System.Drawing.Point]::Subtract([System.Windows.Forms.Cursor]::Position, [System.Drawing.Size]$script:dragCursor)
        $form.Location = [System.Drawing.Point]::Add($script:dragForm, [System.Drawing.Size]$diff)
    }
})
$form.Add_MouseUp({ $script:dragging = $false })

function New-ToolBtn($text, $x, $w, $bgHex) {
    $b = New-Object System.Windows.Forms.Button
    $b.Text = $text
    $b.Location = New-Object System.Drawing.Point($x, 8)
    $b.Size = New-Object System.Drawing.Size($w, 38)
    $b.FlatStyle = "Flat"
    $b.FlatAppearance.BorderSize = 0
    $b.BackColor = [System.Drawing.ColorTranslator]::FromHtml($bgHex)
    $b.ForeColor = [System.Drawing.Color]::White
    $b.Font = New-Object System.Drawing.Font("Microsoft JhengHei", 9.5, [System.Drawing.FontStyle]::Bold)
    $b.Cursor = [System.Windows.Forms.Cursors]::Hand
    return $b
}

$btnAir = New-ToolBtn "📡 啟動投影" 12 96 "#0284c7"
$btnBoard = New-ToolBtn "📝 課堂白板" 114 96 "#2563eb"
$btnBlack = New-ToolBtn "⬛ 黑屏遮罩" 216 96 "#334155"
$btnTimer = New-ToolBtn "⏱️ 3分鐘" 318 72 "#0f766e"
$btnClose = New-ToolBtn "✕" 394 28 "#7f1d1d"

$btnAir.Add_Click({
    $studioExe = Join-Path $coreDir "uxplay-studio.exe"
    if (Test-Path $studioExe) {
        Start-Process $studioExe -WorkingDirectory $coreDir
    } else {
        [System.Windows.Forms.MessageBox]::Show("找不到 core\uxplay-studio.exe，請確認您下載的是 Assets 內的 AirClass-Classroom-Pack.zip 並已完整解壓縮。", "找不到投影核心", "OK", "Information") | Out-Null
    }
})

$btnBoard.Add_Click({
    Start-Process "https://chenhan12345.github.io/note/"
})

# 黑屏遮罩視窗
$blackForm = $null
$btnBlack.Add_Click({
    if ($null -eq $script:blackForm -or $script:blackForm.IsDisposed) {
        $bf = New-Object System.Windows.Forms.Form
        $bf.FormBorderStyle = "None"
        $bf.WindowState = "Maximized"
        $bf.BackColor = [System.Drawing.Color]::Black
        $bf.TopMost = $true
        $lbl = New-Object System.Windows.Forms.Label
        $lbl.Text = "畫面已暫停（點擊任意處恢復）"
        $lbl.ForeColor = [System.Drawing.Color]::FromArgb(100, 116, 139)
        $lbl.Font = New-Object System.Drawing.Font("Microsoft JhengHei", 16)
        $lbl.AutoSize = $true
        $lbl.Location = New-Object System.Drawing.Point(40, 40)
        $bf.Controls.Add($lbl)
        $bf.Add_Click({ $bf.Close() })
        $lbl.Add_Click({ $bf.Close() })
        $script:blackForm = $bf
        $bf.Show()
        $form.BringToFront()
    } else {
        $script:blackForm.Close()
    }
})

# 3 分鐘倒數計時
$script:secLeft = 0
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 1000
$timer.Add_Tick({
    if ($script:secLeft -gt 0) {
        $script:secLeft--
        $m = [math]::Floor($script:secLeft / 60)
        $s = $script:secLeft % 60
        $btnTimer.Text = ("{0:00}:{1:00}" -f $m, $s)
        if ($script:secLeft -eq 0) {
            $timer.Stop()
            $btnTimer.Text = "⏱️ 時間到"
            [System.Media.SystemSounds]::Exclamation.Play()
        }
    }
})
$btnTimer.Add_Click({
    if ($timer.Enabled) {
        $timer.Stop()
        $script:secLeft = 0
        $btnTimer.Text = "⏱️ 3分鐘"
    } else {
        $script:secLeft = 180
        $btnTimer.Text = "03:00"
        $timer.Start()
    }
})

$btnClose.Add_Click({ $form.Close() })

$form.Controls.AddRange(@($btnAir, $btnBoard, $btnBlack, $btnTimer, $btnClose))
[void]$form.ShowDialog()
