# AirPlay 上課投影整合包 (AirClass v2.0)

由 **大墩國中 Hank 老師** 整合製作之教室無線投影與教學輔助整合包。**v2.0 改版全面直連最新版原生 `FDH2/UxPlay` 核心**，由內建的現代化 WPF 課堂浮動工具列直接背景控管、一鍵改名、自動彈出 4 位數 PIN 碼，並保留完整課堂工具。

---

## ✨ v2.0 核心亮點

1. **直連原生 `FDH2/UxPlay` 核心（免安裝、免額外視窗）**
   - 雲端 MSYS2 UCRT64 自動編譯最新版 `uxplay.exe` 並瘦身打包 GStreamer 外掛。
   - 預設免安裝 Bonjour 即可探索投影（亦支援透過 Workflow 參數切換 Bonjour）。
2. **WPF 課堂浮動工具列直接接管投影 (`AirClassToolbar.exe`)**
   - 背景自動啟動 `core\bin\uxplay.exe`，支援 Windows Job Object 防殘留保護，關閉工具列即徹底釋放連接埠。
   - **⚙ 設定視窗**：隨時修改投影裝置名稱（預設 `AirClass-<電腦名稱>`）、開啟 4 位數 PIN 碼、YouTube 串流（`-hls`）、連線自動全螢幕（`-fs`），儲存即自動重啟套用。
   - **超大字體 PIN 碼彈窗**：偵測到 iPad 連線驗證時自動於螢幕中央顯示 4 位數 PIN 碼，連線成功後自動關閉。
   - **完整教學工具**：一鍵全螢幕切換、線上課堂白板、可調時間倒數＋大字置頂鐘、不重複課堂抽籤、3 款質感休息遮罩。

---

## 🚀 快速使用

1. 下載 `AirClass-Classroom-Pack.zip` 並解壓縮。
2. 第一次使用請執行 **`01_第一次使用請先執行_環境設定.bat`**（自動請求系統管理員權限，放行 `core\bin\uxplay.exe` 與連接埠）。
3. 點兩下 **`02_啟動投影開始上課.bat`**，即會啟動 WPF 課堂浮動工具列並於背景自動待命接收 iPad 鏡像投影。
4. 若需修改投影裝置名稱或開啟 4 位數 PIN 碼，請直接點擊工具列上的 **⚙ 設定** 按鈕，儲存後即刻生效！

---

## 🛠️ 開發、除錯與發佈規範

- 完整建置、Bonjour/GStreamer 啟動鐵律與未來版本更新 SOP 請參閱：[docs/BUILD_AND_RELEASE_SOP.md](./docs/BUILD_AND_RELEASE_SOP.md)。

---

## 📜 開源出處與授權聲明 (GPL-3.0)

本專案之無線投影核心完全採用並感謝以下開源專案（完整聲明請參閱 [NOTICE.md](./NOTICE.md)）：

- **[UxPlay](https://github.com/FDH2/UxPlay)**（AirPlay 螢幕鏡像接收原生核心，Copyright F. Duncanh & contributors）— 授權條款：**GPL-3.0-or-later**
- **RPiPlay**（原始開源 AirPlay 接收器架構，by Florian Draschbacher & contributors）

> Apple、AirPlay、iPad、iPhone 與 Bonjour 均為 Apple Inc. 之註冊商標；本專案為獨立教育用途之開源整合工具，與 Apple Inc. 無任何官方關聯或背書。
