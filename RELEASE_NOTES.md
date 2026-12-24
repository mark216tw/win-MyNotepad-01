# mynotepad v1.7.4 發行說明

## 本版變更

### 新增
- 新增 `Alt+Q` 快捷鍵，功能與 `Ctrl+Tab` 相同（循環切換至下一個頁簽）。

### 修正
- 修正從檔案總管右鍵開啟檔案時，已執行的 MyNotepad 視窗偶爾無法自動還原並置頂、僅在工作列閃爍的問題；第二個實例現在會把前景啟動權限移交給主實例，主視窗以 `SW_RESTORE` 還原並保留先前最大化狀態。

## 下載

| 檔案 | 架構 |
| --- | --- |
| `mynotepad-v1.7.4-win-x64.zip` | x64（Intel / AMD） |
| `mynotepad-v1.7.4-win-arm64.zip` | arm64（Windows on Arm） |

> 本版本為 **framework-dependent（非 Self-Contained）**，執行前請先安裝 **.NET 10 Desktop Runtime**（對應 x64 或 arm64）：<https://dotnet.microsoft.com/download/dotnet/10.0>
