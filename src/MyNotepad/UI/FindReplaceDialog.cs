using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class FindReplaceDialog : Form
{
    private readonly ComboBox _findBox;
    private readonly ComboBox _replaceBox;
    private readonly CheckBox _matchCaseCheck;
    private readonly CheckBox _wholeWordCheck;
    private readonly CheckBox _wrapAroundCheck;
    private readonly CheckBox _inSelectionCheck;
    private readonly RadioButton _normalModeRadio;
    private readonly RadioButton _extendedModeRadio;
    private readonly RadioButton _regexModeRadio;
    private readonly Label _statusLabel;
    private readonly List<Control> _themedButtons = [];
    private ThemePalette _palette;
    private int _uiScalePercent = UiScaleService.DefaultPercent;
    private Font? _ownedFont;

    public event Action<SearchOptions>? FindNextRequested;
    public event Action<SearchOptions>? FindPreviousRequested;
    public event Action<SearchOptions, string>? ReplaceRequested;
    public event Action<SearchOptions, string, bool, bool>? ReplaceAllRequested;
    public event Action<SearchOptions, bool>? FindAllRequested;
    public event Action<SearchOptions>? MarkAllRequested;
    public event Action? ClearMarksRequested;

    public FindReplaceDialog(
        ThemePalette palette,
        IReadOnlyList<string>? findHistory = null,
        IReadOnlyList<string>? replaceHistory = null,
        int uiScalePercent = UiScaleService.DefaultPercent)
    {
        _palette = palette;
        Text = "尋找與取代";
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        ApplyUiScale(uiScalePercent);
        KeyPreview = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(12, 10, 12, 8)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Left column: inputs, checkboxes, search mode, mark buttons
        var leftPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0, 0, 10, 0)
        };
        leftPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var inputGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        inputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var lblFind = new Label
        {
            Text = "尋找目標：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 6, 8)
        };
        _findBox = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 8)
        };

        var lblReplace = new Label
        {
            Text = "取代為：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 6, 4)
        };
        _replaceBox = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 4)
        };

        inputGrid.Controls.Add(lblFind, 0, 0);
        inputGrid.Controls.Add(_findBox, 1, 0);
        inputGrid.Controls.Add(lblReplace, 0, 1);
        inputGrid.Controls.Add(_replaceBox, 1, 1);

        _matchCaseCheck = new CheckBox { Text = "區分大小寫", AutoSize = true, Margin = new Padding(0, 2, 12, 4) };
        _wholeWordCheck = new CheckBox { Text = "全字拼寫須符合", AutoSize = true, Margin = new Padding(0, 2, 12, 4) };
        _wrapAroundCheck = new CheckBox { Text = "循環搜尋", AutoSize = true, Checked = true, Margin = new Padding(0, 2, 12, 4) };
        _inSelectionCheck = new CheckBox { Text = "僅在選取範圍內取代", AutoSize = true, Margin = new Padding(0, 2, 0, 4) };

        var optionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 8)
        };
        optionsPanel.Controls.AddRange([_matchCaseCheck, _wholeWordCheck, _wrapAroundCheck, _inSelectionCheck]);

        var modeGroup = new GroupBox
        {
            Text = "搜尋模式",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 6, 10, 8),
            Margin = new Padding(0, 0, 0, 10)
        };

        var modeFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = Padding.Empty
        };
        _normalModeRadio = new RadioButton { Text = "一般 (Normal)", AutoSize = true, Checked = true, Margin = new Padding(0, 2, 16, 2) };
        _extendedModeRadio = new RadioButton { Text = @"延伸 (\n, \r, \t)", AutoSize = true, Margin = new Padding(0, 2, 16, 2) };
        _regexModeRadio = new RadioButton { Text = "正規表示式 (Regex)", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        modeFlow.Controls.AddRange([_normalModeRadio, _extendedModeRadio, _regexModeRadio]);
        modeGroup.Controls.Add(modeFlow);

        var markFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var btnMarkAll = CreateButton("標記全部", 104);
        var btnClearMarks = CreateButton("清除標記", 104);
        btnMarkAll.Margin = new Padding(0, 0, 8, 0);
        btnClearMarks.Margin = Padding.Empty;
        markFlow.Controls.AddRange([btnMarkAll, btnClearMarks]);

        leftPanel.Controls.Add(inputGrid, 0, 0);
        leftPanel.Controls.Add(optionsPanel, 0, 1);
        leftPanel.Controls.Add(modeGroup, 0, 2);
        leftPanel.Controls.Add(markFlow, 0, 3);

        // Right column: action buttons
        var rightButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 7,
            Margin = Padding.Empty
        };
        rightButtons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var btnFindNext = CreateButton("找下一個 (F3)", 132);
        var btnFindPrev = CreateButton("找上一個", 132);
        var btnReplace = CreateButton("取代", 132);
        var btnReplaceAll = CreateButton("全部取代", 132);
        var btnReplaceAllTabs = CreateButton("全部頁簽取代", 132);
        var btnFindAllDoc = CreateButton("列出本頁結果", 132);
        var btnFindAllTabs = CreateButton("列出全部頁簽", 132);

        Button[] actionBtns = [btnFindNext, btnFindPrev, btnReplace, btnReplaceAll, btnReplaceAllTabs, btnFindAllDoc, btnFindAllTabs];
        for (var i = 0; i < actionBtns.Length; i++)
        {
            actionBtns[i].Margin = new Padding(0, 0, 0, i == actionBtns.Length - 1 ? 0 : 6);
            rightButtons.Controls.Add(actionBtns[i], 0, i);
        }

        _statusLabel = new Label
        {
            Text = string.Empty,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Height = 22,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 6, 0, 0)
        };

        root.Controls.Add(leftPanel, 0, 0);
        root.Controls.Add(rightButtons, 1, 0);
        root.Controls.Add(_statusLabel, 0, 1);
        root.SetColumnSpan(_statusLabel, 2);
        Controls.Add(root);

        if (findHistory is not null)
        {
            LoadHistory(_findBox, findHistory);
        }

        if (replaceHistory is not null)
        {
            LoadHistory(_replaceBox, replaceHistory);
        }

        btnFindNext.Click += (_, _) => FindNextRequested?.Invoke(GetOptions());
        btnFindPrev.Click += (_, _) => FindPreviousRequested?.Invoke(GetOptions());
        btnReplace.Click += (_, _) => ReplaceRequested?.Invoke(GetOptions(), _replaceBox.Text);
        btnReplaceAll.Click += (_, _) => ReplaceAllRequested?.Invoke(GetOptions(), _replaceBox.Text, false, _inSelectionCheck.Checked);
        btnReplaceAllTabs.Click += (_, _) => ReplaceAllRequested?.Invoke(GetOptions(), _replaceBox.Text, true, false);
        btnFindAllDoc.Click += (_, _) => FindAllRequested?.Invoke(GetOptions(), false);
        btnFindAllTabs.Click += (_, _) => FindAllRequested?.Invoke(GetOptions(), true);
        btnMarkAll.Click += (_, _) => MarkAllRequested?.Invoke(GetOptions());
        btnClearMarks.Click += (_, _) => ClearMarksRequested?.Invoke();

        AcceptButton = btnFindNext;

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F3)
            {
                if (e.Shift)
                {
                    FindPreviousRequested?.Invoke(GetOptions());
                }
                else
                {
                    FindNextRequested?.Invoke(GetOptions());
                }

                e.Handled = true;
            }
        };

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, _palette.IsDark);
        ApplyTheme(palette);
    }

    public SearchOptions GetOptions()
    {
        var mode = _regexModeRadio.Checked
            ? SearchMode.Regex
            : _extendedModeRadio.Checked
                ? SearchMode.Extended
                : SearchMode.Normal;

        return new SearchOptions(
            Pattern: _findBox.Text,
            Mode: mode,
            MatchCase: _matchCaseCheck.Checked,
            WholeWord: _wholeWordCheck.Checked,
            WrapAround: _wrapAroundCheck.Checked);
    }

    public void RecordFindHistory(string pattern)
    {
        PrependComboItem(_findBox, pattern);
    }

    public void RecordReplaceHistory(string replacement)
    {
        PrependComboItem(_replaceBox, replacement);
    }

    public void FocusFind(string? initialText = null, bool focusReplace = false, bool hasMultiLineSelection = false)
    {
        if (!string.IsNullOrEmpty(initialText) && !initialText.Contains('\n') && !initialText.Contains('\r'))
        {
            _findBox.Text = initialText;
        }

        _inSelectionCheck.Checked = hasMultiLineSelection;

        if (focusReplace)
        {
            _replaceBox.Focus();
            _replaceBox.SelectAll();
        }
        else
        {
            _findBox.Focus();
            _findBox.SelectAll();
        }
    }

    public void SetStatus(string message)
    {
        _statusLabel.Text = message;
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.SurfaceBack;
        ForeColor = palette.TextPrimary;

        ApplyThemeRecursive(this, palette);
        _statusLabel.ForeColor = palette.TextMuted;

        foreach (var btn in _themedButtons.OfType<Button>())
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        if (IsHandleCreated)
        {
            ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
        }
    }

    private static void ApplyThemeRecursive(Control parent, ThemePalette palette)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is ComboBox cb)
            {
                cb.BackColor = palette.EditorBack;
                cb.ForeColor = palette.TextPrimary;
            }
            else if (c is TextBox tb)
            {
                tb.BackColor = palette.EditorBack;
                tb.ForeColor = palette.TextPrimary;
            }
            else if (c is GroupBox or Panel or TableLayoutPanel or FlowLayoutPanel)
            {
                c.BackColor = palette.SurfaceBack;
                c.ForeColor = palette.TextPrimary;
                ApplyThemeRecursive(c, palette);
            }
            else if (c is Label or CheckBox or RadioButton)
            {
                c.ForeColor = palette.TextPrimary;
            }
        }
    }

    private static void LoadHistory(ComboBox box, IReadOnlyList<string> history)
    {
        box.BeginUpdate();
        box.Items.Clear();
        foreach (var item in history)
        {
            if (!string.IsNullOrEmpty(item))
            {
                box.Items.Add(item);
            }
        }

        box.EndUpdate();
    }

    private static void PrependComboItem(ComboBox box, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        var currentText = box.Text;
        for (var i = box.Items.Count - 1; i >= 0; i--)
        {
            if (string.Equals(box.Items[i]?.ToString(), value, StringComparison.Ordinal))
            {
                box.Items.RemoveAt(i);
            }
        }

        box.Items.Insert(0, value);
        while (box.Items.Count > SessionService.MaxSearchHistory)
        {
            box.Items.RemoveAt(box.Items.Count - 1);
        }

        if (!string.Equals(box.Text, currentText, StringComparison.Ordinal))
        {
            box.Text = currentText;
        }
    }

    private Button CreateButton(string text, int width)
    {
        var baseSize = new Size(width, 30);
        var btn = new Button
        {
            Text = text,
            Size = UiScaleService.ScaleSize(baseSize, _uiScalePercent),
            Tag = baseSize,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = false,
            Padding = Padding.Empty
        };
        _themedButtons.Add(btn);
        return btn;
    }

    public void ApplyUiScale(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        _uiScalePercent = normalized;

        SuspendLayout();
        try
        {
            MinimumSize = UiScaleService.ScaleSize(new Size(560, 355), normalized);
            ClientSize = UiScaleService.ScaleSize(new Size(576, 340), normalized);
            UiScaleService.ReplaceFont(
                this,
                new Font("Segoe UI", UiScaleService.ScaleFontSize(9f, normalized)),
                ref _ownedFont);

            foreach (var ctrl in _themedButtons)
            {
                if (ctrl.Tag is Size baseSize)
                {
                    ctrl.Size = UiScaleService.ScaleSize(baseSize, normalized);
                }
            }
        }
        finally
        {
            ResumeLayout(performLayout: true);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ownedFont?.Dispose();
            _ownedFont = null;
        }

        base.Dispose(disposing);
    }
}
