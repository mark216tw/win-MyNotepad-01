# 開發過程紀錄

## 2026-12-24 - v1.7.4

### 目標
新增 `Alt+Q` 快捷鍵，功能與 `Ctrl+Tab` 相同（循環切換至下一個頁簽）。

### 變更
- `src/MyNotepad/UI/MainForm.cs`：於 `ProcessCmdKey` 中將 `Keys.Alt | Keys.Q` 導向與 `Keys.Control | Keys.Tab` 相同的循環切換頁簽邏輯。
- `docs/USAGE.md`、`CHANGELOG.md`、`RELEASE_NOTES.md`、`README.md`、`docs/DEV_LOG.md`：更新頁簽切換快捷鍵說明、版本資訊與版本紀錄。
- `Directory.Build.props`：版本遞增至 `1.7.4`。

### 問題與解法
- 無。

### 待辦
- 無。

## 2026-12-24 - v1.7.3

### 目標
修正從檔案總管右鍵開啟檔案時，已執行的 MyNotepad 視窗偶爾無法自動還原並置頂，僅在工作列閃爍的問題。

### 變更
- `src/MyNotepad/Services/SingleInstanceService.cs`：於第二個實例透過 Named Pipe 連線成功後，呼叫 `GetNamedPipeServerProcessId` 與 `AllowSetForegroundWindow` 將前景啟動權限移交給主實例（失敗時回退 `ASFW_ANY`）。
- `src/MyNotepad/UI/MainForm.cs`：新增 `BringWindowToForeground()`，改用 `ShowWindow(Handle, SW_RESTORE)` 還原最小化視窗（保留先前最大化狀態），搭配 `SetForegroundWindow`、`AttachThreadInput` 回退機制，並將焦點切至目前編輯器。
- `Directory.Build.props`、`docs/DEV_LOG.md`：版本遞增至 `1.7.3`。

### 問題與解法
- 檔案總管啟動的第二個實例送出檔案路徑後直接結束，未透過 `AllowSetForegroundWindow` 將前景權限交給主實例，導致 Windows 前景鎖定機制阻擋主視窗 `Activate()` 並改為工作列閃爍；另外原本最小化時強制設為 `FormWindowState.Normal` 也會失去先前最大化狀態 → 由第二個實例主動轉交前景權限，主實例以 `SW_RESTORE` + `SetForegroundWindow`（必要時 `AttachThreadInput`）置頂視窗。

### 待辦
- 無。

## 2026-12-21 - v1.7.2

### 目標
修正重啟程式後介面縮放比例（`UiScalePercent`）未記憶、被重設回 `100%` 的問題。

### 變更
- `src/MyNotepad/Services/BackupCoordinator.cs`：於 `CloneSettings` 補上 `UiScalePercent = source.UiScalePercent`。
- `tests/MyNotepad.Tests/BackupCoordinatorTests.cs`：驗證 `EnqueueSaveSettings` 會完整保存 `UiScalePercent`。
- `Directory.Build.props`、`docs/DEV_LOG.md`：版本遞增至 `1.7.2`。

### 問題與解法
- `BackupCoordinator.CloneSettings` 漏複製新增的 `UiScalePercent` 欄位，導致每次背景儲存 `settings.json` 時都寫回預設值 `100` → 補齊複製欄位並加入回歸測試。

### 待辦
- 無。

## 2026-12-21 - v1.7.1

### 目標
修正放大介面字體後，「偏好設定 → 一般設定」中主題顏色下拉選單文字下方被截斷的問題。

### 變更
- `src/MyNotepad/UI/PreferencesDialog.cs`：將 `themeColorRow` 由 `FlowLayoutPanel` 改為 `TableLayoutPanel`（`AutoSize = true`、`AutoSizeMode = AutoSizeMode.GrowAndShrink`），並將色票垂直置中對齊、間距隨縮放調整。
- `Directory.Build.props`、`docs/DEV_LOG.md`：版本遞增至 `1.7.1`。

### 問題與解法
- 實測確認真正原因為 `ComboBox` 在加入父控制項（繼承 `Font`）前尚未套用縮放後字型，導致 `ComboBox.Height` 維持預設字型高度（例如 150% 時僅 20px，而 `PreferredHeight` 為 33px），文字下方被直接裁切 → 在 `_displayModeCombo`、`_themeColorCombo`、`_uiScaleCombo` 建立時明確指定 `Font = Font`，使其立即更新為正確高度，並保留 `TableLayoutPanel`（`AutoSizeMode.GrowAndShrink`）以確保列高與色票對齊正確。

### 待辦
- 無。

## 2026-12-21 - v1.7.0

### 目標
新增獨立於編輯器文字縮放的使用者介面縮放功能（`75%`–`200%`，預設 `100%`），並持久化保存使用者設定。

### 變更
- `src/MyNotepad/Services/UiScaleService.cs`：新增介面縮放常數、範圍正規化、步進計算與字型／尺寸／Padding 縮放輔助工具。
- `src/MyNotepad/Models/AppSettings.cs`、`src/MyNotepad/Services/SessionService.cs`：新增 `UiScalePercent` 設定欄位並於載入／儲存時進行邊界正規化。
- `src/MyNotepad/UI/MainForm.cs`、`src/MyNotepad/UI/MainForm.Menus.cs`：於「檢視」選單新增「介面縮放」子選單（`Ctrl+Shift++` / `Ctrl+Shift+-` / `Ctrl+Shift+0` 與 `75%`–`200%` 預設級距），即時套用縮放至主選單、工具列（含向量圖示重繪）、狀態列欄寬、動態右鍵選單與已開啟的搜尋對話框。
- `src/MyNotepad/UI/CustomTabStrip.cs`、`src/MyNotepad/UI/ExternalChangeBar.cs`、`src/MyNotepad/UI/SearchResultsPanel.cs`：實作 `SetUiScale(int percent)` 支援自訂繪製與版面尺寸即時等比例縮放。
- `src/MyNotepad/UI/PreferencesDialog.cs`、`src/MyNotepad/UI/FindReplaceDialog.cs`、`src/MyNotepad/UI/GoToLineDialog.cs`、`src/MyNotepad/UI/QuickSwitcherDialog.cs`、`src/MyNotepad/UI/RenameTabDialog.cs`、`src/MyNotepad/UI/FavoriteFileLinkEditDialog.cs`：新增 `uiScalePercent` 支援，`PreferencesDialog`「一般設定」加入「介面縮放」下拉選單，`FindReplaceDialog` 支援即時 `ApplyUiScale`。
- `tests/MyNotepad.Tests/UiScaleServiceTests.cs`、`tests/MyNotepad.Tests/SessionServiceTests.cs`：新增縮放工具與設定正規化單元測試。
- `Directory.Build.props`、`CHANGELOG.md`、`RELEASE_NOTES.md`：版本更新至 `1.7.0`。

### 問題與解法
- 工具列圖示與自訂頁簽若僅縮放 `Font` 會導致截斷或模糊 → 透過 `UiScaleService` 同步縮放 `ToolStrip` 按鈕尺寸並重新以目標尺寸呼叫 `ToolbarIconFactory.Create` 繪製向量圖示；`CustomTabStrip` 改以縮放因子計算高度、寬度與圖示幾何。

### 待辦
- 尚未於高 DPI（150%/200%）實機螢幕進行視覺微調驗證。

## 2026-12-17 - v1.6.2

### 目標
允許編輯器捲動超過文件末行，使最後一行可捲動至視窗第一行、下方留白。

### 變更
- `src/MyNotepad/UI/ScintillaEditorFactory.cs`：於 `Create` 與 `ApplySettings` 設定 `EndAtLastLine = false`。
- `Directory.Build.props`、`README.md`、`CHANGELOG.md`、`RELEASE_NOTES.md`：版本更新至 `1.6.2`。

### 問題與解法
- Scintilla 預設 `EndAtLastLine = true`，最大垂直捲動位置停在最後一行位於視窗底部 → 明確設為 `false` 以開放末行下方留白捲動範圍。

### 待辦
- 無。

## 2026-12-16 - v1.6.1

### 目標
將「顯示模式」與「主題顏色」選項自「檢視」選單移除，改放入偏好設定檢視中統一管理。

### 變更
- `src/MyNotepad/UI/MainForm.Menus.cs`：移除「檢視」選單中的顯示模式與主題顏色子選單及 `UpdateThemeMenuChecks`；工具列快速切換按鈕保留。
- `src/MyNotepad/UI/MainForm.cs`：移除相關選單欄位，並於偏好設定確定後比對並套用顯示模式／主題顏色。
- `src/MyNotepad/UI/PreferencesDialog.cs`：「一般設定」新增顯示模式下拉選單與主題顏色下拉選單（附即時色票預覽）。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.6.1`。

### 問題與解法
- 無。

### 待辦
- 無。

## 2026-12-14 - v1.6.0

### 目標
執行全方位的日常編輯體感、搜尋效能與操作細節優化：導入 Smart Highlighting、SavePoint 精準未儲存追蹤、主題化中文右鍵選單、行註解與多游標選詞、原生搜尋零配置與歷史紀錄、非阻塞外部變更通知條與 Tail 監控模式，以及多項 Quick Wins。

### 變更
- `src/MyNotepad/UI/ScintillaEditorFactory.cs`：新增 `SmartHighlightIndicatorIndex`、`UpdateSmartHighlight`、`SelectNextOccurrence`、`SelectAllOccurrences`，停用原生英文右鍵選單並清除 `Ctrl+/`、`Alt+J`、`Ctrl+Shift+L` 控制字元快捷鍵。
- `src/MyNotepad/Services/LanguageService.cs`、`src/MyNotepad/Services/TextTransformService.cs`：新增 `GetLineCommentPrefix` 與保留縮排／換行的 `ToggleLineComments`。
- `src/MyNotepad/UI/SearchCoordinator.cs`、`src/MyNotepad/UI/FindReplaceDialog.cs`、`src/MyNotepad/UI/SearchResultsPanel.cs`：`Normal`/`Extended` 改用 Scintilla 原生 `SearchInTarget` 並附帶第 X/N 筆統計；修正 Regex 單筆取代錨點／lookbehind；重寫 `FindReplaceDialog` 為 `TableLayoutPanel` + `ComboBox` 歷史紀錄 + 僅在選取範圍內取代；搜尋結果面板支援右鍵複製與拖曳高度 `Splitter`。
- `src/MyNotepad/UI/ExternalChangeBar.cs`、`src/MyNotepad/Models/TabDocument.cs`、`src/MyNotepad/Models/AppSettings.cs`、`src/MyNotepad/Services/SessionService.cs`：新增非阻塞外部變更通知條、Tail 監控狀態與搜尋／取代歷史持久化。
- `src/MyNotepad/UI/MainForm.cs`、`src/MyNotepad/UI/MainForm.Menus.cs`：整合上述所有功能、SavePoint 追蹤、主題中文編輯器右鍵選單、`Ctrl+1~9` 切頁、狀態列選單核取狀態、修正「關於」版本讀取與 `ChooseFontDialog` 字型釋放。
- `tests/MyNotepad.Tests/`：新增行註解切換、語言註解前綴與搜尋歷史持久化單元測試。
- `Directory.Build.props`、`README.md`、`CHANGELOG.md`：版本更新至 `1.6.0`。

### 問題與解法
- `FindReplaceDialog` 原先以固定座標配置，且在 `ApplyTheme` 內於 Handle 建立前重複掛載 `HandleCreated` → 改為 `TableLayoutPanel` 響應式版面並在建構式單次訂閱 `HandleCreated`。

### 待辦
- 無。

## 2026-12-14 - v1.5.1

### 目標
修正「偏好設定 → 一般設定」中「大檔案精簡模式門檻 (MB)」標題文字與數值輸入欄位重疊的問題。

### 變更
- `src/MyNotepad/UI/PreferencesDialog.cs`：將 `_generalPage` 的固定座標配置改為雙欄 `TableLayoutPanel`（左側標籤欄 `SizeType.AutoSize`、右側輸入欄 `SizeType.Percent`），並於容器啟用 `AutoScroll` 與自動換行提示文字。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.5.1`。

### 問題與解法
- 原本 `_tabWidthInput` 與 `_largeFileThresholdInput` 寫死 `Location = new Point(200, ...)`，中文字型或高 DPI 縮放時「大檔案精簡模式門檻 (MB)：」寬度超過 200px 導致與輸入框重疊 → 改用 `TableLayoutPanel` 依最寬標籤自動撐開欄寬，徹底避免重疊。

### 待辦
- 無。

## 2026-12-14 - v1.5.0

### 目標
全面執行底層技術與架構優化：消除搜尋／標記／選取的高配置與 $O(N \times M)$ 瓶頸、將自動備份移出 UI 執行緒、導入 JSON Source Generation 與 SIMD UTF-8 驗證、拆解 `MainForm`、修正 GDI/HWND 資源釋放與新增崩潰日誌／損毀保護。

### 變更
- `src/MyNotepad/Services/AppJsonContext.cs`、`src/MyNotepad/Services/SessionService.cs`、`src/MyNotepad/Services/SingleInstanceService.cs`：導入 `System.Text.Json` Source Generation，並於設定／會話反序列化失敗時保留 `.corrupted.<timestamp>` 複本；Named Pipe 加上 `PipeOptions.CurrentUserOnly`。
- `src/MyNotepad/Services/EncodingService.cs`：改用 `System.Text.Unicode.Utf8.IsValid`、快取常用 `Encoding` 實例，並改用 `StreamWriter` 串流寫檔降低大檔記憶體峰值。
- `src/MyNotepad/Services/SearchEngine.cs`、`src/MyNotepad/UI/SearchCoordinator.cs`：`FindPrevious` 改用 `RegexOptions.RightToLeft`；新增線性時間 `MapMatchesToUtf8ByteRanges`；改用 Scintilla 原生 `SCI_COUNTCODEUNITS`（2715）免配置換算 UTF-16 字元數。
- `src/MyNotepad/Services/BackupCoordinator.cs`：以單一消費者 `Channel<WorkItem>` 將備份／會話／設定寫入序列化至背景執行緒，關閉時 `FlushAndComplete()`。
- `src/MyNotepad/Services/DocumentWorkspace.cs`、`src/MyNotepad/UI/MainForm.cs`、`src/MyNotepad/UI/MainForm.Menus.cs`：抽出頁簽工作區管理（含未修改背景頁簽 LRU 編輯器回收）、搜尋協調者與選單／工具列 partial 檔；修正動態 `ContextMenuStrip` 釋放、行號位數快取與狀態列高頻更新。
- `src/MyNotepad/Services/AppPaths.cs`、`src/MyNotepad/Services/AppLogger.cs`、`src/MyNotepad/Services/FileWatcherService.cs`、`src/MyNotepad/Program.cs`：新增 `logs/app.log` 輪替日誌、全域例外攔截與緊急備份，並修正 `FileWatcherService` 追蹤集合無界成長。
- `tests/MyNotepad.Tests/DocumentWorkspaceTests.cs`、`tests/MyNotepad.Tests/BackupCoordinatorTests.cs`、`tests/MyNotepad.Tests/SearchEngineTests.cs`：新增單元測試，全數 67 項測試通過。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.5.0`。

### 問題與解法
- `Scintilla5.NET` 未直接封裝 `CountCharacters` 方法 → 於 `ScintillaEditorFactory.CountUtf16CodeUnits` 改以 `DirectMessage(2715, ...)`（`SCI_COUNTCODEUNITS`）精準且零配置取得與 .NET `string` 一致的 UTF-16 code unit 數量。
- 啟動時發生 `InvalidOperationException`（建立控制項後不可呼叫 `Application.SetUnhandledExceptionMode`）→ 將 `SetUnhandledExceptionMode` 移至 `new MainForm(...)` 之前呼叫。

### 待辦
- 無。

## 2026-12-14 - v1.4.0

### 目標
全面強化介面操作體驗與日常編輯效率：實作頁簽釘選與暫存重新命名、頁簽列 Tooltip 與總覽清單、`Ctrl+P` 快速切換、最近開啟的檔案、工具列常用連結下拉鈕、狀態列互動與中文字數統計、Windows 11 預設字型升級、純文字行處理／JSON & XML 格式化及 `Ctrl+點擊` 開啟網址。

### 變更
- `src/MyNotepad/Models/TabDocument.cs`、`src/MyNotepad/Models/SessionState.cs`、`src/MyNotepad/Models/AppSettings.cs`、`src/MyNotepad/Services/SessionService.cs`：新增頁簽 `IsPinned` 持久化、`RecentFiles` 紀錄與正規化，以及 Windows 11 預設等寬字型偵測（`Cascadia Mono` → `Consolas` → `Courier New`）。
- `src/MyNotepad/Services/TextTransformService.cs`：新增行排序、去重、去空白行、去行尾空白、JSON／XML 格式化與壓縮（保留中文字元不轉義），以及網址範圍解析。
- `src/MyNotepad/UI/CustomTabStrip.cs`：新增釘選圖示與防誤關保護、懸停完整路徑 Tooltip、右側頁簽總覽下拉鈕（`v`）、雙擊暫存頁簽重新命名與雙擊空白新增頁簽。
- `src/MyNotepad/UI/RenameTabDialog.cs`、`src/MyNotepad/UI/QuickSwitcherDialog.cs`、`src/MyNotepad/UI/ToolbarIconFactory.cs`：新增暫存頁簽重新命名對話框、`Ctrl+P` 快速切換面板與工具列常用檔案星形圖示。
- `src/MyNotepad/UI/MainForm.cs`：整合上述所有選單／工具列／狀態列互動與 `Ctrl+點擊` 開啟網址。
- `tests/MyNotepad.Tests/TextTransformServiceTests.cs`、`tests/MyNotepad.Tests/SessionServiceTests.cs`、`tests/MyNotepad.Tests/LanguageAndThemeTests.cs`：新增單元測試並通過全數 59 項測試。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.4.0`。

### 問題與解法
- `QuickSwitcherDialog` 初版引用不存在的 `ThemePalette.StatusBarBack` → 改為 `_palette.SurfaceBack`。
- 網址擷取正則式原本未排除中文字與全形標點，導致緊鄰的中文被併入網址 → 排除 CJK 與全形標點字元區段並以單元測試驗證。

### 待辦
- 無。

## 2026-12-14 - v1.3.2

### 目標
修正主選單 OEM 快捷鍵顯示文字，避免直接顯示 WinForms `Keys` 列舉名稱（如 `Ctrl+Oemcomma`）。

### 變更
- `src/MyNotepad/UI/MainForm.cs`：`CreateMenuItem` 新增選用參數 `shortcutDisplayString`，將「偏好設定」顯示為 `Ctrl+,`，並同步將「放大／縮小」顯示為 `Ctrl++`、`Ctrl+-`。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.3.2`。

### 問題與解法
- 無。

### 待辦
- 無。

## 2026-12-14 - v1.3.1

### 目標
將應用程式名稱統一改為 `MyNotepad`，並重繪 AP 圖示為無底色、筆記本置中、鉛筆完全位於筆記本之內不突出。

### 變更
- `src/MyNotepad/UI/MainForm.cs`、`src/MyNotepad/UI/PreferencesDialog.cs`、`src/MyNotepad/UI/FavoriteFileLinkEditDialog.cs`、`src/MyNotepad/Services/ExplorerContextMenuService.cs`、`src/MyNotepad/MyNotepad.csproj`：將視窗標題、對話框標題、「關於」視窗、檔案總管右鍵選單文字（「以 MyNotepad 開啟」）與組件中繼資料（`Product`、`AssemblyTitle`）全面更新為 `MyNotepad`（維持 `AssemblyName` 與既有資料目錄相容）。
- `src/MyNotepad/Assets/mynotepad.ico`：重繪 16～256px 多解析度圖示，移除藍色底色改為透明背景、將筆記本置中並略微加寬、加入由下往上的淺藍漸層底色與深藍灰外框以兼顧深淺色背景，並將鉛筆完全置於筆記本範圍內不超出邊界。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.3.1`。

### 問題與解法
- 無。

### 待辦
- 若先前已註冊檔案總管右鍵選單，於「設定」重新勾選一次即可將右鍵選單名稱更新為「以 MyNotepad 開啟」。

## 2026-12-14 - v1.3.0

### 目標
支援 Windows 檔案總管滑鼠右鍵選單（「以 mynotepad 開啟」），使用者可免管理員權限一鍵註冊或移除。

### 變更
- `src/MyNotepad/Services/ExplorerContextMenuService.cs`：新增 `ExplorerContextMenuService`，透過目前使用者登錄檔（`HKCU\Software\Classes\*\shell\MyNotepad`）註冊／移除右鍵選單（含應用程式圖示與多檔選取 `MultiSelectModel=Player`），並呼叫 `SHChangeNotify` 即時通知檔案總管。
- `src/MyNotepad/UI/MainForm.cs`：於「設定(&T)」選單新增可勾選的「加入檔案總管右鍵選單」項目，開啟選單時即時反映目前執行檔註冊狀態並支援一鍵切換。
- `src/MyNotepad/UI/PreferencesDialog.cs`：於「一般設定」分頁新增「系統整合」區塊，可勾選啟用／停用檔案總管右鍵選單，若偵測到指向舊路徑亦會提示更新。
- `tests/MyNotepad.Tests/ExplorerContextMenuServiceTests.cs`：新增指令與圖示格式、路徑解析與隔離登錄檔機碼註冊／移除單元測試。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.3.0`。

### 問題與解法
- Windows 11 未封裝桌面應用的經典 `HKCU\Software\Classes\*\shell` 右鍵項目會顯示在「顯示更多選項」（或 `Shift+右鍵`）→ 於設定畫面與啟用提示明確說明，避免使用者找不到位置。

### 待辦
- 無。

## 2026-12-14 - v1.2.0

### 目標
於系統選單新增「設定」→「偏好設定」，並提供「常用檔案連結設定」與快速開啟入口。

### 變更
- `src/MyNotepad/Models/FavoriteFileLink.cs`、`src/MyNotepad/Models/AppSettings.cs`：新增 `FavoriteFileLink` 模型與 `AppSettings.FavoriteFileLinks` 設定欄位。
- `src/MyNotepad/Services/SessionService.cs`：新增 `SanitizeFavoriteFileLinks`，於載入／儲存 `settings.json` 時自動正規化空白與去除重複路徑，並相容舊版設定檔。
- `src/MyNotepad/UI/PreferencesDialog.cs`、`src/MyNotepad/UI/FavoriteFileLinkEditDialog.cs`：新增支援深淺色與 10 色主題的「偏好設定」視窗（含「常用檔案連結」與「一般設定」分頁），支援多檔瀏覽新增、手動新增、編輯名稱／路徑、上移／下移排序與移除。
- `src/MyNotepad/UI/MainForm.cs`：主選單新增「設定(&T)」→「偏好設定(&P)...」（快捷鍵 `Ctrl+,`）；於「檔案(&F)」選單新增「常用檔案連結」子選單，支援快速開啟已設定檔案、一鍵將目前開啟檔案加入常用連結，以及直接開啟管理視窗。
- `tests/MyNotepad.Tests/SessionServiceTests.cs`：新增常用檔案連結存取、去重正規化與舊設定檔相容性單元測試。
- `Directory.Build.props`、`CHANGELOG.md`：版本遞增至 `1.2.0`。

### 問題與解法
- 無。

### 待辦
- 無。

## 2026-12-10 - v1.1.1（文件與首次發佈）

### 目標
補齊繁體中文專案文件，採用 MIT License，建立 GitHub 公開儲存庫，並發佈 x64／arm64 非 Self-Contained 壓縮檔。

### 變更
- 新增 `LICENSE`（MIT，Copyright (c) 2026 mark216tw）。
- 重寫 `README.md`：功能、下載、系統需求、快速上手、文件導覽與建置說明。
- 新增 `docs/USAGE.md`、`docs/ARCHITECTURE.md`、`docs/DESIGN.md`、`docs/BUILD.md`、`docs/FAQ.md`。
- 更新 `CHANGELOG.md`（補上 v1.1.1）與 `RELEASE_NOTES.md`（v1.1.1 發行說明）。
- 以 `dotnet publish -c Release -r win-x64|win-arm64 --self-contained false` 產生兩個 zip。
- 建立 GitHub 公開儲存庫 `mark216tw/mynotepad` 並推送。

### 問題與解法
- 非 Self-Contained 需確認 Scintilla5.NET 原生 DLL 是否涵蓋 arm64 → 檢查 NuGet 套件含 `runtimes/win-arm64/native/Scintilla.dll`、`Lexilla.dll`，可正常發佈。
- 發佈指令不可使用 `PublishSingleFile`，否則 Scintilla/Lexilla 原生 DLL 無法正確載入 → 保持一般資料夾輸出再壓縮。

### 待辦
- 於乾淨的 Windows 11 x64 與 arm64 機器實際啟動驗證。

## 2026-12-10 - v1.1.1

### 目標
修正四項使用體驗與視覺問題：重繪 AP 圖示（鉛筆右上左下、筆尖朝內、移除上方藍色列、增加底色）、記住 Ctrl+滑鼠滾輪調整的字型大小、修正搜尋視窗勾選框左側被截斷、修正工具列「自動換行」啟用後滑鼠移入變黑難以辨識。

### 變更
- `src/MyNotepad/Assets/mynotepad.ico`：重繪 16～256px 多解析度圖示，加入藍色漸層圓角方塊底色、移除原記事本上方藍色列，並將鉛筆改為右上左下方向、筆尖朝內指向文字區。
- `src/MyNotepad/Models/AppSettings.cs`、`src/MyNotepad/UI/ScintillaEditorFactory.cs`、`src/MyNotepad/UI/MainForm.cs`：新增 `EditorZoom` 設定欄位，監聽 `ZoomChanged` 同步所有頁簽縮放與行號欄寬度並防抖寫入設定檔，重開自動還原。
- `src/MyNotepad/UI/FindReplaceDialog.cs`：將「區分大小寫」、「全字拼寫須符合」、「循環搜尋」三個 `CheckBox` 改放於 `FlowLayoutPanel` 自動排版，避免高 DPI 與中文字型下彼此重疊截斷左側勾選框。
- `src/MyNotepad/Services/ThemeService.cs`：於 `ThemedToolStripRenderer` 自繪 `OnRenderButtonBackground`（圓角半透明主題色底＋邊框）並補齊 `ThemedColorTable` 缺少的 `Middle`／`ButtonCheckedHighlight` 色彩，修正啟用中工具列按鈕 hover 變黑問題。
- `tests/MyNotepad.Tests/SessionServiceTests.cs`：新增 `EditorZoom` 設定存取單元測試。

### 問題與解法
- 工具列 `ToolStripButton` 勾選後 hover 變黑：`ThemedColorTable` 未覆寫 `ButtonCheckedHighlight` 與 `Button*GradientMiddle`，導致 WinForms `ToolStripProfessionalRenderer` 在 `Checked && Selected` 時回退到深色系統預設漸層 → 改為在 `ThemedToolStripRenderer` 覆寫 `OnRenderButtonBackground` 統一依目前主題色與 `SurfaceBack` 混色繪製。
- 搜尋視窗勾選框左側被截掉：三個 `CheckBox` 原採固定 `X` 座標（14 / 122 / 262），中文字型實際寬度超出間距後由前一個控制項不透明背景覆蓋後一個控制項左側 → 改用 `FlowLayoutPanel` 動態排列。

### 待辦
- 無。

## 2026-12-10 - v1.1.0

### 目標
改善介面細節與客製化體驗：縮小頁簽最大寬度、工具列改為純向量圖示、強化副檔名自動語法偵測、預設字型改為 Courier New、重繪高辨識度 AP 圖示、將主題拆分為「顯示模式」（預設跟隨系統）與 10 種「主題顏色」，並修正搜尋視窗按鈕文字下方截斷問題。

### 變更
- `src/MyNotepad/UI/CustomTabStrip.cs`：縮小 `MaxTabWidth`（210 → 148）與 `MinTabWidth`（96 → 84），並修正 `+` 字型資源釋放。
- `src/MyNotepad/UI/ToolbarIconFactory.cs`：新增 GDI+ 向量繪製工具列圖示與主題顏色色票圖示，跟隨目前顯示模式與主題色即時重繪。
- `src/MyNotepad/Services/LanguageService.cs`：擴充至 19 種語法（新增 Java/Kotlin、Go、Rust、PHP、Shell/Bash 與常見 dotfile/副檔名偵測）。
- `src/MyNotepad/Models/AppSettings.cs`：預設字型改為 `Courier New`，設定拆分為 `DisplayMode`（預設 `System`）與 `ThemeColor`（預設 `classic-blue`）。
- `src/MyNotepad/Services/ThemeService.cs`：新增 10 種主題顏色（經典藍、黃色護眼、森林綠、暮色紫、中性灰、珊瑚紅、海洋青、日落橘、櫻花粉、靛藍夜），均獨立支援淺色與深色模式。
- `src/MyNotepad/UI/MainForm.cs`：工具列全改圖示、檢視選單改為「顯示模式」與「主題顏色」、監聽 `SystemEvents.UserPreferenceChanged` 即時同步系統模式、另存/改副檔名時自動重偵測語法、語法選單新增自動偵測與勾選同步。
- `src/MyNotepad/UI/FindReplaceDialog.cs`、`GoToLineDialog.cs`：按鈕高度增至 30px 並調整間距，避免高 DPI 與中文字型下方截斷。
- `src/MyNotepad/UI/SearchResultsPanel.cs`：結果清單字型改為 `Courier New`。
- `src/MyNotepad/Assets/mynotepad.ico`：重繪多解析度（16～256px）高對比記事本＋鉛筆圖示。
- `tests/MyNotepad.Tests/LanguageAndThemeTests.cs`：新增副檔名語法偵測、10 色主題與預設設定單元測試。

### 問題與解法
- 搜尋視窗按鈕原高度 25px 在 Windows 11 高 DPI 與中文微軟正黑體下會截斷文字底部 → 調整為 30px、加寬右側欄並統一設定 `TextAlign = MiddleCenter`。

### 待辦
- 若舊版已產生 `%AppData%\mynotepad\settings.json`，原本儲存的 `fontFamily` 仍會保留使用者先前設定，新安裝或重設設定檔將套用預設 `Courier New`。

## 2026-12-09 - v1.0.0

### 目標
從零建立 `mynotepad` Windows 輕量純文字編輯器，實現頁簽自動暫存、關閉 AP 不詢問儲存、重開自動還原上次頁簽，並提供類似 Notepad++ 的核心編輯體驗。

### 變更
- 專案骨架：`MyNotepad.sln`、`Directory.Build.props`、`Directory.Packages.props`、`src/MyNotepad/MyNotepad.csproj`、`tests/MyNotepad.Tests/MyNotepad.Tests.csproj`
- 核心模型與服務：`TabDocument`、`SessionState`、`AppSettings`、`AppPaths`、`EncodingService`、`SessionService`、`SearchEngine`、`SingleInstanceService`、`FileWatcherService`、`LanguageService`、`ThemeService`
- UI 與編輯器：`CustomTabStrip`、`ScintillaEditorFactory`、`MainForm`、`FindReplaceDialog`、`SearchResultsPanel`、`GoToLineDialog`、`Program.cs`、`Assets/mynotepad.ico`
- 單元測試：`AppPathsTests`、`EncodingServiceTests`、`SessionServiceTests`、`SearchEngineTests`、`SingleInstanceServiceTests`

### 問題與解法
- `NU1510` 警告（因 `TreatWarningsAsErrors` 視為錯誤）：.NET 10 已內建 `System.Text.Encoding.CodePages` → 從 `Directory.Packages.props` 與 `MyNotepad.csproj` 移除顯式套件參照。
- `NETSDK1135` 錯誤：`TargetPlatformMinVersion`（`10.0.22000.0`）高於 `TargetPlatformVersion`（`10.0.19041.0`）→ 將 `Directory.Build.props` 的 `TargetFramework` 調整為 `net10.0-windows10.0.22000.0`。
- `Scintilla5.NET` 7.1.1 過時 API 警告（`CS0618`）與 WinForms `WFO1000` → 改用 `SelectionBackColor`、`WhitespaceTextColor`、含 alpha 的 `CaretLineBackColor`，並為 `CustomTabStrip.SelectedIndex` 加上 `DesignerSerializationVisibility.Hidden`。

### 待辦
- 若需獨立單檔發佈（Release），可依使用者需求再執行 `dotnet publish`。
