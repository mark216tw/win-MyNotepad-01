# mynotepad v1.7.2 發行說明

## 本版變更

### 新增
- 新增使用者介面縮放功能（`75%`–`200%`，預設 `100%`），可即時等比例縮放選單、工具列（含圖示）、頁簽列、通知條、搜尋結果面板、狀態列、右鍵選單與所有對話框，並與編輯器文字縮放彼此獨立。
- 新增快捷鍵 `Ctrl+Shift++` / `Ctrl+Shift+-` / `Ctrl+Shift+0`、「檢視 → 介面縮放」子選單，以及「偏好設定 → 一般設定 → 介面縮放」選項。

### 修正
- 修正放大介面字體後，「偏好設定 → 一般設定」主題顏色下拉選單文字下方被截斷的問題。
- 修正重新啟動程式後介面縮放比例未記憶、被重設回 `100%` 的問題。

## 下載

| 檔案 | 架構 |
| --- | --- |
| `mynotepad-v1.7.2-win-x64.zip` | x64（Intel / AMD） |
| `mynotepad-v1.7.2-win-arm64.zip` | arm64（Windows on Arm） |

> 本版本為 **framework-dependent（非 Self-Contained）**，執行前請先安裝 **.NET 10 Desktop Runtime**（對應 x64 或 arm64）：<https://dotnet.microsoft.com/download/dotnet/10.0>
