# mynotepad

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Platform](https://img.shields.io/badge/Windows-11%20x64%20%7C%20arm64-0078D4.svg)](https://www.microsoft.com/windows/windows-11)

`mynotepad` 是一款輕薄、啟動迅速的 Windows 純文字編輯器。以 **.NET 10 + WinForms + Scintilla5.NET** 建置，主打「**開了就寫、關了不問、再開都在**」的編輯體驗。

> 目前版本：**v1.7.4**　·　平台：Windows 11（build 22000 以上）　·　架構：x64 / arm64

---

## 核心特色

- **無提示退出與完整還原**：關閉程式不詢問是否儲存；內容以 1.5 秒防抖（debounce）自動暫存，採原子寫入避免檔案損毀。下次啟動自動還原所有頁簽、內容、游標與捲動位置。
- **背景頁簽延遲載入**：還原大量頁簽時，僅為目前作用中的頁簽建立 Scintilla 編輯器，維持快速冷啟動。
- **單一頁簽安全關閉與復原**：手動關閉未存檔的單一頁簽（`×` / `Ctrl+W` / 中鍵）才會提示確認；`Ctrl+Shift+T` 可復原最近關閉的 20 個頁簽（含未存檔內容）。
- **語法高亮與進階編輯**：內建 19 種語法高亮、括號配對、程式碼摺疊、多游標（`Ctrl+Click`）、欄編輯（`Alt+Drag`）、書籤（`Ctrl+F2` / `F2`）、20 MB 大檔模式。
- **尋找與取代**：一般、延伸（`\n \r \t`）、Regex 三種模式，支援標記全部、單頁與跨頁簽搜尋結果面板。
- **完整編碼與換行支援**：UTF-8、UTF-8 BOM、UTF-16 LE/BE、Big5、GBK、Shift-JIS、Windows-1252，以及 CRLF / LF / CR 轉換。
- **顯示模式與主題顏色**：跟隨系統／淺色／深色三種顯示模式，搭配 10 種主題顏色，皆支援深淺模式即時切換與 Windows 11 原生深色標題列。
- **單一實例與 CLI**：第二次啟動會將檔案轉交既有視窗；支援 `mynotepad.exe <檔案> -n<行號>` 直接開啟並跳至指定行。
- **Portable 免安裝模式**：在執行檔旁放置 `portable.flag` 或建立 `data/` 資料夾，設定與暫存檔即集中於 `.\data\`。

---

## 下載與安裝

請至 [Releases](https://github.com/mark216tw/mynotepad/releases) 下載對應架構的壓縮檔：

| 檔案 | 架構 | 適用對象 |
| --- | --- | --- |
| `mynotepad-v1.7.4-win-x64.zip` | x64 | 多數 Intel / AMD Windows 11 電腦 |
| `mynotepad-v1.7.4-win-arm64.zip` | arm64 | Snapdragon X 等 Windows on Arm 裝置 |

本專案**不提供安裝程式**，下載後解壓縮即可執行。發佈檔為 **framework-dependent（非 Self-Contained）**，執行前請先安裝：

- [.NET 10 Desktop Runtime（x64）](https://dotnet.microsoft.com/download/dotnet/10.0) 或
- [.NET 10 Desktop Runtime（arm64）](https://dotnet.microsoft.com/download/dotnet/10.0)

執行步驟：

1. 解壓縮到任意資料夾（例如 `C:\Tools\mynotepad`）。
2. 安裝相符架構的 .NET 10 Desktop Runtime。
3. 執行 `mynotepad.exe`。

> 若要改為免安裝的綠色模式，請在 `mynotepad.exe` 同目錄建立空檔案 `portable.flag`（或建立 `data` 資料夾）後再啟動。

---

## 快速上手

| 操作 | 快速鍵 |
| --- | --- |
| 新增頁簽 | `Ctrl+N` |
| 開啟檔案 | `Ctrl+O` |
| 儲存 / 另存新檔 | `Ctrl+S` / `Ctrl+Shift+S` |
| 關閉頁簽 | `Ctrl+W` |
| 復原剛關閉的頁簽 | `Ctrl+Shift+T` |
| 尋找 / 取代 | `Ctrl+F` / `Ctrl+H` |
| 跳至行號 | `Ctrl+G` |
| 切換書籤 / 下一個書籤 | `Ctrl+F2` / `F2` |
| 縮放字型 | `Ctrl+滾輪`、`Ctrl++` / `Ctrl+-` |
| 切換頁簽 | `Ctrl+Tab` / `Alt+Q` / `Ctrl+Shift+Tab` |

完整說明請參閱 **[使用指南](docs/USAGE.md)**。

---

## 文件

| 文件 | 說明 |
| --- | --- |
| [使用指南](docs/USAGE.md) | 安裝、操作、快速鍵、設定與疑難排解 |
| [系統架構與技術文件](docs/ARCHITECTURE.md) | 技術棧、專案結構、服務與資料流 |
| [系統設計文件](docs/DESIGN.md) | 設計目標、關鍵決策、資料模型與狀態流程 |
| [建置與發佈](docs/BUILD.md) | 開發環境、建置、測試與發佈步驟 |
| [常見問題](docs/FAQ.md) | 資料位置、版本需求、還原與移機 |
| [CHANGELOG](CHANGELOG.md) | 版本變更紀錄 |
| [開發紀錄](docs/DEV_LOG.md) | 開發過程與問題解法 |

---

## 開發與建置

需求：**Windows 11（build 22000+）**、**.NET 10 SDK**。

```powershell
# 還原與建置（Debug）
dotnet build MyNotepad.sln

# 執行應用程式
dotnet run --project src/MyNotepad/MyNotepad.csproj

# 執行單元測試
dotnet test MyNotepad.sln
```

發佈（framework-dependent，非 Self-Contained）：

```powershell
dotnet publish src/MyNotepad/MyNotepad.csproj -c Release -r win-x64 --self-contained false -o publish/win-x64
dotnet publish src/MyNotepad/MyNotepad.csproj -c Release -r win-arm64 --self-contained false -o publish/win-arm64
```

詳細流程請參閱 **[建置與發佈](docs/BUILD.md)**。

---

## 專案結構

```
src/MyNotepad/         應用程式（WinForms）
  Models/              資料模型
  Services/            會話、編碼、搜尋、主題、單一實例等服務
  UI/                  主視窗、頁簽列、對話框與編輯器工廠
  Assets/              應用程式圖示
tests/MyNotepad.Tests/ 單元測試（xUnit）
docs/                  使用、架構、設計與開發文件
```

---

## 授權

本專案採用 [MIT License](LICENSE)，Copyright (c) 2026 mark216tw。

## 第三方元件

- [Scintilla5.NET](https://github.com/desjarlais/Scintilla.NET) 7.1.1（MIT）— 編輯器控制項與 Scintilla / Lexilla 原生元件。
- [xUnit](https://xunit.net/)（Apache-2.0）— 單元測試框架。

Windows 為 Microsoft Corporation 的註冊商標；本專案與 Microsoft 無任何隸屬關係。
