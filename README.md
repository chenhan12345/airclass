# AirPlay 上課投影整合包 (AirClass)

由 **大墩國中 Hank 老師** 整合製作之教室無線投影與教學輔助整合包，提供 **自動化環境部署腳本**、**課堂輔助浮動工具列** 與 **GitHub Actions 免安裝包自動建置**。

🌐 **專案說明頁**：https://chenhan12345.github.io/airclass/  
📦 **直接下載整合包**：[AirClass-Classroom-Pack.zip](https://github.com/chenhan12345/airclass/releases/latest/download/AirClass-Classroom-Pack.zip)（或至 [GitHub Releases](https://github.com/chenhan12345/airclass/releases/latest) 展開 **Assets** 點選 **`AirClass-Classroom-Pack.zip`**，勿下載 `Source code`）

---

## ✨ 功能特色

1. **一鍵自動化環境部署 (`scripts/setup-airplay-env.ps1`)**
   - 自動設定 Windows 防火牆放行 AirPlay 與 mDNS（UDP 5353、TCP/UDP 7000–7100）
   - 自動檢查本機 `Bonjour Service` 狀態並提供導引
2. **現代化 WPF 課堂浮動工具列 (`tools/classroom-toolbar.ps1`)**
   - 置頂可拖曳膠囊列：一鍵 **⛶ 全螢幕**（`F11` / `Esc` 自由切換純投影與管理介面）、快速開啟課堂白板、可調時間倒數計時器（含大字置頂鐘）、不重複課堂隨機抽籤，以及 3 款質感休息／暫停遮罩（星空藍／森林綠／暖琥珀，含即時時鐘與自訂標語）
3. **GitHub Actions 自動打包 (`.github/workflows/build-classroom-pack.yml`)**
   - 自動整合核心執行環境並將 `NOTICE.md` 納入 `staging\core\`，確保釋出之免安裝包符合 GPL-3.0 授權規範

---

## 🚀 快速使用

1. 點選上方連結直接下載（或前往 [Releases](https://github.com/chenhan12345/airclass/releases/latest) 展開下方 **Assets** 欄位，下載 **`AirClass-Classroom-Pack.zip`**）並解壓縮。
2. 執行 **`01_第一次使用請先執行_環境設定.bat`**（會自動請求系統管理員權限，完成防火牆放行與 Bonjour 環境檢查）。
3. 點兩下 **`02_啟動投影開始上課.bat`**，即會直接開啟 `core\` 內的 UxPlay Studio 投影主視窗與課堂浮動工具列，iPad 點選「螢幕鏡像輸出」即可連線投影；按工具列 **⛶ 全螢幕**（或 `F11`）可進入純投影大畫面，按 `Esc` 隨時退回管理介面。

### ⚙️ 修改投影裝置名稱與開啟 PIN 碼（防誤連）
1. 點 UxPlay Studio 左側 **Settings** → 修改 **Receiver（裝置名稱）**（例如改成 `203教室` 或 `Hank老師`）。
2. 儲存後按右上角 **Stop receiver** 再重新啟動接收器；若 iPad 正連線中請先點「停止鏡像輸出」，等約 5 秒重開控制中心即可看到新名稱。
3. **建議**：順便在 **Settings** 勾選開啟 **4 位數 PIN 碼**（`Require a four-digit AirPlay PIN`），避免隔壁班誤連！

---

## 📜 開源出處與授權聲明 (GPL-3.0)

本專案之無線投影核心完全採用並感謝以下開源專案（完整聲明請參閱 [NOTICE.md](./NOTICE.md)）：

- **[UxPlay](https://github.com/FDH2/UxPlay)**（AirPlay 螢幕鏡像接收核心，Copyright F. Duncanh & contributors）— 授權條款：**GPL-3.0-or-later**
- **[UxPlay Studio](https://github.com/inspirezuza/uxplay-studio)**（Windows 單一視窗介面與免安裝封裝核心）— 授權條款：**GPL-3.0**
- **[uxplay-windows](https://github.com/leapbtw/uxplay-windows)**（Windows 平台移植與打包貢獻，by leapbtw & contributors）
- **RPiPlay**（原始開源 AirPlay 接收器架構，by Florian Draschbacher & contributors）

> Apple、AirPlay、iPad、iPhone 與 Bonjour 均為 Apple Inc. 之註冊商標；本專案為獨立教育用途之開源整合工具，與 Apple Inc. 無任何官方關聯或背書。
