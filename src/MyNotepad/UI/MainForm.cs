using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using MyNotepad.Models;
using MyNotepad.Services;
using ScintillaNET;

namespace MyNotepad.UI;

public sealed partial class MainForm : Form
{
    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool fAttach);

    private readonly AppPaths _paths;
    private readonly SessionService _sessionService;
    private readonly BackupCoordinator _backupCoordinator;
    private readonly DocumentWorkspace _workspace = new();
    private readonly SearchCoordinator _searchCoordinator = new();
    private readonly FileWatcherService _fileWatcher = new();
    private readonly ExplorerContextMenuService _explorerContextMenu = new();
    private readonly SingleInstanceService _singleInstance;
    private readonly AppSettings _settings;

    private readonly MenuStrip _menuStrip;
    private readonly ToolStrip _toolStrip;
    private readonly CustomTabStrip _tabStrip;
    private readonly ExternalChangeBar _externalChangeBar;
    private readonly Panel _editorContainer;
    private readonly Splitter _resultsSplitter;
    private readonly SearchResultsPanel _resultsPanel;
    private readonly StatusStrip _statusStrip;

    private readonly ToolStripStatusLabel _statusPos;
    private readonly ToolStripStatusLabel _statusInfo;
    private readonly ToolStripStatusLabel _statusEol;
    private readonly ToolStripStatusLabel _statusEncoding;
    private readonly ToolStripStatusLabel _statusLanguage;
    private readonly ToolStripStatusLabel _statusZoom;
    private readonly ToolStripStatusLabel _statusMode;

    private readonly System.Windows.Forms.Timer _backupTimer;
    private readonly System.Windows.Forms.Timer _zoomSaveTimer;
    private readonly System.Windows.Forms.Timer _smartHighlightTimer;
    private readonly System.Windows.Forms.Timer _monitorTimer;
    private DateTime _firstUnflushedEditUtc = DateTime.MaxValue;
    private bool _suppressEditorEvents;
    private bool _suppressZoomSync;
    private ThemePalette _palette;
    private FindReplaceDialog? _findDialog;
    private Font? _ownedUiFont;
    private Font? _ownedMenuFont;
    private Font? _ownedToolStripFont;
    private Font? _ownedStatusFont;

    private ToolStripMenuItem _wordWrapMenuItem = null!;
    private ToolStripMenuItem _lineNumbersMenuItem = null!;
    private ToolStripMenuItem _whitespaceMenuItem = null!;
    private ToolStripMenuItem _eolVisibleMenuItem = null!;
    private ToolStripMenuItem _toolbarMenuItem = null!;
    private ToolStripMenuItem _favoriteLinksMenuItem = null!;
    private ToolStripMenuItem _recentFilesMenuItem = null!;
    private ToolStripMenuItem _monitorFileMenuItem = null!;
    private ToolStripMenuItem _explorerContextMenuItem = null!;
    private readonly Dictionary<string, ToolStripMenuItem> _languageMenuItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, ToolStripMenuItem> _uiScaleMenuItems = [];

    private ToolStripButton _tbNew = null!;
    private ToolStripButton _tbOpen = null!;
    private ToolStripDropDownButton _tbFavorites = null!;
    private ToolStripButton _tbSave = null!;
    private ToolStripButton _tbSaveAll = null!;
    private ToolStripButton _tbUndo = null!;
    private ToolStripButton _tbRedo = null!;
    private ToolStripButton _tbFind = null!;
    private ToolStripButton _tbReplace = null!;
    private ToolStripButton _tbWordWrap = null!;
    private ToolStripButton _tbDisplayMode = null!;

    public MainForm(
        AppPaths paths,
        SessionService sessionService,
        SingleInstanceService singleInstance,
        LaunchRequest? initialLaunch)
    {
        _paths = paths;
        _sessionService = sessionService;
        _backupCoordinator = new BackupCoordinator(sessionService);
        _singleInstance = singleInstance;
        _settings = _sessionService.LoadSettings();
        _palette = ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor);

        Text = "MyNotepad";
        MinimumSize = new Size(560, 380);
        KeyPreview = true;
        AllowDrop = true;
        Font = new Font("Segoe UI", 9f);

        LoadAppIcon();
        RestoreWindowBounds();

        _menuStrip = BuildMenuStrip();
        _toolStrip = BuildToolStrip();
        _toolStrip.Visible = _settings.ShowToolbar;

        _tabStrip = new CustomTabStrip();
        _tabStrip.TabSelected += idx => SwitchToTab(idx);
        _tabStrip.TabCloseRequested += idx => CloseTabWithPromptIfDirty(idx);
        _tabStrip.NewTabRequested += () => CreateNewTab();
        _tabStrip.TabReordered += ReorderTab;
        _tabStrip.TabContextMenuRequested += ShowTabContextMenu;
        _tabStrip.TabRenameRequested += RenameTab;
        _tabStrip.TabListMenuRequested += ShowTabListMenu;

        _externalChangeBar = new ExternalChangeBar();
        _externalChangeBar.ReloadRequested += () =>
        {
            _externalChangeBar.Clear();
            if (ActiveTab is { } activeDoc)
            {
                activeDoc.IsDirty = false;
                ReloadActiveTabFromDisk();
                PersistSessionMetadata();
            }
        };
        _externalChangeBar.EnableMonitorRequested += () =>
        {
            _externalChangeBar.Clear();
            SetActiveTabMonitoring(enabled: true);
        };
        _externalChangeBar.DismissRequested += () =>
        {
            _externalChangeBar.Clear();
            if (ActiveTab is { } activeDoc && !activeDoc.IsMissingOnDisk)
            {
                _fileWatcher.MarkSynced(activeDoc);
            }
        };

        _editorContainer = new Panel
        {
            Dock = DockStyle.Fill,
            AllowDrop = true
        };

        _resultsPanel = new SearchResultsPanel();
        _resultsPanel.MatchActivated += JumpToSearchMatch;
        _resultsPanel.CloseRequested += () => SetResultsPanelVisible(false);

        _resultsSplitter = new Splitter
        {
            Dock = DockStyle.Bottom,
            Height = 4,
            MinExtra = 120,
            MinSize = 80,
            Visible = false
        };

        _statusStrip = new StatusStrip { SizingGrip = true, ShowItemToolTips = true };
        _statusPos = new ToolStripStatusLabel("Ln 1, Col 1")
        {
            AutoSize = false,
            Width = 220,
            TextAlign = ContentAlignment.MiddleLeft,
            ToolTipText = "點擊跳至行號 (Ctrl+G)"
        };
        _statusInfo = new ToolStripStatusLabel("0 bytes | 1 lines") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusMode = new ToolStripStatusLabel(_paths.IsPortable ? "Portable" : string.Empty) { AutoSize = true };
        _statusEol = new ToolStripStatusLabel("CRLF") { AutoSize = false, Width = 64, IsLink = false, ToolTipText = "點擊切換換行符號" };
        _statusEncoding = new ToolStripStatusLabel("UTF-8") { AutoSize = false, Width = 96, ToolTipText = "點擊切換檔案編碼" };
        _statusLanguage = new ToolStripStatusLabel("Plain Text") { AutoSize = false, Width = 110, ToolTipText = "點擊切換語法高亮" };
        _statusZoom = new ToolStripStatusLabel("100%") { AutoSize = false, Width = 54, ToolTipText = "點擊重設縮放為 100% (Ctrl+0)" };

        _statusPos.Click += (_, _) => ShowGoToLineDialog();
        _statusEol.Click += (_, _) => ShowEolQuickMenu();
        _statusEncoding.Click += (_, _) => ShowEncodingQuickMenu();
        _statusLanguage.Click += (_, _) => ShowLanguageQuickMenu();
        _statusZoom.Click += (_, _) => { if (ActiveTab?.Editor is { } ed) ed.Zoom = 0; };

        _statusStrip.Items.AddRange([
            _statusPos,
            new ToolStripSeparator(),
            _statusInfo,
            _statusMode,
            new ToolStripSeparator(),
            _statusEol,
            new ToolStripSeparator(),
            _statusEncoding,
            new ToolStripSeparator(),
            _statusLanguage,
            new ToolStripSeparator(),
            _statusZoom
        ]);

        // Dock order matters in WinForms: Fill first, then Bottom/Top in reverse visual order
        Controls.Add(_editorContainer);
        Controls.Add(_externalChangeBar);
        Controls.Add(_resultsSplitter);
        Controls.Add(_resultsPanel);
        Controls.Add(_tabStrip);
        Controls.Add(_toolStrip);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);
        MainMenuStrip = _menuStrip;

        _backupTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _backupTimer.Tick += (_, _) => FlushPendingBackups();

        _zoomSaveTimer = new System.Windows.Forms.Timer { Interval = 400 };
        _zoomSaveTimer.Tick += (_, _) =>
        {
            _zoomSaveTimer.Stop();
            _backupCoordinator.EnqueueSaveSettings(_settings);
        };

        _smartHighlightTimer = new System.Windows.Forms.Timer { Interval = 80 };
        _smartHighlightTimer.Tick += (_, _) =>
        {
            _smartHighlightTimer.Stop();
            if (ActiveTab is { Editor: { } activeEditor } activeDoc)
            {
                ScintillaEditorFactory.UpdateSmartHighlight(activeEditor, activeDoc.IsLargeFileMode);
            }
        };

        _monitorTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _monitorTimer.Tick += (_, _) => PollMonitoredActiveTab();

        DragEnter += OnFormDragEnter;
        DragDrop += OnFormDragDrop;
        Activated += (_, _) => CheckActiveFileExternalChanges();
        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, _palette.IsDark);
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;

        _singleInstance.LaunchRequestReceived += req =>
        {
            if (IsDisposed)
            {
                return;
            }

            try
            {
                BeginInvoke(() => HandleExternalLaunchRequest(req));
            }
            catch
            {
                // Ignore if window handle is closing
            }
        };

        ApplyUiScale(_settings.UiScalePercent);
        ApplyTheme(_palette);
        RestorePreviousSession();

        if (initialLaunch is not null && initialLaunch.FilePaths.Count > 0)
        {
            HandleExternalLaunchRequest(initialLaunch, activateWindow: false);
        }

        if (_workspace.Tabs.Count == 0)
        {
            CreateNewTab();
        }
    }

    private TabDocument? ActiveTab => _workspace.ActiveTab;

    #region Session & Auto-Backup Lifecycle

    private void RestorePreviousSession()
    {
        var session = _sessionService.LoadSession();
        var targetIdx = _workspace.LoadFromSession(session, _sessionService.BackupExists);
        if (targetIdx >= 0)
        {
            _tabStrip.SetTabs(_workspace.Tabs, targetIdx);
            SwitchToTab(targetIdx);
        }
    }

    private void ScheduleDebouncedBackup(TabDocument doc)
    {
        doc.NeedsBackupFlush = true;
        var now = DateTime.UtcNow;

        if (_firstUnflushedEditUtc == DateTime.MaxValue)
        {
            _firstUnflushedEditUtc = now;
        }
        else if ((now - _firstUnflushedEditUtc).TotalSeconds >= 10)
        {
            // Force periodic backup during continuous typing
            FlushPendingBackups();
            return;
        }

        _backupTimer.Stop();
        _backupTimer.Start();
    }

    private void FlushPendingBackups()
    {
        _backupTimer.Stop();
        _firstUnflushedEditUtc = DateTime.MaxValue;

        var anyFlushed = false;
        foreach (var tab in _workspace.Tabs)
        {
            if (!tab.NeedsBackupFlush || tab.Editor is null)
            {
                continue;
            }

            if (tab.IsUntitled || tab.IsDirty)
            {
                _backupCoordinator.EnqueueSaveBackup(tab.Id, tab.Editor.Text);
                tab.HasBackup = true;
            }
            else
            {
                _backupCoordinator.EnqueueDeleteBackup(tab.Id);
                tab.HasBackup = false;
            }

            tab.NeedsBackupFlush = false;
            anyFlushed = true;
        }

        if (anyFlushed)
        {
            PersistSessionMetadata();
        }
    }

    public void EmergencyFlushBackups()
    {
        try
        {
            foreach (var tab in _workspace.Tabs)
            {
                if (tab.Editor is not null && (tab.IsUntitled || tab.IsDirty))
                {
                    SyncTabCursorState(tab);
                    _sessionService.SaveBackup(tab.Id, tab.Editor.Text);
                    tab.HasBackup = true;
                    tab.NeedsBackupFlush = false;
                }
            }

            _sessionService.SaveSession(_workspace.BuildSessionSnapshot(SyncTabCursorState));
        }
        catch (Exception ex)
        {
            AppLogger.Error("Emergency backup flush failed.", ex);
        }
    }

    private void PersistSessionMetadata(bool synchronous = false)
    {
        var state = _workspace.BuildSessionSnapshot(SyncTabCursorState);
        if (synchronous)
        {
            _sessionService.SaveSession(state);
        }
        else
        {
            _backupCoordinator.EnqueueSaveSession(state);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Core requirement: closing the app NEVER prompts to save.
        // Flush all unsaved buffers to backup storage and persist session immediately.
        _backupTimer.Stop();
        _zoomSaveTimer.Stop();
        _smartHighlightTimer.Stop();
        _monitorTimer.Stop();

        foreach (var tab in _workspace.Tabs)
        {
            SyncTabCursorState(tab);
            if (tab.Editor is not null && (tab.IsUntitled || tab.IsDirty))
            {
                _backupCoordinator.EnqueueSaveBackup(tab.Id, tab.Editor.Text);
                tab.HasBackup = true;
                tab.NeedsBackupFlush = false;
            }
        }

        PersistSessionMetadata();
        SaveWindowBounds();
        _backupCoordinator.EnqueueSaveSettings(_settings);
        _backupCoordinator.FlushAndComplete();
        _sessionService.CleanupOrphanedFiles(_workspace.Tabs.Select(t => t.Id), _workspace.ClosedTabs.Select(c => c.Id));

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        _backupTimer.Dispose();
        _zoomSaveTimer.Dispose();
        _smartHighlightTimer.Dispose();
        _monitorTimer.Dispose();
        _backupCoordinator.Dispose();
        _ownedUiFont?.Dispose();
        _ownedMenuFont?.Dispose();
        _ownedToolStripFont?.Dispose();
        _ownedStatusFont?.Dispose();
        base.OnFormClosed(e);
    }

    private void OnSystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General || !_settings.DisplayMode.Equals("System", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(() => ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor)));
        }
        catch
        {
            // Ignore if window is closing
        }
    }

    #endregion

    #region Tab Management & Lazy Editor Materialization

    private TabDocument CreateNewTab(string? initialContent = null, string? title = null)
    {
        var doc = _workspace.CreateUntitled(title, isDirty: !string.IsNullOrEmpty(initialContent));
        var idx = _workspace.Tabs.Count - 1;
        _tabStrip.SetTabs(_workspace.Tabs, idx);
        SwitchToTab(idx, initialContent ?? string.Empty);

        if (!string.IsNullOrEmpty(initialContent))
        {
            ScheduleDebouncedBackup(doc);
        }

        PersistSessionMetadata();
        return doc;
    }

    private void SwitchToTab(int index, string? overrideInitialContent = null)
    {
        if (index < 0 || index >= _workspace.Tabs.Count)
        {
            return;
        }

        if (ActiveTab is not null)
        {
            SyncTabCursorState(ActiveTab);
            if (ActiveTab.Editor is not null)
            {
                ActiveTab.Editor.Visible = false;
            }
        }

        _workspace.ActiveTabIndex = index;
        var doc = _workspace.Tabs[index];
        var editor = EnsureEditorMaterialized(doc, overrideInitialContent);
        _workspace.TouchTab(doc);

        editor.Visible = true;
        editor.BringToFront();
        editor.Focus();

        EvictExcessEditors();

        _tabStrip.SelectedIndex = index;
        if (_externalChangeBar.Visible && _externalChangeBar.TargetTabId != doc.Id)
        {
            _externalChangeBar.Clear();
        }

        UpdateMonitorTimerState();
        UpdateWindowTitle();
        UpdateStatusBar();
        UpdateLanguageMenuChecks();
        CheckActiveFileExternalChanges();
    }

    private void EvictExcessEditors()
    {
        var evictable = _workspace.GetEvictableEditorTabs();
        foreach (var tab in evictable)
        {
            if (tab.Editor is null)
            {
                continue;
            }

            SyncTabCursorState(tab);
            _editorContainer.Controls.Remove(tab.Editor);
            tab.Editor.Dispose();
            tab.Editor = null;
            tab.LastLineNumberDigits = 0;
        }
    }

    private Scintilla EnsureEditorMaterialized(TabDocument doc, string? overrideInitialContent = null)
    {
        if (doc.Editor is not null)
        {
            return doc.Editor;
        }

        var content = LoadDocumentContent(doc, overrideInitialContent);
        var editor = ScintillaEditorFactory.Create(_settings, _palette, doc);

        _suppressEditorEvents = true;
        try
        {
            editor.Text = content;
            editor.EmptyUndoBuffer();
            if (!doc.IsDirty)
            {
                editor.SetSavePoint();
            }

            var clampedPos = Math.Clamp(doc.CaretPosition, 0, editor.TextLength);
            editor.GotoPosition(clampedPos);
            if (doc.FirstVisibleLine > 0 && doc.FirstVisibleLine < editor.Lines.Count)
            {
                editor.FirstVisibleLine = doc.FirstVisibleLine;
            }

            var digits = doc.LastLineNumberDigits;
            ScintillaEditorFactory.UpdateLineNumberMarginWidthIfNeeded(editor, _settings.ShowLineNumbers, ref digits, force: true);
            doc.LastLineNumberDigits = digits;
        }
        finally
        {
            _suppressEditorEvents = false;
        }

        WireEditorEvents(editor, doc);
        doc.Editor = editor;
        editor.Visible = false;
        _editorContainer.Controls.Add(editor);

        return editor;
    }

    private string LoadDocumentContent(TabDocument doc, string? overrideInitialContent)
    {
        if (overrideInitialContent is not null)
        {
            return overrideInitialContent;
        }

        // Priority 1: Unsaved backup exists (for untitled tabs or dirty named files)
        if (doc.HasBackup && (doc.IsUntitled || doc.IsDirty))
        {
            var backup = _sessionService.ReadBackup(doc.Id);
            if (backup is not null)
            {
                CheckLargeFileThreshold(doc, backup.Length);
                return backup;
            }
        }

        // Priority 2: Read from disk if named file exists
        if (!string.IsNullOrEmpty(doc.FilePath))
        {
            if (File.Exists(doc.FilePath))
            {
                var info = new FileInfo(doc.FilePath);
                CheckLargeFileThreshold(doc, info.Length);

                var decoded = EncodingService.ReadFile(doc.FilePath);
                doc.EncodingName = decoded.EncodingName;
                doc.EolMode = decoded.EolMode;
                doc.OriginalFileLastWriteUtc = info.LastWriteTimeUtc;
                doc.IsMissingOnDisk = false;
                return decoded.Content;
            }

            // File was deleted externally while app was closed
            doc.IsMissingOnDisk = true;
            doc.IsDirty = true;
            var fallbackBackup = _sessionService.ReadBackup(doc.Id);
            return fallbackBackup ?? string.Empty;
        }

        return string.Empty;
    }

    private void CheckLargeFileThreshold(TabDocument doc, long byteSize)
    {
        var thresholdBytes = (long)_settings.LargeFileThresholdMb * 1024 * 1024;
        doc.IsLargeFileMode = byteSize >= thresholdBytes;
    }

    private void WireEditorEvents(Scintilla editor, TabDocument doc)
    {
        editor.AllowDrop = true;
        editor.DragEnter += OnFormDragEnter;
        editor.DragDrop += OnFormDragDrop;

        editor.TextChanged += (_, _) =>
        {
            if (_suppressEditorEvents)
            {
                return;
            }

            if (doc.IsUntitled && !doc.IsDirty)
            {
                doc.IsDirty = true;
                _tabStrip.RefreshTabs();
                UpdateWindowTitle();
            }

            var digits = doc.LastLineNumberDigits;
            ScintillaEditorFactory.UpdateLineNumberMarginWidthIfNeeded(editor, _settings.ShowLineNumbers, ref digits);
            doc.LastLineNumberDigits = digits;
            ScheduleDebouncedBackup(doc);
            UpdateStatusBar();
        };

        editor.SavePointLeft += (_, _) =>
        {
            if (_suppressEditorEvents)
            {
                return;
            }

            if (!doc.IsDirty)
            {
                doc.IsDirty = true;
                _tabStrip.RefreshTabs();
                UpdateWindowTitle();
            }
        };

        editor.SavePointReached += (_, _) =>
        {
            if (_suppressEditorEvents || doc.IsMissingOnDisk)
            {
                return;
            }

            if (doc.IsDirty)
            {
                doc.IsDirty = false;
                ScheduleDebouncedBackup(doc);
                _tabStrip.RefreshTabs();
                UpdateWindowTitle();
            }
        };

        editor.UpdateUI += (_, e) =>
        {
            if (_suppressEditorEvents || doc != ActiveTab)
            {
                return;
            }

            if ((e.Change & (UpdateChange.Selection | UpdateChange.Content)) != 0)
            {
                if (!doc.IsLargeFileMode)
                {
                    ScintillaEditorFactory.HighlightBraceMatch(editor);
                    _smartHighlightTimer.Stop();
                    _smartHighlightTimer.Start();
                }

                UpdateStatusBar();
            }
        };

        editor.ZoomChanged += (_, _) =>
        {
            if (_suppressEditorEvents || _suppressZoomSync)
            {
                return;
            }

            var zoom = Math.Clamp(editor.Zoom, -10, 20);
            _settings.EditorZoom = zoom;

            _suppressZoomSync = true;
            try
            {
                foreach (var tab in _workspace.Tabs)
                {
                    if (tab.Editor is null)
                    {
                        continue;
                    }

                    if (tab.Editor != editor && tab.Editor.Zoom != zoom)
                    {
                        tab.Editor.Zoom = zoom;
                    }

                    var tabDigits = tab.LastLineNumberDigits;
                    ScintillaEditorFactory.UpdateLineNumberMarginWidthIfNeeded(tab.Editor, _settings.ShowLineNumbers, ref tabDigits, force: true);
                    tab.LastLineNumberDigits = tabDigits;
                }
            }
            finally
            {
                _suppressZoomSync = false;
            }

            _zoomSaveTimer.Stop();
            _zoomSaveTimer.Start();

            if (doc == ActiveTab)
            {
                UpdateStatusBar();
            }
        };

        editor.MarginClick += (_, e) =>
        {
            if (e.Margin == ScintillaEditorFactory.BookmarkMargin)
            {
                var line = editor.LineFromPosition(e.Position);
                ScintillaEditorFactory.ToggleBookmark(editor, line);
            }
        };

        editor.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                ShowEditorContextMenu(editor, doc, e.Location);
            }
        };

        editor.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || (ModifierKeys & Keys.Control) == 0)
            {
                return;
            }

            var pos = editor.CharPositionFromPointClose(e.X, e.Y);
            if (pos < 0)
            {
                return;
            }

            var lineIdx = editor.LineFromPosition(pos);
            var lineObj = editor.Lines[lineIdx];
            var charOffset = editor.GetTextRange(lineObj.Position, Math.Max(0, pos - lineObj.Position)).Length;
            if (TextTransformService.TryExtractUrlAtOffset(lineObj.Text, charOffset, out var url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch
                {
                    // Ignore shell launch errors for malformed URLs
                }
            }
        };

        editor.CharAdded += (_, e) =>
        {
            if (_suppressEditorEvents || e.Char != '\n')
            {
                return;
            }

            // Auto-indent matching previous line's leading whitespace
            var curLine = editor.CurrentLine;
            if (curLine <= 0)
            {
                return;
            }

            var prevText = editor.Lines[curLine - 1].Text;
            var indentLen = 0;
            while (indentLen < prevText.Length && (prevText[indentLen] == ' ' || prevText[indentLen] == '\t'))
            {
                indentLen++;
            }

            if (indentLen > 0)
            {
                editor.InsertText(editor.CurrentPosition, prevText[..indentLen]);
                editor.GotoPosition(editor.CurrentPosition + indentLen);
            }
        };
    }

    private void CloseTabWithPromptIfDirty(int index)
    {
        if (index < 0 || index >= _workspace.Tabs.Count)
        {
            return;
        }

        var doc = _workspace.Tabs[index];
        if (doc.IsPinned)
        {
            return;
        }

        var contentSnapshot = GetTabText(doc);

        // Prompt ONLY when manually closing a single dirty tab (not when exiting the app)
        if (doc.IsDirty && !(doc.IsUntitled && string.IsNullOrEmpty(contentSnapshot)))
        {
            SwitchToTab(index);
            var result = MessageBox.Show(
                this,
                $"頁簽「{doc.Title}」尚未儲存，是否要儲存變更？",
                "MyNotepad",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1);

            if (result == DialogResult.Cancel)
            {
                return;
            }

            if (result == DialogResult.Yes)
            {
                if (!SaveTab(doc))
                {
                    return;
                }
            }
        }

        SyncTabCursorState(doc);
        _fileWatcher.Untrack(doc.FilePath);
        _sessionService.RecordClosedTab(doc, contentSnapshot, _workspace.ClosedTabs);

        if (doc.Editor is not null)
        {
            _editorContainer.Controls.Remove(doc.Editor);
            doc.Editor.Dispose();
            doc.Editor = null;
        }

        var nextIdx = _workspace.RemoveAt(index);

        if (nextIdx < 0)
        {
            CreateNewTab();
        }
        else
        {
            _tabStrip.SetTabs(_workspace.Tabs, nextIdx);
            SwitchToTab(nextIdx);
        }

        PersistSessionMetadata();
    }

    private void ReopenLastClosedTab()
    {
        var (record, content) = _sessionService.PopClosedTab(_workspace.ClosedTabs);
        if (record is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(record.FilePath) && !record.HasTrashBackup && File.Exists(record.FilePath))
        {
            OpenFileInTab(record.FilePath);
            if (ActiveTab?.Editor is not null)
            {
                ActiveTab.Editor.GotoPosition(Math.Clamp(record.CaretPosition, 0, ActiveTab.Editor.TextLength));
            }

            return;
        }

        var doc = new TabDocument
        {
            Title = record.Title,
            FilePath = record.FilePath,
            IsDirty = record.WasDirty || string.IsNullOrEmpty(record.FilePath),
            EncodingName = record.EncodingName,
            EolMode = record.EolMode,
            LanguageId = record.LanguageId,
            CaretPosition = record.CaretPosition,
            FirstVisibleLine = record.FirstVisibleLine
        };

        var idx = _workspace.AddTab(doc);
        _tabStrip.SetTabs(_workspace.Tabs, idx);
        SwitchToTab(idx, content ?? string.Empty);

        if (doc.IsUntitled || doc.IsDirty)
        {
            ScheduleDebouncedBackup(doc);
        }

        PersistSessionMetadata();
    }

    private void ReorderTab(int fromIndex, int toIndex)
    {
        if (!_workspace.Reorder(fromIndex, toIndex))
        {
            return;
        }

        _tabStrip.SetTabs(_workspace.Tabs, _workspace.ActiveTabIndex);
        PersistSessionMetadata();
    }

    private void ShowTabContextMenu(int index, Point location)
    {
        if (index < 0 || index >= _workspace.Tabs.Count)
        {
            return;
        }

        var doc = _workspace.Tabs[index];
        var menu = CreateThemedContextMenu();

        menu.Items.Add(doc.IsPinned ? "解除釘選頁簽" : "釘選頁簽", null, (_, _) => TogglePinTab(index));
        if (doc.IsUntitled)
        {
            menu.Items.Add("重新命名暫存頁簽...", null, (_, _) => RenameTab(index));
        }

        menu.Items.Add(new ToolStripSeparator());

        var closeItem = new ToolStripMenuItem("關閉頁簽 (Ctrl+W)", null, (_, _) => CloseTabWithPromptIfDirty(index))
        {
            Enabled = !doc.IsPinned
        };
        menu.Items.Add(closeItem);
        menu.Items.Add("關閉其他頁簽", null, (_, _) => CloseOtherTabs(index));
        menu.Items.Add("關閉右側全部頁簽", null, (_, _) => CloseTabsToRight(index));
        menu.Items.Add(new ToolStripSeparator());

        var copyPathItem = new ToolStripMenuItem("複製完整路徑", null, (_, _) =>
        {
            if (!string.IsNullOrEmpty(doc.FilePath))
            {
                Clipboard.SetText(doc.FilePath);
            }
        })
        {
            Enabled = !string.IsNullOrEmpty(doc.FilePath)
        };

        var openFolderItem = new ToolStripMenuItem("在檔案總管中開啟資料夾", null, (_, _) =>
        {
            if (!string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
            {
                Process.Start("explorer.exe", $"/select,\"{doc.FilePath}\"");
            }
        })
        {
            Enabled = !string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath)
        };

        menu.Items.Add(copyPathItem);
        menu.Items.Add(openFolderItem);
        ShowTransientContextMenu(menu, _tabStrip, location);
    }

    private void TogglePinTab(int index)
    {
        if (!_workspace.TogglePin(index))
        {
            return;
        }

        _tabStrip.SetTabs(_workspace.Tabs, _workspace.ActiveTabIndex);
        PersistSessionMetadata();
    }

    private void RenameTab(int index)
    {
        if (index < 0 || index >= _workspace.Tabs.Count)
        {
            return;
        }

        var doc = _workspace.Tabs[index];
        if (!doc.IsUntitled)
        {
            return;
        }

        using var dlg = new RenameTabDialog(doc.Title, _palette, _settings.UiScalePercent);
        if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dlg.TabTitle))
        {
            return;
        }

        doc.Title = dlg.TabTitle;
        _tabStrip.RefreshTabs();
        UpdateWindowTitle();
        PersistSessionMetadata();
    }

    private void ShowTabListMenu(Point location)
    {
        var menu = CreateThemedContextMenu();
        menu.Items.Add(CreateMenuItem("快速切換...", Keys.Control | Keys.P, ShowQuickSwitcherDialog));
        menu.Items.Add(new ToolStripSeparator());

        for (var i = 0; i < _workspace.Tabs.Count; i++)
        {
            var tabIdx = i;
            var tab = _workspace.Tabs[i];
            var prefix = tab.IsPinned ? "[釘選] " : string.Empty;
            var dirtyMark = tab.IsDirty ? "● " : string.Empty;
            var label = $"{prefix}{dirtyMark}{tab.Title}".Replace("&", "&&");
            var item = new ToolStripMenuItem(label, null, (_, _) => SwitchToTab(tabIdx))
            {
                Checked = tabIdx == _workspace.ActiveTabIndex,
                ToolTipText = string.IsNullOrEmpty(tab.FilePath) ? tab.Title : tab.FilePath
            };
            menu.Items.Add(item);
        }

        ShowTransientContextMenu(menu, _tabStrip, location);
    }

    private void CloseOtherTabs(int keepIndex)
    {
        if (keepIndex < 0 || keepIndex >= _workspace.Tabs.Count)
        {
            return;
        }

        var keepDoc = _workspace.Tabs[keepIndex];
        for (var i = _workspace.Tabs.Count - 1; i >= 0; i--)
        {
            if (_workspace.Tabs[i] != keepDoc && !_workspace.Tabs[i].IsPinned)
            {
                CloseTabWithPromptIfDirty(i);
            }
        }
    }

    private void CloseTabsToRight(int pivotIndex)
    {
        for (var i = _workspace.Tabs.Count - 1; i > pivotIndex; i--)
        {
            if (!_workspace.Tabs[i].IsPinned)
            {
                CloseTabWithPromptIfDirty(i);
            }
        }
    }

    #endregion

    #region File Open / Save / Reload / Single-Instance

    private void OpenFilesDialog()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "開啟檔案",
            Multiselect = true,
            Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt;*.log;*.md)|*.txt;*.log;*.md|程式碼 (*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml)|*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml"
        };

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            foreach (var file in ofd.FileNames)
            {
                OpenFileInTab(file);
            }
        }
    }

    private void OpenFileInTab(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var fullPath = Path.GetFullPath(filePath);

        // Focus existing tab if already open
        var existingIdx = _workspace.FindByFilePath(fullPath);

        if (existingIdx >= 0)
        {
            SwitchToTab(existingIdx);
            return;
        }

        if (!File.Exists(fullPath))
        {
            var createResult = MessageBox.Show(
                this,
                $"檔案不存在：\n{fullPath}\n\n要建立新檔案嗎？",
                "MyNotepad",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (createResult != DialogResult.Yes)
            {
                return;
            }

            var newDoc = new TabDocument
            {
                Title = Path.GetFileName(fullPath),
                FilePath = fullPath,
                IsDirty = true,
                LanguageId = LanguageService.DetectFromFilePath(fullPath)
            };
            AddOrReuseInitialEmptyTab(newDoc, string.Empty);
            ScheduleDebouncedBackup(newDoc);
            return;
        }

        var info = new FileInfo(fullPath);
        var doc = new TabDocument
        {
            Title = info.Name,
            FilePath = fullPath,
            IsDirty = false,
            LanguageId = LanguageService.DetectFromFilePath(fullPath),
            OriginalFileLastWriteUtc = info.LastWriteTimeUtc
        };

        AddOrReuseInitialEmptyTab(doc, overrideContent: null);
        RecordRecentFile(fullPath);
        PersistSessionMetadata();
    }

    private void AddOrReuseInitialEmptyTab(TabDocument newDoc, string? overrideContent)
    {
        // If there is only 1 pristine empty untitled tab, replace it cleanly
        if (_workspace.TryReplaceSingleEmptyTab(newDoc, t => string.IsNullOrEmpty(GetTabText(t)), out var old) && old is not null)
        {
            _backupCoordinator.EnqueueDeleteBackup(old.Id);
            if (old.Editor is not null)
            {
                _editorContainer.Controls.Remove(old.Editor);
                old.Editor.Dispose();
            }

            _tabStrip.SetTabs(_workspace.Tabs, 0);
            SwitchToTab(0, overrideContent);
            return;
        }

        var idx = _workspace.AddTab(newDoc);
        _tabStrip.SetTabs(_workspace.Tabs, idx);
        SwitchToTab(idx, overrideContent);
    }

    private bool SaveTab(TabDocument? doc, bool forceSaveAs = false)
    {
        if (doc is null)
        {
            return false;
        }

        var targetPath = doc.FilePath;
        if (forceSaveAs || string.IsNullOrEmpty(targetPath))
        {
            using var sfd = new SaveFileDialog
            {
                Title = "儲存檔案",
                FileName = doc.Title,
                Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt)|*.txt|JSON (*.json)|*.json|Markdown (*.md)|*.md"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return false;
            }

            targetPath = sfd.FileName;
        }

        try
        {
            var previousPath = doc.FilePath;
            var content = GetTabText(doc);
            EncodingService.WriteFile(targetPath, content, doc.EncodingName);

            doc.FilePath = targetPath;
            doc.Title = Path.GetFileName(targetPath);
            doc.IsDirty = false;
            doc.IsMissingOnDisk = false;
            doc.HasBackup = false;
            doc.NeedsBackupFlush = false;
            doc.Editor?.SetSavePoint();
            _fileWatcher.MarkSynced(doc);
            _backupCoordinator.EnqueueDeleteBackup(doc.Id);
            if (_externalChangeBar.TargetTabId == doc.Id)
            {
                _externalChangeBar.Clear();
            }

            // Auto-detect syntax from extension when path/extension changes or was Plain Text
            var pathChanged = !string.Equals(previousPath, targetPath, StringComparison.OrdinalIgnoreCase);
            if (pathChanged || doc.LanguageId == "text")
            {
                var detected = LanguageService.DetectFromFilePath(targetPath);
                if (!string.Equals(detected, doc.LanguageId, StringComparison.OrdinalIgnoreCase))
                {
                    doc.LanguageId = detected;
                    if (doc.Editor is not null)
                    {
                        ScintillaEditorFactory.ApplySettings(doc.Editor, _settings, _palette, doc);
                    }
                }
            }

            _tabStrip.RefreshTabs();
            UpdateWindowTitle();
            UpdateStatusBar();
            RecordRecentFile(targetPath);
            PersistSessionMetadata();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"儲存失敗：{ex.Message}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void SaveAllTabs()
    {
        foreach (var tab in _workspace.Tabs.ToList())
        {
            if (tab.IsDirty)
            {
                SaveTab(tab);
            }
        }
    }

    private void ReloadActiveTabFromDisk()
    {
        var doc = ActiveTab;
        if (doc is null || string.IsNullOrEmpty(doc.FilePath) || !File.Exists(doc.FilePath))
        {
            return;
        }

        if (doc.IsDirty)
        {
            var res = MessageBox.Show(
                this,
                $"「{doc.Title}」有未儲存的修改，重新載入將會遺失目前變更，確定要繼續？",
                "重新載入",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res != DialogResult.Yes)
            {
                return;
            }
        }

        var decoded = EncodingService.ReadFile(doc.FilePath);
        doc.EncodingName = decoded.EncodingName;
        doc.EolMode = decoded.EolMode;
        doc.IsDirty = false;
        doc.HasBackup = false;
        doc.NeedsBackupFlush = false;
        _fileWatcher.MarkSynced(doc);
        _sessionService.DeleteBackup(doc.Id);

        if (doc.Editor is not null)
        {
            _suppressEditorEvents = true;
            try
            {
                var pos = doc.Editor.CurrentPosition;
                doc.Editor.Text = decoded.Content;
                doc.Editor.EmptyUndoBuffer();
                doc.Editor.SetSavePoint();
                doc.Editor.GotoPosition(Math.Clamp(pos, 0, doc.Editor.TextLength));
            }
            finally
            {
                _suppressEditorEvents = false;
            }
        }

        _tabStrip.RefreshTabs();
        UpdateWindowTitle();
        UpdateStatusBar();
    }

    private void CheckActiveFileExternalChanges()
    {
        var doc = ActiveTab;
        if (doc is null || !_fileWatcher.HasExternalModification(doc))
        {
            return;
        }

        if (doc.IsMissingOnDisk)
        {
            doc.IsDirty = true;
            doc.IsMonitoring = false;
            UpdateMonitorTimerState();
            _tabStrip.RefreshTabs();
            _externalChangeBar.ShowMissingOnDisk(doc.Id, doc.Title);
            return;
        }

        if (doc.IsMonitoring && !doc.IsDirty)
        {
            ReloadActiveTabFromDisk(scrollToEnd: true);
            return;
        }

        _externalChangeBar.ShowExternalModification(doc.Id, doc.Title, doc.IsMonitoring);
    }

    private void ReloadActiveTabFromDisk(bool scrollToEnd)
    {
        ReloadActiveTabFromDisk();
        if (scrollToEnd && ActiveTab?.Editor is { } editor && editor.Lines.Count > 0)
        {
            editor.Lines[editor.Lines.Count - 1].Goto();
            editor.ScrollCaret();
        }
    }

    private void SetActiveTabMonitoring(bool enabled)
    {
        var doc = ActiveTab;
        if (doc is null || string.IsNullOrEmpty(doc.FilePath))
        {
            return;
        }

        doc.IsMonitoring = enabled;
        UpdateMonitorTimerState();
        if (enabled)
        {
            if (!doc.IsDirty && File.Exists(doc.FilePath))
            {
                ReloadActiveTabFromDisk(scrollToEnd: true);
            }
            else if (doc.Editor is { } ed && ed.Lines.Count > 0)
            {
                ed.Lines[ed.Lines.Count - 1].Goto();
                ed.ScrollCaret();
            }
        }

        UpdateStatusBar();
    }

    private void UpdateMonitorTimerState()
    {
        var active = ActiveTab;
        var shouldRun = active is not null && active.IsMonitoring && !string.IsNullOrEmpty(active.FilePath);
        _monitorFileMenuItem.Checked = shouldRun;
        _monitorFileMenuItem.Enabled = active is not null && !string.IsNullOrEmpty(active.FilePath);

        if (shouldRun)
        {
            if (!_monitorTimer.Enabled)
            {
                _monitorTimer.Start();
            }
        }
        else if (_monitorTimer.Enabled)
        {
            _monitorTimer.Stop();
        }
    }

    private void PollMonitoredActiveTab()
    {
        var doc = ActiveTab;
        if (doc is null || !doc.IsMonitoring || string.IsNullOrEmpty(doc.FilePath))
        {
            UpdateMonitorTimerState();
            return;
        }

        if (doc.IsDirty)
        {
            return;
        }

        if (_fileWatcher.HasExternalModification(doc))
        {
            if (doc.IsMissingOnDisk)
            {
                doc.IsDirty = true;
                doc.IsMonitoring = false;
                UpdateMonitorTimerState();
                _tabStrip.RefreshTabs();
                _externalChangeBar.ShowMissingOnDisk(doc.Id, doc.Title);
                return;
            }

            ReloadActiveTabFromDisk(scrollToEnd: true);
        }
    }

    private void SetResultsPanelVisible(bool visible)
    {
        _resultsPanel.Visible = visible;
        _resultsSplitter.Visible = visible;
    }

    private void HandleExternalLaunchRequest(LaunchRequest req, bool activateWindow = true)
    {
        foreach (var path in req.FilePaths)
        {
            OpenFileInTab(path);
        }

        if (req.GoToLine is int line && ActiveTab?.Editor is not null)
        {
            var zeroBased = Math.Clamp(line - 1, 0, Math.Max(0, ActiveTab.Editor.Lines.Count - 1));
            ActiveTab.Editor.Lines[zeroBased].Goto();
            ActiveTab.Editor.ScrollCaret();
        }

        if (activateWindow)
        {
            BringWindowToForeground();
        }
    }

    private void BringWindowToForeground()
    {
        if (!Visible)
        {
            Show();
        }

        if (IsIconic(Handle) || WindowState == FormWindowState.Minimized)
        {
            // SW_RESTORE restores minimized window back to its previous state (Normal or Maximized)
            ShowWindow(Handle, SwRestore);
        }

        Activate();
        BringToFront();
        SetForegroundWindow(Handle);

        if (GetForegroundWindow() != Handle)
        {
            var foregroundHwnd = GetForegroundWindow();
            var foregroundThreadId = foregroundHwnd != IntPtr.Zero
                ? GetWindowThreadProcessId(foregroundHwnd, out _)
                : 0;
            var currentThreadId = GetCurrentThreadId();

            if (foregroundThreadId != 0 && foregroundThreadId != currentThreadId)
            {
                var attached = false;
                try
                {
                    attached = AttachThreadInput(foregroundThreadId, currentThreadId, true);
                    BringWindowToTop(Handle);
                    SetForegroundWindow(Handle);
                }
                finally
                {
                    if (attached)
                    {
                        AttachThreadInput(foregroundThreadId, currentThreadId, false);
                    }
                }
            }
            else
            {
                BringWindowToTop(Handle);
                SetForegroundWindow(Handle);
            }
        }

        ActiveTab?.Editor?.Focus();
    }

    private void OnFormDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private void OnFormDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files)
            {
                if (File.Exists(f))
                {
                    OpenFileInTab(f);
                }
            }
        }
    }

    #endregion

    #region Find / Replace / GoTo / Edit Helpers

    private void ShowFindDialog(bool focusReplace)
    {
        if (_findDialog is null || _findDialog.IsDisposed)
        {
            _findDialog = new FindReplaceDialog(_palette, _settings.FindHistory, _settings.ReplaceHistory, _settings.UiScalePercent);
            _findDialog.FindNextRequested += FindNext;
            _findDialog.FindPreviousRequested += FindPrevious;
            _findDialog.ReplaceRequested += ReplaceCurrent;
            _findDialog.ReplaceAllRequested += ReplaceAll;
            _findDialog.FindAllRequested += FindAll;
            _findDialog.MarkAllRequested += MarkAll;
            _findDialog.ClearMarksRequested += ClearMarks;
            _findDialog.Location = new Point(Left + Math.Max(20, Width - _findDialog.Width - 40), Top + 90);
        }

        var selected = ActiveTab?.Editor?.SelectedText;
        var hasMultiLineSel = !string.IsNullOrEmpty(selected) && (selected.Contains('\n') || selected.Contains('\r'));
        if (!_findDialog.Visible)
        {
            _findDialog.Show(this);
        }
        else
        {
            _findDialog.BringToFront();
        }

        _findDialog.FocusFind(selected, focusReplace, hasMultiLineSel);
    }

    private void RecordSearchInputs(string? findPattern, string? replaceText = null)
    {
        var changed = false;
        if (!string.IsNullOrEmpty(findPattern))
        {
            SessionService.RecordSearchHistory(_settings.FindHistory, findPattern);
            _findDialog?.RecordFindHistory(findPattern);
            changed = true;
        }

        if (!string.IsNullOrEmpty(replaceText))
        {
            SessionService.RecordSearchHistory(_settings.ReplaceHistory, replaceText);
            _findDialog?.RecordReplaceHistory(replaceText);
            changed = true;
        }

        if (changed)
        {
            _backupCoordinator.EnqueueSaveSettings(_settings);
        }
    }

    private static string FormatNavigationStatus(FindNavigationResult result, string fallbackFoundMessage)
    {
        if (!result.Found)
        {
            return "找不到符合項目。";
        }

        if (result.TotalCount > 0 && result.CurrentIndex > 0)
        {
            return $"第 {result.CurrentIndex:N0} / {result.TotalCount:N0} 筆符合項目。";
        }

        return fallbackFoundMessage;
    }

    private void FindNext(SearchOptions options)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern);

        try
        {
            var result = _searchCoordinator.FindNext(editor, options);
            _findDialog?.SetStatus(FormatNavigationStatus(result, "已找到符合項目。"));
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void FindPrevious(SearchOptions options)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern);

        try
        {
            var result = _searchCoordinator.FindPrevious(editor, options);
            _findDialog?.SetStatus(FormatNavigationStatus(result, "已找到上一個符合項目。"));
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ReplaceCurrent(SearchOptions options, string replacement)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern, replacement);

        try
        {
            var result = _searchCoordinator.ReplaceCurrentAndFindNext(editor, options, replacement);
            _findDialog?.SetStatus(FormatNavigationStatus(result, "已取代並跳至下一筆符合項目。"));
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ReplaceAll(SearchOptions options, string replacement, bool allOpenTabs, bool inSelection)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern, replacement);

        try
        {
            if (inSelection && !allOpenTabs)
            {
                var editor = ActiveTab?.Editor;
                if (editor is null || editor.SelectionStart == editor.SelectionEnd)
                {
                    _findDialog?.SetStatus("請先在編輯器中選取要取代的範圍。");
                    return;
                }

                var count = _searchCoordinator.ReplaceInSelection(editor, options, replacement);
                _findDialog?.SetStatus($"已在選取範圍內取代 {count:N0} 筆。");
                return;
            }

            IReadOnlyList<TabDocument> targets = allOpenTabs
                ? _workspace.Tabs
                : (ActiveTab is not null ? [ActiveTab] : []);

            var (totalCount, touchedTabs) = _searchCoordinator.ReplaceAll(
                targets,
                options,
                replacement,
                GetTabText,
                EnsureEditorMaterialized);

            _findDialog?.SetStatus($"已取代 {totalCount:N0} 筆（涵蓋 {touchedTabs} 個頁簽）。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void FindAll(SearchOptions options, bool allOpenTabs)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern);

        try
        {
            IReadOnlyList<TabDocument> targets = allOpenTabs
                ? _workspace.Tabs
                : (ActiveTab is not null ? [ActiveTab] : []);

            var allMatches = _searchCoordinator.FindAll(targets, options, GetTabText);
            _resultsPanel.ShowResults(options.Pattern, allMatches);
            SetResultsPanelVisible(true);
            _findDialog?.SetStatus($"共找到 {allMatches.Count:N0} 筆結果。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void MarkAll(SearchOptions options)
    {
        var doc = ActiveTab;
        var editor = doc?.Editor;
        if (doc is null || editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        RecordSearchInputs(options.Pattern);

        try
        {
            var count = _searchCoordinator.MarkAll(doc, editor, options);
            _findDialog?.SetStatus($"已標記 {count:N0} 筆符合項目。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ClearMarks()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        _searchCoordinator.ClearMarks(editor);
        _findDialog?.SetStatus("已清除標記。");
    }

    private void JumpToSearchMatch(SearchMatch match)
    {
        var idx = _workspace.FindById(match.TabId);
        if (idx < 0)
        {
            return;
        }

        SwitchToTab(idx);
        var editor = _workspace.Tabs[idx].Editor;
        if (editor is null)
        {
            return;
        }

        _searchCoordinator.SelectCharRange(editor, editor.Text, match.CharIndex, match.Length);
        editor.Focus();
    }

    private void ShowGoToLineDialog()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        using var dlg = new GoToLineDialog(editor.CurrentLine + 1, editor.Lines.Count, _palette, _settings.UiScalePercent);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            var zeroLine = Math.Clamp(dlg.TargetLine - 1, 0, Math.Max(0, editor.Lines.Count - 1));
            editor.Lines[zeroLine].Goto();
            editor.ScrollCaret();
            editor.Focus();
        }
    }

    private void DuplicateCurrentLine()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        editor.ExecuteCmd(Command.LineDuplicate);
    }

    private void DeleteCurrentLine()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        editor.ExecuteCmd(Command.LineDelete);
    }

    private void ToggleLineComment()
    {
        var doc = ActiveTab;
        var editor = doc?.Editor;
        if (doc is null || editor is null)
        {
            return;
        }

        var selStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var selEnd = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        var startLine = editor.LineFromPosition(selStart);
        var endLine = editor.LineFromPosition(selEnd);
        if (selEnd > selStart && endLine > startLine && selEnd == editor.Lines[endLine].Position)
        {
            endLine--;
        }

        var rangeStart = editor.Lines[startLine].Position;
        var rangeEnd = editor.Lines[endLine].EndPosition;
        var original = editor.GetTextRange(rangeStart, rangeEnd - rangeStart);
        var prefix = LanguageService.GetLineCommentPrefix(doc.LanguageId);
        var toggled = TextTransformService.ToggleLineComments(original, prefix);
        if (string.Equals(original, toggled, StringComparison.Ordinal))
        {
            return;
        }

        editor.BeginUndoAction();
        try
        {
            editor.TargetStart = rangeStart;
            editor.TargetEnd = rangeEnd;
            editor.ReplaceTarget(toggled);
            if (selEnd > selStart)
            {
                var newEnd = rangeStart + System.Text.Encoding.UTF8.GetByteCount(toggled);
                editor.SetSelection(newEnd, rangeStart);
            }
        }
        finally
        {
            editor.EndUndoAction();
        }
    }

    private void SelectNextOccurrence()
    {
        if (ActiveTab?.Editor is { } editor)
        {
            ScintillaEditorFactory.SelectNextOccurrence(editor);
        }
    }

    private void SelectAllOccurrences()
    {
        if (ActiveTab?.Editor is { } editor)
        {
            ScintillaEditorFactory.SelectAllOccurrences(editor);
        }
    }

    private void MoveCurrentLine(bool up)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        var lineIdx = editor.CurrentLine;
        if (up && lineIdx <= 0)
        {
            return;
        }

        if (!up && lineIdx >= editor.Lines.Count - 1)
        {
            return;
        }

        var swapIdx = up ? lineIdx - 1 : lineIdx + 1;
        var eol = ActiveTab?.EolMode switch { "LF" => "\n", "CR" => "\r", _ => "\r\n" };
        var lineA = editor.Lines[lineIdx].Text.TrimEnd('\r', '\n');
        var lineB = editor.Lines[swapIdx].Text.TrimEnd('\r', '\n');

        var topIdx = Math.Min(lineIdx, swapIdx);
        var bottomIdx = Math.Max(lineIdx, swapIdx);
        var start = editor.Lines[topIdx].Position;
        var end = editor.Lines[bottomIdx].EndPosition;
        var hasTrailingEol = editor.Lines[bottomIdx].Text.EndsWith('\n') || editor.Lines[bottomIdx].Text.EndsWith('\r');

        var replacement = up
            ? $"{lineA}{eol}{lineB}{(hasTrailingEol ? eol : string.Empty)}"
            : $"{lineB}{eol}{lineA}{(hasTrailingEol ? eol : string.Empty)}";

        editor.BeginUndoAction();
        editor.TargetStart = start;
        editor.TargetEnd = end;
        editor.ReplaceTarget(replacement);
        editor.Lines[swapIdx].Goto();
        editor.EndUndoAction();
    }

    private void TransformSelectionCase(bool upper)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(editor.SelectedText))
        {
            return;
        }

        var sel = editor.SelectedText;
        editor.ReplaceSelection(upper ? sel.ToUpperInvariant() : sel.ToLowerInvariant());
    }

    private delegate bool TryTextTransform(string input, out string output, out string? error);

    private void ApplyTextTransform(Func<string, string> transform)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        var hasSelection = editor.SelectionStart != editor.SelectionEnd;
        var source = hasSelection ? editor.SelectedText : editor.Text;
        var transformed = transform(source);
        if (string.Equals(source, transformed, StringComparison.Ordinal))
        {
            return;
        }

        editor.BeginUndoAction();
        try
        {
            if (hasSelection)
            {
                editor.ReplaceSelection(transformed);
            }
            else
            {
                editor.TargetStart = 0;
                editor.TargetEnd = editor.TextLength;
                editor.ReplaceTarget(transformed);
            }
        }
        finally
        {
            editor.EndUndoAction();
        }
    }

    private void ApplyFallibleTextTransform(TryTextTransform transform, string formatName)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        var hasSelection = editor.SelectionStart != editor.SelectionEnd;
        var source = hasSelection ? editor.SelectedText : editor.Text;
        if (!transform(source, out var transformed, out var error))
        {
            MessageBox.Show(
                this,
                $"{formatName} 格式有誤，無法處理：\n{error}",
                "MyNotepad",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (string.Equals(source, transformed, StringComparison.Ordinal))
        {
            return;
        }

        editor.BeginUndoAction();
        try
        {
            if (hasSelection)
            {
                editor.ReplaceSelection(transformed);
            }
            else
            {
                editor.TargetStart = 0;
                editor.TargetEnd = editor.TextLength;
                editor.ReplaceTarget(transformed);
            }
        }
        finally
        {
            editor.EndUndoAction();
        }
    }

    private void ShowQuickSwitcherDialog()
    {
        var items = new List<QuickSwitcherItem>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < _workspace.Tabs.Count; i++)
        {
            var tab = _workspace.Tabs[i];
            if (!string.IsNullOrEmpty(tab.FilePath))
            {
                seenPaths.Add(tab.FilePath);
            }

            var badge = tab.IsPinned ? "已釘選" : (i == _workspace.ActiveTabIndex ? "目前頁簽" : "頁簽");
            var title = tab.IsDirty ? $"● {tab.Title}" : tab.Title;
            var subtitle = string.IsNullOrEmpty(tab.FilePath) ? "暫存頁簽" : tab.FilePath;
            items.Add(new QuickSwitcherItem(QuickSwitcherItemKind.OpenTab, title, subtitle, badge, OpenTabIndex: i, FilePath: tab.FilePath));
        }

        foreach (var link in _settings.FavoriteFileLinks)
        {
            if (seenPaths.Add(link.FilePath))
            {
                items.Add(new QuickSwitcherItem(
                    QuickSwitcherItemKind.FavoriteLink,
                    link.GetDisplayName(),
                    link.FilePath,
                    "常用",
                    FilePath: link.FilePath));
            }
        }

        foreach (var recent in _settings.RecentFiles)
        {
            if (seenPaths.Add(recent))
            {
                items.Add(new QuickSwitcherItem(
                    QuickSwitcherItemKind.RecentFile,
                    Path.GetFileName(recent),
                    recent,
                    "最近",
                    FilePath: recent));
            }
        }

        using var dlg = new QuickSwitcherDialog(items, _palette, _settings.UiScalePercent);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedItem is null)
        {
            return;
        }

        if (dlg.SelectedItem.OpenTabIndex.HasValue)
        {
            SwitchToTab(dlg.SelectedItem.OpenTabIndex.Value);
        }
        else if (!string.IsNullOrEmpty(dlg.SelectedItem.FilePath))
        {
            OpenFileInTab(dlg.SelectedItem.FilePath);
        }
    }

    #endregion

    #region Theme, Settings, Encoding, EOL & Language

    private void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBack;
        ForeColor = palette.TextPrimary;

        var renderer = ThemeService.CreateToolStripRenderer(palette);
        _menuStrip.Renderer = renderer;
        _menuStrip.BackColor = palette.SurfaceBack;
        _menuStrip.ForeColor = palette.TextPrimary;

        _toolStrip.Renderer = renderer;
        _toolStrip.BackColor = palette.SurfaceBack;
        _toolStrip.ForeColor = palette.TextPrimary;

        _statusStrip.Renderer = renderer;
        _statusStrip.BackColor = palette.SurfaceBack;
        _statusStrip.ForeColor = palette.TextPrimary;

        _tabStrip.ApplyTheme(palette);
        _externalChangeBar.ApplyTheme(palette);
        _resultsSplitter.BackColor = palette.BorderColor;
        _resultsPanel.ApplyTheme(palette);
        _editorContainer.BackColor = palette.EditorBack;
        _findDialog?.ApplyTheme(palette);

        foreach (var tab in _workspace.Tabs)
        {
            if (tab.Editor is not null)
            {
                ScintillaEditorFactory.ApplySettings(tab.Editor, _settings, palette, tab);
            }
        }

        if (IsHandleCreated)
        {
            ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
        }

        RefreshToolbarIcons(palette);
    }

    private void SetDisplayMode(string displayMode)
    {
        _settings.DisplayMode = displayMode;
        ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor));
        _backupCoordinator.EnqueueSaveSettings(_settings);
    }

    private void SetThemeColor(string themeColorId)
    {
        _settings.ThemeColor = themeColorId;
        ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor));
        _backupCoordinator.EnqueueSaveSettings(_settings);
    }

    private void SetUiScalePercent(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        if (_settings.UiScalePercent == normalized)
        {
            return;
        }

        _settings.UiScalePercent = normalized;
        ApplyUiScale(normalized);
        _backupCoordinator.EnqueueSaveSettings(_settings);
    }

    private void ApplyUiScale(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        var uiFontSize = UiScaleService.ScaleFontSize(9f, normalized);

        SuspendLayout();
        try
        {
            UiScaleService.ReplaceFont(this, new Font("Segoe UI", uiFontSize), ref _ownedUiFont);
            UiScaleService.ReplaceFont(_menuStrip, new Font("Segoe UI", uiFontSize), ref _ownedMenuFont);
            UiScaleService.ReplaceFont(_toolStrip, new Font("Segoe UI", uiFontSize), ref _ownedToolStripFont);
            UiScaleService.ReplaceFont(_statusStrip, new Font("Segoe UI", uiFontSize), ref _ownedStatusFont);

            ApplyUiScaleToToolStrip(normalized);
            RefreshToolbarIcons(_palette);

            _tabStrip.SetUiScale(normalized);
            _externalChangeBar.SetUiScale(normalized);
            _resultsPanel.SetUiScale(normalized);
            _resultsSplitter.Height = Math.Max(4, UiScaleService.ScaleInt(4, normalized));

            _statusPos.Width = UiScaleService.ScaleInt(220, normalized);
            _statusEol.Width = UiScaleService.ScaleInt(64, normalized);
            _statusEncoding.Width = UiScaleService.ScaleInt(96, normalized);
            _statusLanguage.Width = UiScaleService.ScaleInt(110, normalized);
            _statusZoom.Width = UiScaleService.ScaleInt(54, normalized);

            if (_findDialog is { IsDisposed: false })
            {
                _findDialog.ApplyUiScale(normalized);
            }

            UpdateUiScaleMenuChecks();
        }
        finally
        {
            ResumeLayout(performLayout: true);
        }
    }

    private void ApplySettingsToAllEditors()
    {
        foreach (var tab in _workspace.Tabs)
        {
            if (tab.Editor is not null)
            {
                tab.LastLineNumberDigits = 0;
                ScintillaEditorFactory.ApplySettings(tab.Editor, _settings, _palette, tab);
            }
        }

        _backupCoordinator.EnqueueSaveSettings(_settings);
        UpdateStatusBar();
    }

    private void SetActiveTabEncoding(string encodingName, bool reloadFromDisk)
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        if (reloadFromDisk && !string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
        {
            var bytes = File.ReadAllBytes(doc.FilePath);
            var encoding = EncodingService.GetEncodingByName(encodingName);
            var content = encoding.GetString(bytes);
            if (content.Length > 0 && content[0] == '\uFEFF')
            {
                content = content[1..];
            }

            doc.EncodingName = encodingName;
            doc.IsDirty = false;
            if (doc.Editor is not null)
            {
                _suppressEditorEvents = true;
                try
                {
                    doc.Editor.Text = content;
                    doc.Editor.EmptyUndoBuffer();
                    doc.Editor.SetSavePoint();
                }
                finally
                {
                    _suppressEditorEvents = false;
                }
            }
        }
        else
        {
            doc.EncodingName = encodingName;
            doc.IsDirty = true;
            ScheduleDebouncedBackup(doc);
        }

        _tabStrip.RefreshTabs();
        UpdateStatusBar();
    }

    private void SetActiveTabEol(string eolMode)
    {
        var doc = ActiveTab;
        if (doc is null || doc.Editor is null)
        {
            return;
        }

        doc.EolMode = eolMode;
        var scEol = eolMode switch { "LF" => Eol.Lf, "CR" => Eol.Cr, _ => Eol.CrLf };
        doc.Editor.EolMode = scEol;
        doc.Editor.ConvertEols(scEol);
        doc.IsDirty = true;
        ScheduleDebouncedBackup(doc);
        _tabStrip.RefreshTabs();
        UpdateStatusBar();
    }

    private void SetActiveTabLanguage(string languageId)
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        doc.LanguageId = languageId;
        if (doc.Editor is not null)
        {
            ScintillaEditorFactory.ApplySettings(doc.Editor, _settings, _palette, doc);
        }

        UpdateStatusBar();
        UpdateLanguageMenuChecks();
        PersistSessionMetadata();
    }

    private void ChooseFontDialog()
    {
        using var initialFont = new Font(_settings.FontFamily, _settings.FontSize);
        using var fd = new FontDialog
        {
            Font = initialFont,
            FixedPitchOnly = false,
            ShowEffects = false
        };

        if (fd.ShowDialog(this) == DialogResult.OK)
        {
            _settings.FontFamily = fd.Font.FontFamily.Name;
            _settings.FontSize = fd.Font.Size;
            _settings.EditorZoom = 0;
            ApplySettingsToAllEditors();
        }
    }

    private void ShowPreferencesDialog(int initialCategoryIndex = 0)
    {
        var isRegistered = _explorerContextMenu.IsRegistered();
        var isPathMismatch = isRegistered && !_explorerContextMenu.IsRegisteredForExecutable();

        using var dlg = new PreferencesDialog(
            _settings,
            _palette,
            initialCategoryIndex,
            isRegistered,
            isPathMismatch,
            _settings.UiScalePercent);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _settings.FavoriteFileLinks = SessionService.SanitizeFavoriteFileLinks(dlg.FavoriteFileLinks);
        _settings.TabWidth = dlg.TabWidth;
        _settings.UseSpacesForTabs = dlg.UseSpacesForTabs;
        _settings.LargeFileThresholdMb = dlg.LargeFileThresholdMb;
        var themeChanged = !_settings.DisplayMode.Equals(dlg.DisplayMode, StringComparison.OrdinalIgnoreCase)
            || !ThemeService.GetColorOption(_settings.ThemeColor).Id.Equals(dlg.ThemeColor, StringComparison.OrdinalIgnoreCase);
        var uiScaleChanged = _settings.UiScalePercent != dlg.UiScalePercent;
        if (themeChanged)
        {
            _settings.DisplayMode = dlg.DisplayMode;
            _settings.ThemeColor = dlg.ThemeColor;
            ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor));
        }

        if (uiScaleChanged)
        {
            _settings.UiScalePercent = UiScaleService.Normalize(dlg.UiScalePercent);
            ApplyUiScale(_settings.UiScalePercent);
        }

        ApplySettingsToAllEditors();
        RebuildFavoriteLinksMenu();

        if (dlg.EnableExplorerContextMenu)
        {
            if (!_explorerContextMenu.IsRegisteredForExecutable())
            {
                ApplyExplorerContextMenuSetting(enable: true, showConfirmation: false);
            }
        }
        else if (isRegistered)
        {
            ApplyExplorerContextMenuSetting(enable: false, showConfirmation: false);
        }
    }

    private void ToggleExplorerContextMenu()
    {
        var enable = !_explorerContextMenu.IsRegisteredForExecutable();
        ApplyExplorerContextMenuSetting(enable, showConfirmation: true);
    }

    private void ApplyExplorerContextMenuSetting(bool enable, bool showConfirmation)
    {
        try
        {
            if (enable)
            {
                _explorerContextMenu.Register();
                if (showConfirmation)
                {
                    MessageBox.Show(
                        this,
                        $"已將「{ExplorerContextMenuService.MenuDisplayText}」加入檔案總管右鍵選單。\n\nWindows 11 若未於第一層顯示，請點選「顯示更多選項」或按 Shift + 右鍵。",
                        "MyNotepad",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            else
            {
                _explorerContextMenu.Unregister();
                if (showConfirmation)
                {
                    MessageBox.Show(
                        this,
                        "已從檔案總管右鍵選單移除 MyNotepad。",
                        "MyNotepad",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }

            _explorerContextMenuItem.Checked = _explorerContextMenu.IsRegisteredForExecutable();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"無法更新檔案總管右鍵選單設定：{ex.Message}",
                "MyNotepad",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void AddActiveFileToFavoriteLinks()
    {
        var filePath = ActiveTab?.FilePath;
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var fullPath = Path.GetFullPath(filePath);
        if (_settings.FavoriteFileLinks.Any(l => l.FilePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _settings.FavoriteFileLinks.Add(new FavoriteFileLink
        {
            Name = Path.GetFileName(fullPath),
            FilePath = fullPath
        });
        _backupCoordinator.EnqueueSaveSettings(_settings);
        RebuildFavoriteLinksMenu();
    }

    private void RecordRecentFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        SessionService.RecordRecentFile(_settings.RecentFiles, Path.GetFullPath(filePath));
        _backupCoordinator.EnqueueSaveSettings(_settings);
    }

    #endregion

    #region StatusBar & About

    private void UpdateWindowTitle()
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            Text = "MyNotepad";
            return;
        }

        var dirtyMark = doc.IsDirty ? "* " : string.Empty;
        var pathDisplay = string.IsNullOrEmpty(doc.FilePath) ? doc.Title : doc.FilePath;
        Text = $"{dirtyMark}{pathDisplay} - MyNotepad";
    }

    private void UpdateStatusBar()
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        var editor = doc.Editor;
        if (editor is not null)
        {
            var pos = editor.CurrentPosition;
            var line = editor.LineFromPosition(pos) + 1;
            var col = editor.GetColumn(pos) + 1;
            if (editor.SelectionStart != editor.SelectionEnd)
            {
                var selStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
                var selEnd = Math.Max(editor.SelectionStart, editor.SelectionEnd);
                var selChars = ScintillaEditorFactory.CountUtf16CodeUnits(editor, selStart, selEnd);
                var selLines = editor.LineFromPosition(selEnd) - editor.LineFromPosition(selStart) + 1;
                _statusPos.Text = selLines > 1
                    ? $"Ln {line}, Col {col} (Sel {selChars:N0} 字元, {selLines:N0} 行)"
                    : $"Ln {line}, Col {col} (Sel {selChars:N0} 字元)";
            }
            else
            {
                _statusPos.Text = $"Ln {line}, Col {col}";
            }

            var badges = string.Concat(
                doc.IsLargeFileMode ? " [Large File]" : string.Empty,
                doc.IsMonitoring ? " [監控中]" : string.Empty);
            _statusInfo.Text = $"{editor.TextLength:N0} bytes | {editor.Lines.Count:N0} lines{badges}";
            _statusZoom.Text = $"{Math.Max(10, 100 + (editor.Zoom * 10))}%";
        }

        _statusEol.Text = doc.EolMode;
        _statusEncoding.Text = doc.EncodingName;
        _statusLanguage.Text = LanguageService.GetById(doc.LanguageId).DisplayName;
    }

    private void ShowAboutDialog()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var infoVer = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrEmpty(infoVer))
        {
            var plusIdx = infoVer.IndexOf('+');
            if (plusIdx >= 0)
            {
                infoVer = infoVer[..plusIdx];
            }
        }

        var version = !string.IsNullOrEmpty(infoVer)
            ? infoVer
            : assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        var mode = _paths.IsPortable ? "Portable 免安裝模式" : "標準模式";
        MessageBox.Show(
            this,
            $"MyNotepad v{version}\n\n輕量、快速啟動的 Windows 純文字編輯器（Scintilla 5 + .NET 10）。\n\n執行模式：{mode}\n資料目錄：{_paths.DataDirectory}",
            "關於 MyNotepad",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    #endregion

    #region Helpers (Window Bounds, Icon)

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Alt | Keys.Q))
        {
            if (_workspace.Tabs.Count > 1)
            {
                SwitchToTab((_workspace.ActiveTabIndex + 1) % _workspace.Tabs.Count);
            }

            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.Tab))
        {
            if (_workspace.Tabs.Count > 1)
            {
                SwitchToTab((_workspace.ActiveTabIndex - 1 + _workspace.Tabs.Count) % _workspace.Tabs.Count);
            }

            return true;
        }

        if ((keyData & Keys.Modifiers) == Keys.Control)
        {
            var keyCode = keyData & Keys.KeyCode;
            if (keyCode >= Keys.D1 && keyCode <= Keys.D9 && _workspace.Tabs.Count > 0)
            {
                var targetIdx = keyCode == Keys.D9
                    ? _workspace.Tabs.Count - 1
                    : Math.Min(keyCode - Keys.D1, _workspace.Tabs.Count - 1);
                SwitchToTab(targetIdx);
                return true;
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private string GetTabText(TabDocument doc)
    {
        if (doc.Editor is not null)
        {
            return doc.Editor.Text;
        }

        return LoadDocumentContent(doc, overrideInitialContent: null);
    }

    private static void SyncTabCursorState(TabDocument doc)
    {
        if (doc.Editor is null)
        {
            return;
        }

        doc.CaretPosition = doc.Editor.CurrentPosition;
        doc.FirstVisibleLine = doc.Editor.FirstVisibleLine;
    }

    private void RestoreWindowBounds()
    {
        if (!_settings.HasSavedWindowBounds)
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 720);
            return;
        }

        var savedRect = new Rectangle(
            _settings.WindowX,
            _settings.WindowY,
            Math.Max(MinimumSize.Width, _settings.WindowWidth),
            Math.Max(MinimumSize.Height, _settings.WindowHeight));

        var isVisibleOnAnyScreen = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(savedRect));
        if (isVisibleOnAnyScreen)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = savedRect;
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(savedRect.Width, savedRect.Height);
        }

        if (_settings.WindowMaximized)
        {
            WindowState = FormWindowState.Maximized;
        }
    }

    private void SaveWindowBounds()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.HasSavedWindowBounds = true;
        _settings.WindowX = bounds.X;
        _settings.WindowY = bounds.Y;
        _settings.WindowWidth = bounds.Width;
        _settings.WindowHeight = bounds.Height;
        _settings.WindowMaximized = WindowState == FormWindowState.Maximized;
    }

    private void LoadAppIcon()
    {
        try
        {
            var exePath = Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null)
                {
                    Icon = extracted;
                }
            }
        }
        catch
        {
            // Keep default icon if extraction fails
        }
    }

    #endregion
}
