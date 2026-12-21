using System.Diagnostics;
using MyNotepad.Models;
using MyNotepad.Services;
using ScintillaNET;

namespace MyNotepad.UI;

public sealed partial class MainForm
{
    private void RebuildFavoriteLinksMenu()
    {
        PopulateFavoriteLinksItems(_favoriteLinksMenuItem.DropDownItems);
    }

    private void PopulateFavoriteLinksItems(ToolStripItemCollection items)
    {
        items.Clear();

        var links = _settings.FavoriteFileLinks;
        if (links.Count == 0)
        {
            items.Add(new ToolStripMenuItem("（尚未設定常用檔案）") { Enabled = false });
        }
        else
        {
            foreach (var link in links)
            {
                var targetPath = link.FilePath;
                var displayText = link.GetDisplayName().Replace("&", "&&");
                var item = new ToolStripMenuItem(displayText, null, (_, _) => OpenFileInTab(targetPath))
                {
                    ToolTipText = targetPath
                };
                items.Add(item);
            }
        }

        items.Add(new ToolStripSeparator());

        var activePath = ActiveTab?.FilePath;
        var canAddActive = !string.IsNullOrWhiteSpace(activePath)
            && !links.Any(l => l.FilePath.Equals(Path.GetFullPath(activePath), StringComparison.OrdinalIgnoreCase));
        var addActiveItem = new ToolStripMenuItem("將目前檔案加入常用連結", null, (_, _) => AddActiveFileToFavoriteLinks())
        {
            Enabled = canAddActive
        };
        items.Add(addActiveItem);
        items.Add(CreateMenuItem("管理常用檔案連結...", Keys.None, () => ShowPreferencesDialog(initialCategoryIndex: 0)));
    }

    private void RebuildRecentFilesMenu()
    {
        _recentFilesMenuItem.DropDownItems.Clear();

        if (_settings.RecentFiles.Count == 0)
        {
            _recentFilesMenuItem.DropDownItems.Add(new ToolStripMenuItem("（無最近開啟的檔案）") { Enabled = false });
            return;
        }

        foreach (var path in _settings.RecentFiles)
        {
            var targetPath = path;
            var fileName = Path.GetFileName(targetPath);
            var display = (string.IsNullOrEmpty(fileName) ? targetPath : fileName).Replace("&", "&&");
            var item = new ToolStripMenuItem(display, null, (_, _) => OpenFileInTab(targetPath))
            {
                ToolTipText = targetPath
            };
            _recentFilesMenuItem.DropDownItems.Add(item);
        }

        _recentFilesMenuItem.DropDownItems.Add(new ToolStripSeparator());
        _recentFilesMenuItem.DropDownItems.Add(CreateMenuItem("清除最近開啟紀錄", Keys.None, () =>
        {
            _settings.RecentFiles.Clear();
            _backupCoordinator.EnqueueSaveSettings(_settings);
            RebuildRecentFilesMenu();
        }));
    }

    private MenuStrip BuildMenuStrip()
    {
        var strip = new MenuStrip();

        // File
        var fileMenu = new ToolStripMenuItem("檔案(&F)");
        fileMenu.DropDownItems.Add(CreateMenuItem("新增(&N)", Keys.Control | Keys.N, () => CreateNewTab()));
        fileMenu.DropDownItems.Add(CreateMenuItem("開啟(&O)...", Keys.Control | Keys.O, OpenFilesDialog));
        _favoriteLinksMenuItem = new ToolStripMenuItem("常用檔案連結");
        _favoriteLinksMenuItem.DropDownOpening += (_, _) => RebuildFavoriteLinksMenu();
        RebuildFavoriteLinksMenu();
        fileMenu.DropDownItems.Add(_favoriteLinksMenuItem);

        _recentFilesMenuItem = new ToolStripMenuItem("最近開啟的檔案");
        _recentFilesMenuItem.DropDownOpening += (_, _) => RebuildRecentFilesMenu();
        RebuildRecentFilesMenu();
        fileMenu.DropDownItems.Add(_recentFilesMenuItem);

        fileMenu.DropDownItems.Add(CreateMenuItem("重新開啟剛關閉的頁簽", Keys.Control | Keys.Shift | Keys.T, ReopenLastClosedTab));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("儲存(&S)", Keys.Control | Keys.S, () => SaveTab(ActiveTab)));
        fileMenu.DropDownItems.Add(CreateMenuItem("另存新檔(&A)...", Keys.Control | Keys.Shift | Keys.S, () => SaveTab(ActiveTab, forceSaveAs: true)));
        fileMenu.DropDownItems.Add(CreateMenuItem("全部儲存", Keys.Control | Keys.Alt | Keys.S, SaveAllTabs));
        fileMenu.DropDownItems.Add(CreateMenuItem("從磁碟重新載入", Keys.None, ReloadActiveTabFromDisk));
        _monitorFileMenuItem = new ToolStripMenuItem("監控檔案變化 (Tail)", null, (_, _) => SetActiveTabMonitoring(_monitorFileMenuItem.Checked))
        {
            CheckOnClick = true
        };
        fileMenu.DropDownItems.Add(_monitorFileMenuItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("關閉頁簽(&W)", Keys.Control | Keys.W, () => CloseTabWithPromptIfDirty(_workspace.ActiveTabIndex)));
        fileMenu.DropDownItems.Add(CreateMenuItem("關閉其他頁簽", Keys.None, () => CloseOtherTabs(_workspace.ActiveTabIndex)));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("結束（自動暫存不詢問）(&X)", Keys.Alt | Keys.F4, Close));

        // Edit
        var editMenu = new ToolStripMenuItem("編輯(&E)");
        editMenu.DropDownItems.Add(CreateMenuItem("復原(&U)", Keys.Control | Keys.Z, () => ActiveTab?.Editor?.Undo()));
        editMenu.DropDownItems.Add(CreateMenuItem("重做(&R)", Keys.Control | Keys.Y, () => ActiveTab?.Editor?.Redo()));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("剪下(&T)", Keys.Control | Keys.X, () => ActiveTab?.Editor?.Cut()));
        editMenu.DropDownItems.Add(CreateMenuItem("複製(&C)", Keys.Control | Keys.C, () => ActiveTab?.Editor?.Copy()));
        editMenu.DropDownItems.Add(CreateMenuItem("貼上(&P)", Keys.Control | Keys.V, () => ActiveTab?.Editor?.Paste()));
        editMenu.DropDownItems.Add(CreateMenuItem("全選(&A)", Keys.Control | Keys.A, () => ActiveTab?.Editor?.SelectAll()));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("複製目前行", Keys.Control | Keys.D, DuplicateCurrentLine));
        editMenu.DropDownItems.Add(CreateMenuItem("刪除目前行", Keys.Control | Keys.L, DeleteCurrentLine));
        editMenu.DropDownItems.Add(CreateMenuItem("上移目前行", Keys.Control | Keys.Shift | Keys.Up, () => MoveCurrentLine(up: true)));
        editMenu.DropDownItems.Add(CreateMenuItem("下移目前行", Keys.Control | Keys.Shift | Keys.Down, () => MoveCurrentLine(up: false)));
        editMenu.DropDownItems.Add(CreateMenuItem("切換行註解", Keys.Control | Keys.OemQuestion, ToggleLineComment, "Ctrl+/"));
        editMenu.DropDownItems.Add(CreateMenuItem("選取下一個相同詞", Keys.Alt | Keys.J, SelectNextOccurrence));
        editMenu.DropDownItems.Add(CreateMenuItem("選取全部相同詞", Keys.Control | Keys.Shift | Keys.L, SelectAllOccurrences));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("轉為大寫", Keys.Control | Keys.Shift | Keys.U, () => TransformSelectionCase(upper: true)));
        editMenu.DropDownItems.Add(CreateMenuItem("轉為小寫", Keys.Control | Keys.U, () => TransformSelectionCase(upper: false)));
        editMenu.DropDownItems.Add(new ToolStripSeparator());

        var lineOpsMenu = new ToolStripMenuItem("行處理");
        lineOpsMenu.DropDownItems.Add(CreateMenuItem("升冪排序行", Keys.None, () => ApplyTextTransform(t => TextTransformService.SortLines(t, descending: false))));
        lineOpsMenu.DropDownItems.Add(CreateMenuItem("降冪排序行", Keys.None, () => ApplyTextTransform(t => TextTransformService.SortLines(t, descending: true))));
        lineOpsMenu.DropDownItems.Add(new ToolStripSeparator());
        lineOpsMenu.DropDownItems.Add(CreateMenuItem("移除重複行", Keys.None, () => ApplyTextTransform(t => TextTransformService.RemoveDuplicateLines(t))));
        lineOpsMenu.DropDownItems.Add(CreateMenuItem("移除空白行", Keys.None, () => ApplyTextTransform(TextTransformService.RemoveBlankLines)));
        lineOpsMenu.DropDownItems.Add(CreateMenuItem("清除行尾空白", Keys.None, () => ApplyTextTransform(TextTransformService.TrimTrailingWhitespace)));
        editMenu.DropDownItems.Add(lineOpsMenu);

        var formatMenu = new ToolStripMenuItem("格式化");
        formatMenu.DropDownItems.Add(CreateMenuItem("格式化 JSON", Keys.None, () => ApplyFallibleTextTransform(TextTransformService.TryFormatJson, "JSON")));
        formatMenu.DropDownItems.Add(CreateMenuItem("壓縮 JSON", Keys.None, () => ApplyFallibleTextTransform(TextTransformService.TryMinifyJson, "JSON")));
        formatMenu.DropDownItems.Add(new ToolStripSeparator());
        formatMenu.DropDownItems.Add(CreateMenuItem("格式化 XML", Keys.None, () => ApplyFallibleTextTransform(TextTransformService.TryFormatXml, "XML")));
        formatMenu.DropDownItems.Add(CreateMenuItem("壓縮 XML", Keys.None, () => ApplyFallibleTextTransform(TextTransformService.TryMinifyXml, "XML")));
        editMenu.DropDownItems.Add(formatMenu);

        // Search
        var searchMenu = new ToolStripMenuItem("搜尋(&S)");
        searchMenu.DropDownItems.Add(CreateMenuItem("快速切換(&P)...", Keys.Control | Keys.P, ShowQuickSwitcherDialog));
        searchMenu.DropDownItems.Add(new ToolStripSeparator());
        searchMenu.DropDownItems.Add(CreateMenuItem("尋找(&F)...", Keys.Control | Keys.F, () => ShowFindDialog(focusReplace: false)));
        searchMenu.DropDownItems.Add(CreateMenuItem("找下一個", Keys.F3, () => { if (_findDialog is not null) FindNext(_findDialog.GetOptions()); else ShowFindDialog(false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("找上一個", Keys.Shift | Keys.F3, () => { if (_findDialog is not null) FindPrevious(_findDialog.GetOptions()); else ShowFindDialog(false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("取代(&H)...", Keys.Control | Keys.H, () => ShowFindDialog(focusReplace: true)));
        searchMenu.DropDownItems.Add(CreateMenuItem("跨頁簽尋找...", Keys.Control | Keys.Shift | Keys.F, () => ShowFindDialog(focusReplace: false)));
        searchMenu.DropDownItems.Add(CreateMenuItem("跳至行號(&G)...", Keys.Control | Keys.G, ShowGoToLineDialog));
        searchMenu.DropDownItems.Add(new ToolStripSeparator());
        searchMenu.DropDownItems.Add(CreateMenuItem("切換書籤", Keys.Control | Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.ToggleBookmark(ed, ed.CurrentLine); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("下一個書籤", Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.JumpToNextBookmark(ed, reverse: false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("上一個書籤", Keys.Shift | Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.JumpToNextBookmark(ed, reverse: true); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("清除全部書籤", Keys.None, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.ClearAllBookmarks(ed); }));

        // View
        var viewMenu = new ToolStripMenuItem("檢視(&V)");
        _wordWrapMenuItem = new ToolStripMenuItem("自動換行", null, (_, _) => { _settings.WordWrap = _wordWrapMenuItem.Checked; _tbWordWrap.Checked = _settings.WordWrap; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.WordWrap };
        _lineNumbersMenuItem = new ToolStripMenuItem("顯示行號", null, (_, _) => { _settings.ShowLineNumbers = _lineNumbersMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowLineNumbers };
        _whitespaceMenuItem = new ToolStripMenuItem("顯示空白字元", null, (_, _) => { _settings.ShowWhitespace = _whitespaceMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowWhitespace };
        _eolVisibleMenuItem = new ToolStripMenuItem("顯示換行符號", null, (_, _) => { _settings.ShowEndOfLine = _eolVisibleMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowEndOfLine };
        _toolbarMenuItem = new ToolStripMenuItem("顯示工具列", null, (_, _) => { _settings.ShowToolbar = _toolbarMenuItem.Checked; _toolStrip.Visible = _settings.ShowToolbar; _backupCoordinator.EnqueueSaveSettings(_settings); }) { CheckOnClick = true, Checked = _settings.ShowToolbar };

        viewMenu.DropDownItems.AddRange([
            _wordWrapMenuItem, _lineNumbersMenuItem, _whitespaceMenuItem, _eolVisibleMenuItem, _toolbarMenuItem,
            new ToolStripSeparator(),
            CreateMenuItem("字型設定...", Keys.None, ChooseFontDialog),
            new ToolStripSeparator(),
            CreateMenuItem("放大", Keys.Control | Keys.Oemplus, () => { if (ActiveTab?.Editor is { } ed) ed.ZoomIn(); }, "Ctrl++"),
            CreateMenuItem("縮小", Keys.Control | Keys.OemMinus, () => { if (ActiveTab?.Editor is { } ed) ed.ZoomOut(); }, "Ctrl+-"),
            CreateMenuItem("重設縮放", Keys.Control | Keys.D0, () => { if (ActiveTab?.Editor is { } ed) ed.Zoom = 0; }),
            new ToolStripSeparator(),
            BuildUiScaleMenu()
        ]);

        // Encoding
        var encMenu = new ToolStripMenuItem("編碼(&C)");
        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            encMenu.DropDownItems.Add(new ToolStripMenuItem($"轉換為 {encName}", null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: false)));
        }

        encMenu.DropDownItems.Add(new ToolStripSeparator());
        var reloadEncMenu = new ToolStripMenuItem("以指定編碼重新載入");
        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            reloadEncMenu.DropDownItems.Add(new ToolStripMenuItem(encName, null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: true)));
        }

        encMenu.DropDownItems.Add(reloadEncMenu);

        // EOL
        var eolMenu = new ToolStripMenuItem("換行(&L)");
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Windows (CRLF)", null, (_, _) => SetActiveTabEol("CRLF")));
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Unix / Linux (LF)", null, (_, _) => SetActiveTabEol("LF")));
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Classic Mac (CR)", null, (_, _) => SetActiveTabEol("CR")));

        // Language
        var langMenu = new ToolStripMenuItem("語法(&G)");
        langMenu.DropDownItems.Add(new ToolStripMenuItem("自動偵測（依副檔名）", null, (_, _) =>
        {
            if (ActiveTab is { } doc)
            {
                SetActiveTabLanguage(LanguageService.DetectFromFilePath(doc.FilePath));
            }
        }));
        langMenu.DropDownItems.Add(new ToolStripSeparator());
        _languageMenuItems.Clear();
        foreach (var lang in LanguageService.Languages)
        {
            var langId = lang.Id;
            var item = new ToolStripMenuItem(lang.DisplayName, null, (_, _) => SetActiveTabLanguage(langId));
            _languageMenuItems[langId] = item;
            langMenu.DropDownItems.Add(item);
        }

        // Settings
        var settingsMenu = new ToolStripMenuItem("設定(&T)");
        settingsMenu.DropDownItems.Add(CreateMenuItem("偏好設定(&P)...", Keys.Control | Keys.Oemcomma, () => ShowPreferencesDialog(), "Ctrl+,"));
        settingsMenu.DropDownItems.Add(new ToolStripSeparator());
        _explorerContextMenuItem = new ToolStripMenuItem("加入檔案總管右鍵選單", null, (_, _) => ToggleExplorerContextMenu());
        settingsMenu.DropDownItems.Add(_explorerContextMenuItem);
        settingsMenu.DropDownOpening += (_, _) => _explorerContextMenuItem.Checked = _explorerContextMenu.IsRegisteredForExecutable();

        // Help
        var helpMenu = new ToolStripMenuItem("說明(&H)");
        helpMenu.DropDownItems.Add(CreateMenuItem("開啟暫存資料夾", Keys.None, () =>
        {
            _paths.EnsureDirectories();
            Process.Start("explorer.exe", _paths.DataDirectory);
        }));
        helpMenu.DropDownItems.Add(CreateMenuItem("關於 MyNotepad", Keys.None, ShowAboutDialog));

        strip.Items.AddRange([fileMenu, editMenu, searchMenu, viewMenu, encMenu, eolMenu, langMenu, settingsMenu, helpMenu]);
        return strip;
    }

    private ToolStrip BuildToolStrip()
    {
        var ts = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(18, 18),
            Padding = new Padding(4, 2, 4, 2)
        };

        _tbNew = CreateIconButton("新增頁簽 (Ctrl+N)", () => CreateNewTab());
        _tbOpen = CreateIconButton("開啟檔案 (Ctrl+O)", OpenFilesDialog);
        _tbFavorites = new ToolStripDropDownButton
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image,
            ImageScaling = ToolStripItemImageScaling.None,
            ToolTipText = "常用檔案連結",
            AccessibleName = "常用檔案連結",
            AutoSize = false,
            Size = new Size(34, 26),
            Margin = new Padding(1, 1, 1, 1)
        };
        _tbFavorites.DropDownOpening += (_, _) => PopulateFavoriteLinksItems(_tbFavorites.DropDownItems);

        _tbSave = CreateIconButton("儲存 (Ctrl+S)", () => SaveTab(ActiveTab));
        _tbSaveAll = CreateIconButton("全部儲存 (Ctrl+Alt+S)", SaveAllTabs);
        _tbUndo = CreateIconButton("復原 (Ctrl+Z)", () => ActiveTab?.Editor?.Undo());
        _tbRedo = CreateIconButton("重做 (Ctrl+Y)", () => ActiveTab?.Editor?.Redo());
        _tbFind = CreateIconButton("尋找 (Ctrl+F)", () => ShowFindDialog(false));
        _tbReplace = CreateIconButton("取代 (Ctrl+H)", () => ShowFindDialog(true));
        _tbWordWrap = CreateIconButton("切換自動換行", () =>
        {
            _wordWrapMenuItem.Checked = !_wordWrapMenuItem.Checked;
            _settings.WordWrap = _wordWrapMenuItem.Checked;
            _tbWordWrap.Checked = _settings.WordWrap;
            ApplySettingsToAllEditors();
        });
        _tbWordWrap.Checked = _settings.WordWrap;

        _tbDisplayMode = CreateIconButton("切換顯示模式（淺色/深色）", () => SetDisplayMode(_palette.IsDark ? "Light" : "Dark"));

        ts.Items.AddRange([
            _tbNew, _tbOpen, _tbFavorites, _tbSave, _tbSaveAll,
            new ToolStripSeparator(),
            _tbUndo, _tbRedo,
            new ToolStripSeparator(),
            _tbFind, _tbReplace,
            new ToolStripSeparator(),
            _tbWordWrap, _tbDisplayMode
        ]);

        return ts;
    }

    private static ToolStripButton CreateIconButton(string tooltip, Action action)
    {
        var btn = new ToolStripButton
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image,
            ImageScaling = ToolStripItemImageScaling.None,
            ToolTipText = tooltip,
            AccessibleName = tooltip,
            AutoSize = false,
            Size = new Size(28, 26),
            Margin = new Padding(1, 1, 1, 1)
        };
        btn.Click += (_, _) => action();
        return btn;
    }

    private ToolStripMenuItem BuildUiScaleMenu()
    {
        var scaleMenu = new ToolStripMenuItem("介面縮放");
        scaleMenu.DropDownItems.Add(CreateMenuItem(
            "放大介面",
            Keys.Control | Keys.Shift | Keys.Oemplus,
            () => SetUiScalePercent(UiScaleService.StepUp(_settings.UiScalePercent)),
            "Ctrl+Shift++"));
        scaleMenu.DropDownItems.Add(CreateMenuItem(
            "縮小介面",
            Keys.Control | Keys.Shift | Keys.OemMinus,
            () => SetUiScalePercent(UiScaleService.StepDown(_settings.UiScalePercent)),
            "Ctrl+Shift+-"));
        scaleMenu.DropDownItems.Add(CreateMenuItem(
            "重設介面縮放 (100%)",
            Keys.Control | Keys.Shift | Keys.D0,
            () => SetUiScalePercent(UiScaleService.DefaultPercent),
            "Ctrl+Shift+0"));
        scaleMenu.DropDownItems.Add(new ToolStripSeparator());

        _uiScaleMenuItems.Clear();
        foreach (var preset in UiScaleService.PresetPercents)
        {
            var value = preset;
            var item = new ToolStripMenuItem($"{value}%", null, (_, _) => SetUiScalePercent(value));
            _uiScaleMenuItems[value] = item;
            scaleMenu.DropDownItems.Add(item);
        }

        UpdateUiScaleMenuChecks();
        return scaleMenu;
    }

    private void UpdateUiScaleMenuChecks()
    {
        var current = UiScaleService.Normalize(_settings.UiScalePercent);
        foreach (var (value, item) in _uiScaleMenuItems)
        {
            item.Checked = value == current;
        }
    }

    private void ApplyUiScaleToToolStrip(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        var iconSize = UiScaleService.ScaleInt(18, normalized);
        _toolStrip.ImageScalingSize = new Size(iconSize, iconSize);
        _toolStrip.Padding = UiScaleService.ScalePadding(new Padding(4, 2, 4, 2), normalized);

        var btnSize = new Size(UiScaleService.ScaleInt(28, normalized), UiScaleService.ScaleInt(26, normalized));
        var dropDownSize = new Size(UiScaleService.ScaleInt(34, normalized), UiScaleService.ScaleInt(26, normalized));
        var btnMargin = UiScaleService.ScalePadding(new Padding(1, 1, 1, 1), normalized);

        foreach (ToolStripItem item in _toolStrip.Items)
        {
            if (item == _tbFavorites)
            {
                item.Size = dropDownSize;
                item.Margin = btnMargin;
            }
            else if (item is ToolStripButton btn)
            {
                btn.Size = btnSize;
                btn.Margin = btnMargin;
            }
        }
    }

    private void RefreshToolbarIcons(ThemePalette palette)
    {
        var iconSize = UiScaleService.ScaleInt(18, _settings.UiScalePercent);
        SetButtonImage(_tbNew, ToolbarIconFactory.Create(ToolbarIconKind.NewFile, palette, iconSize));
        SetButtonImage(_tbOpen, ToolbarIconFactory.Create(ToolbarIconKind.OpenFile, palette, iconSize));
        SetButtonImage(_tbFavorites, ToolbarIconFactory.Create(ToolbarIconKind.Favorites, palette, iconSize));
        SetButtonImage(_tbSave, ToolbarIconFactory.Create(ToolbarIconKind.Save, palette, iconSize));
        SetButtonImage(_tbSaveAll, ToolbarIconFactory.Create(ToolbarIconKind.SaveAll, palette, iconSize));
        SetButtonImage(_tbUndo, ToolbarIconFactory.Create(ToolbarIconKind.Undo, palette, iconSize));
        SetButtonImage(_tbRedo, ToolbarIconFactory.Create(ToolbarIconKind.Redo, palette, iconSize));
        SetButtonImage(_tbFind, ToolbarIconFactory.Create(ToolbarIconKind.Find, palette, iconSize));
        SetButtonImage(_tbReplace, ToolbarIconFactory.Create(ToolbarIconKind.Replace, palette, iconSize));
        SetButtonImage(_tbWordWrap, ToolbarIconFactory.Create(ToolbarIconKind.WordWrap, palette, iconSize));
        SetButtonImage(
            _tbDisplayMode,
            ToolbarIconFactory.Create(palette.IsDark ? ToolbarIconKind.DisplayModeDark : ToolbarIconKind.DisplayModeLight, palette, iconSize));
        _tbDisplayMode.ToolTipText = palette.IsDark ? "切換為淺色模式" : "切換為深色模式";
        _tbWordWrap.Checked = _settings.WordWrap;
    }

    private ContextMenuStrip CreateThemedContextMenu() =>
        new()
        {
            Renderer = ThemeService.CreateToolStripRenderer(_palette),
            Font = _menuStrip.Font
        };

    private static void SetButtonImage(ToolStripItem item, Image newImage)
    {
        var old = item.Image;
        item.Image = newImage;
        old?.Dispose();
    }

    private static ToolStripMenuItem CreateMenuItem(string text, Keys shortcut, Action action, string? shortcutDisplayString = null)
    {
        var item = new ToolStripMenuItem(text);
        if (shortcut != Keys.None)
        {
            item.ShortcutKeys = shortcut;
        }

        if (!string.IsNullOrEmpty(shortcutDisplayString))
        {
            item.ShortcutKeyDisplayString = shortcutDisplayString;
        }

        item.Click += (_, _) => action();
        return item;
    }

    private void ShowTransientContextMenu(ContextMenuStrip menu, Control? owner, Point location)
    {
        menu.Closed += (_, _) =>
        {
            if (IsDisposed || !IsHandleCreated)
            {
                menu.Dispose();
                return;
            }

            try
            {
                BeginInvoke(menu.Dispose);
            }
            catch
            {
                menu.Dispose();
            }
        };

        if (owner is not null)
        {
            menu.Show(owner, location);
        }
        else
        {
            menu.Show(location);
        }
    }

    private void ShowEditorContextMenu(Scintilla editor, TabDocument doc, Point location)
    {
        var hasSelection = editor.SelectionStart != editor.SelectionEnd;
        var menu = CreateThemedContextMenu();

        var undoItem = new ToolStripMenuItem("復原 (Ctrl+Z)", null, (_, _) => editor.Undo()) { Enabled = editor.CanUndo };
        var redoItem = new ToolStripMenuItem("重做 (Ctrl+Y)", null, (_, _) => editor.Redo()) { Enabled = editor.CanRedo };
        var cutItem = new ToolStripMenuItem("剪下 (Ctrl+X)", null, (_, _) => editor.Cut()) { Enabled = hasSelection };
        var copyItem = new ToolStripMenuItem("複製 (Ctrl+C)", null, (_, _) => editor.Copy()) { Enabled = hasSelection };
        var pasteItem = new ToolStripMenuItem("貼上 (Ctrl+V)", null, (_, _) => editor.Paste()) { Enabled = editor.CanPaste };
        var selectAllItem = new ToolStripMenuItem("全選 (Ctrl+A)", null, (_, _) => editor.SelectAll());

        menu.Items.AddRange([
            undoItem, redoItem,
            new ToolStripSeparator(),
            cutItem, copyItem, pasteItem, selectAllItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("切換行註解 (Ctrl+/)", null, (_, _) => ToggleLineComment()),
            new ToolStripMenuItem("複製目前行 (Ctrl+D)", null, (_, _) => DuplicateCurrentLine()),
            new ToolStripMenuItem("選取下一個相同詞 (Alt+J)", null, (_, _) => SelectNextOccurrence()),
            new ToolStripMenuItem("切換書籤 (Ctrl+F2)", null, (_, _) => ScintillaEditorFactory.ToggleBookmark(editor, editor.CurrentLine)),
            new ToolStripSeparator(),
            new ToolStripMenuItem("轉為大寫", null, (_, _) => TransformSelectionCase(upper: true)) { Enabled = hasSelection },
            new ToolStripMenuItem("轉為小寫", null, (_, _) => TransformSelectionCase(upper: false)) { Enabled = hasSelection }
        ]);

        if (doc.LanguageId.Equals("json", StringComparison.OrdinalIgnoreCase)
            || doc.LanguageId.Equals("xml", StringComparison.OrdinalIgnoreCase))
        {
            menu.Items.Add(new ToolStripSeparator());
            if (doc.LanguageId.Equals("json", StringComparison.OrdinalIgnoreCase))
            {
                menu.Items.Add(new ToolStripMenuItem("格式化 JSON", null, (_, _) => ApplyFallibleTextTransform(TextTransformService.TryFormatJson, "JSON")));
                menu.Items.Add(new ToolStripMenuItem("壓縮 JSON", null, (_, _) => ApplyFallibleTextTransform(TextTransformService.TryMinifyJson, "JSON")));
            }
            else
            {
                menu.Items.Add(new ToolStripMenuItem("格式化 XML", null, (_, _) => ApplyFallibleTextTransform(TextTransformService.TryFormatXml, "XML")));
                menu.Items.Add(new ToolStripMenuItem("壓縮 XML", null, (_, _) => ApplyFallibleTextTransform(TextTransformService.TryMinifyXml, "XML")));
            }
        }

        ShowTransientContextMenu(menu, editor, location);
    }

    private void ShowEolQuickMenu()
    {
        var currentEol = ActiveTab?.EolMode ?? "CRLF";
        var menu = CreateThemedContextMenu();
        menu.Items.Add(new ToolStripMenuItem("Windows (CRLF)", null, (_, _) => SetActiveTabEol("CRLF")) { Checked = currentEol == "CRLF" });
        menu.Items.Add(new ToolStripMenuItem("Unix (LF)", null, (_, _) => SetActiveTabEol("LF")) { Checked = currentEol == "LF" });
        menu.Items.Add(new ToolStripMenuItem("Mac (CR)", null, (_, _) => SetActiveTabEol("CR")) { Checked = currentEol == "CR" });
        ShowTransientContextMenu(menu, owner: null, Cursor.Position);
    }

    private void ShowEncodingQuickMenu()
    {
        var currentEnc = ActiveTab?.EncodingName ?? "UTF-8";
        var canReload = !string.IsNullOrEmpty(ActiveTab?.FilePath) && File.Exists(ActiveTab.FilePath);
        var menu = CreateThemedContextMenu();

        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            menu.Items.Add(new ToolStripMenuItem(encName, null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: false))
            {
                Checked = encName.Equals(currentEnc, StringComparison.OrdinalIgnoreCase)
            });
        }

        if (canReload)
        {
            menu.Items.Add(new ToolStripSeparator());
            var reloadSub = new ToolStripMenuItem("以指定編碼重新載入");
            foreach (var enc in EncodingService.SupportedEncodings)
            {
                var encName = enc;
                reloadSub.DropDownItems.Add(new ToolStripMenuItem(encName, null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: true)));
            }

            menu.Items.Add(reloadSub);
        }

        ShowTransientContextMenu(menu, owner: null, Cursor.Position);
    }

    private void ShowLanguageQuickMenu()
    {
        var currentLang = ActiveTab?.LanguageId ?? "text";
        var menu = CreateThemedContextMenu();
        foreach (var lang in LanguageService.Languages)
        {
            var langId = lang.Id;
            menu.Items.Add(new ToolStripMenuItem(lang.DisplayName, null, (_, _) => SetActiveTabLanguage(langId))
            {
                Checked = langId.Equals(currentLang, StringComparison.OrdinalIgnoreCase)
            });
        }

        ShowTransientContextMenu(menu, owner: null, Cursor.Position);
    }

    private void UpdateLanguageMenuChecks()
    {
        var currentLang = ActiveTab?.LanguageId ?? "text";
        foreach (var (id, item) in _languageMenuItems)
        {
            item.Checked = id.Equals(currentLang, StringComparison.OrdinalIgnoreCase);
        }
    }
}
