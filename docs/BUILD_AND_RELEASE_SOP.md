# AirClass v2.0 建置、除錯與發佈標準作業程序 (SOP)

本文件整理自 AirClass v2.0.0 ～ v2.0.5 實戰驗證經驗，供未來更新、維護與雲端打包時直接依循，確保每次發佈都能開箱即用、零殘留、零 `-65563` 錯誤。

---

## 1. 專案目錄與打包結構規範

最終釋出壓縮檔 `AirClass-Classroom-Pack.zip` 必須具備以下結構：

```text
AirClass-Classroom-Pack/
├── 01_第一次使用請先執行_環境設定.bat
├── 02_啟動投影開始上課.bat
├── AirClassToolbar.exe          # .NET 8 WPF 課堂浮動工具列（已接管 uxplay.exe）
├── NOTICE.md / README.md
├── scripts/
│   └── setup-airplay-env.ps1    # 防火牆放行 + Bonjour Service 自癒安裝
└── core/
    ├── NOTICE.md
    ├── bin/
    │   ├── uxplay.exe           # FDH2/UxPlay 原生核心 (-DUSE_DNS_SD=1)
    │   ├── mDNSResponder.exe    # Bonjour 服務執行檔
    │   ├── dnssd.dll            # Bonjour SDK 動態連結庫
    │   └── *.dll                # 透過 ldd 收集之 MSYS2 UCRT64 相依 DLL
    └── lib/
        └── gstreamer-1.0/       # 瘦身後的 GStreamer 外掛 DLL
```

---

## 2. 雲端編譯與打包規範 (`.github/workflows/build-v2-portable.yml`)

1. **必須啟用 Bonjour SDK (`-DUSE_DNS_SD=1`) 與跨 CPU 相容旗標 (`-DNO_MARCH_NATIVE=ON`)**：
   - 雖然 `FDH2/UxPlay` 支援無 Bonjour 編譯，但在 Windows 教室環境實測下，必須搭配 `Bonjour SDK`（`dnssd.dll` + `mDNSResponder.exe`）與 `-DUSE_DNS_SD=1`，iPad「螢幕鏡像輸出」才能穩定搜尋到裝置。
   - **務必加上 `-DNO_MARCH_NATIVE=ON`**：`FDH2/UxPlay` 預設會在 CMake 啟用 `-O3 -march=native`，若 GitHub Actions 雲端編譯機使用較新 CPU（含 AVX-512 等指令集），編譯出來的 `uxplay.exe` 在一般筆電／教室電腦執行會直接以 `0xC000001D`（`-1073741795` 非法指令）閃退，加上 `-DNO_MARCH_NATIVE=ON` 可確保所有 x64 電腦相容。
2. **三段式 `ldd` 相依 DLL 收集與 YouTube `-hls` 串流模組規範**：
   - 除了掃描 `uxplay.exe` 與 `core/lib/gstreamer-1.0/*.dll`，還必須打包 `core/lib/gio/modules/*.dll`（`glib-networking` TLS 模組）、`core/libexec/gstreamer-1.0/gst-plugin-scanner.exe`、`core/share/glib-2.0/schemas/gschemas.compiled` 與 `core/ssl/cert.pem`，並執行三輪 `ldd` 收集完整相依 DLL。
   - 嚴禁排除 `libgstsoup.dll`（`souphttpsrc`），否則啟用 `-hls` 播放 YouTube App 串流時會因無法建立 HTTPS 連線導致畫面消失。
   - 打包最後必須以臨時複製的 `_gst-inspect-test.exe`（清空 `/ucrt64/bin` PATH）隔離驗證 `souphttpsrc`、`hlsdemux`、`hlsdemux2`、`playbin`、`playbin3`、`avdec_h264`、`d3d11videosink`、`wasapi2sink` 皆可獨立載入。
3. **排除非必要外掛（避免啟動警告）**：
   - 打包時必須明確排除 `libgstcodec2json.dll`（以及其他肥大且 AirPlay/HLS 用不到的外掛，如 `opencv`、`vulkan`、`gtk`、`qml`、`qt6`、`qt5`、`webrtc`、`zbar`、`x265` 等），避免執行時跳出 GStreamer plugin 載入警告。
4. **獨立觸發條件**：
   - 推送 `v2.*` 標籤（或於 GitHub Actions 手動 `workflow_dispatch`）時自動執行 `build-uxplay`、`build-wpf`、`assemble` 三項作業，**絕對不改動 `v1.0.0` Release**。

---

## 3. WPF 工具列啟動 `uxplay.exe` 與 Bonjour 黃金鐵律 (`UxPlayService.cs`)

任何修改 `src/AirClassToolbar/Services/UxPlayService.cs` 時，必須遵守以下五項核心規範：

1. **工作目錄與環境變數隔離**：
   - `ProcessStartInfo.WorkingDirectory` 必須設為 `core\bin` 完整路徑（由 `AppContext.BaseDirectory` 動態推算）。
   - 子行程環境變數必須設定：
     - `PATH`：將 `core\bin` 置於最前方（`${binDir};{curPath}`）。
     - `GST_PLUGIN_PATH` / `GST_PLUGIN_PATH_1_0`：指向 `core\lib\gstreamer-1.0`。
     - `GST_PLUGIN_SYSTEM_PATH` / `GST_PLUGIN_SYSTEM_PATH_1_0`：設為空字串 `""`，避免被電腦其他軟體的 GStreamer 套件干擾。
     - `GST_PLUGIN_SCANNER` / `GST_PLUGIN_SCANNER_1_0`：指向 `core\libexec\gstreamer-1.0\gst-plugin-scanner.exe`。
     - `GIO_EXTRA_MODULES`：指向 `core\lib\gio\modules`（YouTube HTTPS HLS 必備）。
     - `GSETTINGS_SCHEMA_DIR`：指向 `core\share\glib-2.0\schemas`。
     - `SSL_CERT_FILE` / `GTLS_SYSTEM_CA_FILE`：指向 `core\ssl\cert.pem`。
     - `GST_REGISTRY`：指向 `core\gst-registry.bin`。
     - `LANG`：設為 `en_US.UTF-8`。
2. **Bonjour / `mDNSResponder.exe` 正確啟動順序（根治 `-65563`）**：
   - `mDNSResponder.exe` 是 Windows 服務執行檔，**嚴禁不帶參數直接啟動**（直接執行會因無法連接 SCM 而立刻結束）。
   - 啟動 `uxplay.exe` 前必須執行 `EnsureMdnsResponderReady(binDir)`：
     1. **避免重複啟動**：若系統已有 `mDNSResponder` 進程執行中，直接沿用，不重複啟動。
     2. **優先啟動既有服務**：若系統已註冊 `Bonjour Service`，透過 `sc.exe start "Bonjour Service"` 啟動（必要時自動以 `Verb = "runas"` 提權）。
     3. **自動註冊並等待就緒**：若無服務或啟動失敗，以 `mDNSResponder.exe -install` 註冊並啟動，輪詢等待最多 2.5 秒確認 `mDNSResponder` 進程已存在，並額外 `Thread.Sleep(500)` 讓 IPC 就緒後，再啟動 `uxplay.exe`。
3. **日誌與完整錯誤碼保留**：
   - 在啟動 mDNS 與 `uxplay.exe` 前即先開啟 `logs\uxplay.log`，記錄 `[SYS]`、`[OUT]`、`[ERR]` 完整歷程。
   - 狀態列提示使用 `_recentLines` 保留最近 4 行輸出（以 ` | ` 串接），確保數字錯誤碼（如 `-65563`）不會被下一行文字覆蓋。
4. **防殘留保護 (`JobObject.cs`)**：
   - 使用 Windows Job Object (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) 綁定 `uxplay.exe` 子行程，確保關閉工具列或異常閃退時自動釋放 Port 5000 / 7000-7100。

---

## 4. 環境部署腳本自癒規範 (`scripts/setup-airplay-env.ps1`)

- 放行 `UDP 5353`、`TCP 5000`、`TCP/UDP 7000-7100` 及 `core\bin\uxplay.exe`、`core\bin\mDNSResponder.exe`。
- 若電腦曾於其他舊資料夾安裝過 `Bonjour Service`（導致路徑失效無法啟動），腳本必須自動執行 `sc.exe delete "Bonjour Service"`，再以目前資料夾的 `core\bin\mDNSResponder.exe -install` 重新註冊並啟動。

---

## 5. 未來版本更新與發佈標準流程

1. 修改 `src/AirClassToolbar/...` 或 `scripts/...` 等程式檔案。
2. 同步更新以下三處之 V2 下載連結為新版本號（例如 `v2.0.6`），**V1.0.0 連結保持不動**：
   - `chenhan12345/airclass`：`index.html`
   - `chenhan12345/chenhan12345.github.io`：`tools.json`、`index.html`
3. 將所有變更 Commit 並 Push 至 `main` 分支。
4. 於 `chenhan12345/airclass` 建立新 Release 與標籤（例如 `v2.0.6`），自動觸發 `Build AirClass v2 Portable (Native UxPlay)` Workflow。
5. 確認 GitHub Actions 中 `build-uxplay`、`build-wpf`、`assemble` 三項皆為 `completed | success`，且 Release 已附加 `AirClass-Classroom-Pack.zip`。
6. 下載實測時：解壓至新資料夾 → 先執行一次 `01_第一次使用請先執行_環境設定.bat` → 再執行 `02_啟動投影開始上課.bat` 驗證綠燈待命與 iPad 投影畫面。

---

## 6. 核心凍結與後續改版原則（v2.0.6 起適用）

- **底層投影功能已驗證穩定，後續請勿貿然更動**：`v2.0.6` 之 `uxplay.exe` 編譯參數、`Bonjour Service` 啟動流程、`UxPlayService.cs` 與 `build-v2-portable.yml` 打包結構皆已實測通過，未來改版**不應貿然修改核心投影邏輯**。
- **未來改版範圍**：僅針對 **WPF 課堂浮動工具列的小功能與教學輔助介面**（如計時器、抽籤、遮罩、捷徑或 UI 細節）進行擴充與調整。
- **YouTube 播放建議**：實測 `-hls` 直連模式仍可能受 YouTube App 端變動影響，對外說明建議保持預設純螢幕鏡像，並於 iPad 使用 **Safari / Chrome 瀏覽器開啟 YouTube 網頁版**播放。
