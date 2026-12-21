using MyNotepad.Models;
using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class PreferencesDialog : Form
{
    private readonly ThemePalette _palette;
    private readonly List<FavoriteFileLink> _workingLinks;
    private readonly ListBox _categoryList;
    private readonly Panel _favoritesPage;
    private readonly Panel _generalPage;

    private readonly ListView _linksListView;
    private readonly Label _emptyLinksLabel;
    private readonly Button _addFilesButton;
    private readonly Button _addManualButton;
    private readonly Button _editLinkButton;
    private readonly Button _moveUpButton;
    private readonly Button _moveDownButton;
    private readonly Button _removeLinkButton;

    private readonly ComboBox _displayModeCombo;
    private readonly ComboBox _themeColorCombo;
    private readonly Panel _themeColorSwatch;
    private readonly ComboBox _uiScaleCombo;
    private readonly NumericUpDown _tabWidthInput;
    private readonly CheckBox _useSpacesCheckBox;
    private readonly NumericUpDown _largeFileThresholdInput;
    private readonly CheckBox _explorerContextMenuCheckBox;
    private readonly int _uiScalePercent;

    public IReadOnlyList<FavoriteFileLink> FavoriteFileLinks => _workingLinks;
    public string DisplayMode => _displayModeCombo.SelectedIndex switch
    {
        1 => "Light",
        2 => "Dark",
        _ => "System"
    };
    public string ThemeColor => (_themeColorCombo.SelectedItem as ThemeColorOption)?.Id ?? ThemeService.ThemeColors[0].Id;
    public int UiScalePercent => _uiScaleCombo.SelectedItem is UiScaleOption opt ? opt.Percent : UiScaleService.DefaultPercent;
    public int TabWidth => (int)_tabWidthInput.Value;
    public bool UseSpacesForTabs => _useSpacesCheckBox.Checked;
    public int LargeFileThresholdMb => (int)_largeFileThresholdInput.Value;
    public bool EnableExplorerContextMenu => _explorerContextMenuCheckBox.Checked;

    private sealed record UiScaleOption(int Percent)
    {
        public override string ToString() => $"{Percent}%";
    }

    public PreferencesDialog(
        AppSettings currentSettings,
        ThemePalette palette,
        int initialCategoryIndex = 0,
        bool isExplorerContextMenuRegistered = false,
        bool isExplorerContextMenuPathMismatch = false,
        int uiScalePercent = UiScaleService.DefaultPercent)
    {
        _palette = palette;
        _uiScalePercent = UiScaleService.Normalize(uiScalePercent);
        _workingLinks = SessionService.SanitizeFavoriteFileLinks(currentSettings.FavoriteFileLinks)
            .Select(l => l.Clone())
            .ToList();

        Text = "偏好設定";
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimumSize = UiScaleService.ScaleSize(new Size(680, 440), _uiScalePercent);
        ClientSize = UiScaleService.ScaleSize(new Size(760, 500), _uiScalePercent);
        Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(9.5f, _uiScalePercent));

        // Footer bar
        var footerPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = UiScaleService.ScaleInt(52, _uiScalePercent),
            Padding = UiScaleService.ScalePadding(new Padding(12, 10, 16, 10), _uiScalePercent)
        };
        footerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(_palette.BorderColor);
            e.Graphics.DrawLine(pen, 0, 0, footerPanel.Width, 0);
        };

        var cancelButton = CreateActionButton("取消", 84);
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Dock = DockStyle.Right;

        var spacer = new Panel { Dock = DockStyle.Right, Width = 8 };

        var okButton = CreateActionButton("確定", 84);
        okButton.DialogResult = DialogResult.OK;
        okButton.Dock = DockStyle.Right;

        footerPanel.Controls.Add(okButton);
        footerPanel.Controls.Add(spacer);
        footerPanel.Controls.Add(cancelButton);

        // Left navigation rail
        var navPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = UiScaleService.ScaleInt(164, _uiScalePercent),
            Padding = UiScaleService.ScalePadding(new Padding(8, 12, 8, 8), _uiScalePercent)
        };
        navPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(_palette.BorderColor);
            e.Graphics.DrawLine(pen, navPanel.Width - 1, 0, navPanel.Width - 1, navPanel.Height);
        };

        _categoryList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = UiScaleService.ScaleInt(34, _uiScalePercent),
            IntegralHeight = false,
            AccessibleName = "偏好設定分類"
        };
        _categoryList.Items.AddRange(["常用檔案連結", "一般設定"]);
        _categoryList.DrawItem += OnDrawCategoryItem;
        _categoryList.SelectedIndexChanged += (_, _) => SwitchCategoryPage(_categoryList.SelectedIndex);
        navPanel.Controls.Add(_categoryList);

        // Right content host
        var contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 14, 16, 12)
        };

        // Page 0: Favorite File Links
        _favoritesPage = new Panel { Dock = DockStyle.Fill };

        var favTitle = new Label
        {
            Text = "常用檔案連結",
            Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(11f, _uiScalePercent), FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = UiScaleService.ScaleInt(28, _uiScalePercent)
        };

        var favHint = new Label
        {
            Text = "設定常用檔案路徑，可從「檔案 → 常用檔案連結」快速開啟。",
            Dock = DockStyle.Top,
            Height = UiScaleService.ScaleInt(26, _uiScalePercent),
            ForeColor = _palette.TextMuted
        };

        var toolbarFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 4, 0, 8),
            Margin = Padding.Empty
        };

        _addFilesButton = CreateActionButton("新增檔案...", 96);
        _addManualButton = CreateActionButton("手動新增...", 96);
        _editLinkButton = CreateActionButton("編輯...", 76);
        _moveUpButton = CreateActionButton("上移", 64);
        _moveDownButton = CreateActionButton("下移", 64);
        _removeLinkButton = CreateActionButton("移除", 64);

        _addFilesButton.Click += (_, _) => AddFilesViaPicker();
        _addManualButton.Click += (_, _) => AddLinkManually();
        _editLinkButton.Click += (_, _) => EditSelectedLink();
        _moveUpButton.Click += (_, _) => MoveSelectedLink(-1);
        _moveDownButton.Click += (_, _) => MoveSelectedLink(1);
        _removeLinkButton.Click += (_, _) => RemoveSelectedLink();

        toolbarFlow.Controls.AddRange([
            _addFilesButton,
            _addManualButton,
            _editLinkButton,
            _moveUpButton,
            _moveDownButton,
            _removeLinkButton
        ]);

        var listContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(1)
        };
        listContainer.Paint += (_, e) =>
        {
            using var pen = new Pen(_palette.BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, listContainer.Width - 1, listContainer.Height - 1);
        };

        _linksListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            BorderStyle = BorderStyle.None,
            OwnerDraw = true,
            AccessibleName = "常用檔案連結清單"
        };
        _linksListView.Columns.Add("名稱", 170);
        _linksListView.Columns.Add("檔案路徑", 360);
        _linksListView.DrawColumnHeader += OnDrawListColumnHeader;
        _linksListView.DrawItem += OnDrawListItem;
        _linksListView.DrawSubItem += OnDrawListSubItem;
        _linksListView.SelectedIndexChanged += (_, _) => UpdateLinkActionButtons();
        _linksListView.DoubleClick += (_, _) => EditSelectedLink();
        _linksListView.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelectedLink();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                EditSelectedLink();
                e.Handled = true;
            }
        };
        _linksListView.Resize += (_, _) => AdjustListColumns();

        _emptyLinksLabel = new Label
        {
            Text = "尚未設定任何常用檔案連結。\r\n點擊上方「新增檔案...」或「手動新增...」加入。",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = _palette.TextMuted,
            Visible = false
        };

        listContainer.Controls.Add(_emptyLinksLabel);
        listContainer.Controls.Add(_linksListView);

        _favoritesPage.Controls.Add(listContainer);
        _favoritesPage.Controls.Add(toolbarFlow);
        _favoritesPage.Controls.Add(favHint);
        _favoritesPage.Controls.Add(favTitle);

        // Page 1: General Settings
        _generalPage = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false };

        var generalLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 10,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        generalLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        generalLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (var i = 0; i < 10; i++)
        {
            generalLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        var genTitle = new Label
        {
            Text = "一般設定",
            Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(11f, _uiScalePercent), FontStyle.Bold),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 0, UiScaleService.ScaleInt(14, _uiScalePercent))
        };

        var displayModeLabel = new Label
        {
            Text = "顯示模式：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 16, 6)
        };

        _displayModeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = Font,
            Width = UiScaleService.ScaleInt(180, _uiScalePercent),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            AccessibleName = "顯示模式"
        };
        _displayModeCombo.Items.AddRange(["跟隨系統", "淺色模式", "深色模式"]);
        _displayModeCombo.SelectedIndex = currentSettings.DisplayMode.ToLowerInvariant() switch
        {
            "light" => 1,
            "dark" => 2,
            _ => 0
        };

        var themeColorLabel = new Label
        {
            Text = "主題顏色：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 16, 6)
        };

        var themeColorRow = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            Padding = Padding.Empty
        };
        themeColorRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        themeColorRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        themeColorRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _themeColorSwatch = new Panel
        {
            Size = UiScaleService.ScaleSize(new Size(18, 18), _uiScalePercent),
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, UiScaleService.ScaleInt(8, _uiScalePercent), 0),
            TabStop = false
        };

        _themeColorCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = Font,
            Width = UiScaleService.ScaleInt(154, _uiScalePercent),
            DisplayMember = nameof(ThemeColorOption.DisplayName),
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            AccessibleName = "主題顏色"
        };
        _themeColorCombo.Items.AddRange(ThemeService.ThemeColors);
        var activeColorId = ThemeService.GetColorOption(currentSettings.ThemeColor).Id;
        for (var i = 0; i < _themeColorCombo.Items.Count; i++)
        {
            if (_themeColorCombo.Items[i] is ThemeColorOption opt
                && opt.Id.Equals(activeColorId, StringComparison.OrdinalIgnoreCase))
            {
                _themeColorCombo.SelectedIndex = i;
                break;
            }
        }

        if (_themeColorCombo.SelectedIndex < 0)
        {
            _themeColorCombo.SelectedIndex = 0;
        }

        _themeColorSwatch.BackColor = (ThemeService.GetColorOption(currentSettings.ThemeColor)).SwatchColor;
        _themeColorCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_themeColorCombo.SelectedItem is ThemeColorOption opt)
            {
                _themeColorSwatch.BackColor = opt.SwatchColor;
            }
        };

        themeColorRow.Controls.Add(_themeColorSwatch, 0, 0);
        themeColorRow.Controls.Add(_themeColorCombo, 1, 0);

        var uiScaleLabel = new Label
        {
            Text = "介面縮放：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 16, 6)
        };

        _uiScaleCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = Font,
            Width = UiScaleService.ScaleInt(180, _uiScalePercent),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            AccessibleName = "介面縮放"
        };

        var currentUiScale = UiScaleService.Normalize(currentSettings.UiScalePercent);
        var scaleOptions = UiScaleService.PresetPercents
            .Append(currentUiScale)
            .Distinct()
            .OrderBy(v => v)
            .Select(v => new UiScaleOption(v))
            .ToArray();
        _uiScaleCombo.Items.AddRange(scaleOptions);
        for (var i = 0; i < scaleOptions.Length; i++)
        {
            if (scaleOptions[i].Percent == currentUiScale)
            {
                _uiScaleCombo.SelectedIndex = i;
                break;
            }
        }

        var tabWidthLabel = new Label
        {
            Text = "Tab 寬度（字元數）：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 16, 6)
        };

        _tabWidthInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 16,
            Value = Math.Clamp(currentSettings.TabWidth, 1, 16),
            Width = UiScaleService.ScaleInt(84, _uiScalePercent),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            AccessibleName = "Tab 寬度"
        };

        _useSpacesCheckBox = new CheckBox
        {
            Text = "以空白字元取代 Tab 縮排",
            Checked = currentSettings.UseSpacesForTabs,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 8, 0, 8),
            AccessibleName = "以空白字元取代 Tab 縮排"
        };

        var largeFileLabel = new Label
        {
            Text = "大檔案精簡模式門檻 (MB)：",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 16, 6)
        };

        _largeFileThresholdInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 500,
            Value = Math.Clamp(currentSettings.LargeFileThresholdMb, 1, 500),
            Width = UiScaleService.ScaleInt(84, _uiScalePercent),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            AccessibleName = "大檔案精簡模式門檻"
        };

        var integrationTitle = new Label
        {
            Text = "系統整合",
            Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(10f, _uiScalePercent), FontStyle.Bold),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, UiScaleService.ScaleInt(20, _uiScalePercent), 0, 6)
        };

        _explorerContextMenuCheckBox = new CheckBox
        {
            Text = $"將「{ExplorerContextMenuService.MenuDisplayText}」加入檔案總管右鍵選單",
            Checked = isExplorerContextMenuRegistered,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 4),
            AccessibleName = "加入檔案總管右鍵選單"
        };

        var explorerHintText = "寫入目前使用者登錄檔（不需要系統管理員權限）。\r\nWindows 11 若未直接顯示，請點選「顯示更多選項」或按 Shift + 右鍵。";
        if (isExplorerContextMenuPathMismatch)
        {
            explorerHintText += "\r\n（偵測到右鍵選單目前指向其他執行檔位置，按「確定」將更新為目前路徑。）";
        }

        var explorerHintLabel = new Label
        {
            Text = explorerHintText,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(22, 2, 0, 0),
            ForeColor = _palette.TextMuted
        };

        generalLayout.Controls.Add(genTitle, 0, 0);
        generalLayout.SetColumnSpan(genTitle, 2);

        generalLayout.Controls.Add(displayModeLabel, 0, 1);
        generalLayout.Controls.Add(_displayModeCombo, 1, 1);

        generalLayout.Controls.Add(themeColorLabel, 0, 2);
        generalLayout.Controls.Add(themeColorRow, 1, 2);

        generalLayout.Controls.Add(uiScaleLabel, 0, 3);
        generalLayout.Controls.Add(_uiScaleCombo, 1, 3);

        generalLayout.Controls.Add(tabWidthLabel, 0, 4);
        generalLayout.Controls.Add(_tabWidthInput, 1, 4);

        generalLayout.Controls.Add(_useSpacesCheckBox, 0, 5);
        generalLayout.SetColumnSpan(_useSpacesCheckBox, 2);

        generalLayout.Controls.Add(largeFileLabel, 0, 6);
        generalLayout.Controls.Add(_largeFileThresholdInput, 1, 6);

        generalLayout.Controls.Add(integrationTitle, 0, 7);
        generalLayout.SetColumnSpan(integrationTitle, 2);

        generalLayout.Controls.Add(_explorerContextMenuCheckBox, 0, 8);
        generalLayout.SetColumnSpan(_explorerContextMenuCheckBox, 2);

        generalLayout.Controls.Add(explorerHintLabel, 0, 9);
        generalLayout.SetColumnSpan(explorerHintLabel, 2);

        _generalPage.Controls.Add(generalLayout);

        contentHost.Controls.Add(_favoritesPage);
        contentHost.Controls.Add(_generalPage);

        Controls.Add(contentHost);
        Controls.Add(navPanel);
        Controls.Add(footerPanel);

        AcceptButton = okButton;
        CancelButton = cancelButton;

        ApplyTheme(navPanel, footerPanel, contentHost, listContainer, [favTitle, genTitle, displayModeLabel, themeColorLabel, uiScaleLabel, tabWidthLabel, largeFileLabel, integrationTitle], [okButton, cancelButton]);

        RefreshLinksListView();
        _categoryList.SelectedIndex = Math.Clamp(initialCategoryIndex, 0, _categoryList.Items.Count - 1);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        AdjustListColumns();
    }

    private Button CreateActionButton(string text, int width)
    {
        var btn = new Button
        {
            Text = text,
            Width = UiScaleService.ScaleInt(width, _uiScalePercent),
            Height = UiScaleService.ScaleInt(30, _uiScalePercent),
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 0, 6, 4),
            AccessibleName = text,
            BackColor = _palette.TabInactiveBack,
            ForeColor = _palette.TextPrimary
        };
        btn.FlatAppearance.BorderColor = _palette.BorderColor;
        return btn;
    }

    private void ApplyTheme(
        Panel navPanel,
        Panel footerPanel,
        Panel contentHost,
        Panel listContainer,
        Label[] primaryLabels,
        Button[] footerButtons)
    {
        BackColor = _palette.SurfaceBack;
        ForeColor = _palette.TextPrimary;

        navPanel.BackColor = _palette.TabStripBack;
        _categoryList.BackColor = _palette.TabStripBack;
        _categoryList.ForeColor = _palette.TextPrimary;

        footerPanel.BackColor = _palette.TabStripBack;
        contentHost.BackColor = _palette.SurfaceBack;
        _favoritesPage.BackColor = _palette.SurfaceBack;
        _generalPage.BackColor = _palette.SurfaceBack;
        listContainer.BackColor = _palette.EditorBack;
        _linksListView.BackColor = _palette.EditorBack;
        _linksListView.ForeColor = _palette.TextPrimary;
        _emptyLinksLabel.BackColor = _palette.EditorBack;
        _emptyLinksLabel.ForeColor = _palette.TextMuted;

        foreach (var lbl in primaryLabels)
        {
            lbl.ForeColor = _palette.TextPrimary;
        }

        _useSpacesCheckBox.ForeColor = _palette.TextPrimary;
        _explorerContextMenuCheckBox.ForeColor = _palette.TextPrimary;
        foreach (var combo in new[] { _displayModeCombo, _themeColorCombo, _uiScaleCombo })
        {
            combo.BackColor = _palette.EditorBack;
            combo.ForeColor = _palette.TextPrimary;
        }

        foreach (var num in new[] { _tabWidthInput, _largeFileThresholdInput })
        {
            num.BackColor = _palette.EditorBack;
            num.ForeColor = _palette.TextPrimary;
        }

        foreach (var btn in footerButtons)
        {
            btn.BackColor = _palette.TabInactiveBack;
            btn.ForeColor = _palette.TextPrimary;
            btn.FlatAppearance.BorderColor = _palette.BorderColor;
        }

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, _palette.IsDark);
    }

    private void SwitchCategoryPage(int index)
    {
        _favoritesPage.Visible = index == 0;
        _generalPage.Visible = index == 1;
    }

    private void RefreshLinksListView(int? selectIndex = null)
    {
        _linksListView.BeginUpdate();
        _linksListView.Items.Clear();

        foreach (var link in _workingLinks)
        {
            var item = new ListViewItem(link.GetDisplayName());
            item.SubItems.Add(link.FilePath);
            _linksListView.Items.Add(item);
        }

        if (selectIndex.HasValue && selectIndex.Value >= 0 && selectIndex.Value < _linksListView.Items.Count)
        {
            _linksListView.Items[selectIndex.Value].Selected = true;
            _linksListView.Items[selectIndex.Value].Focused = true;
            _linksListView.EnsureVisible(selectIndex.Value);
        }

        _linksListView.EndUpdate();

        var isEmpty = _workingLinks.Count == 0;
        _emptyLinksLabel.Visible = isEmpty;
        if (isEmpty)
        {
            _emptyLinksLabel.BringToFront();
        }
        else
        {
            _linksListView.BringToFront();
        }

        UpdateLinkActionButtons();
    }

    private int SelectedLinkIndex =>
        _linksListView.SelectedIndices.Count > 0 ? _linksListView.SelectedIndices[0] : -1;

    private void UpdateLinkActionButtons()
    {
        var idx = SelectedLinkIndex;
        var hasSelection = idx >= 0 && idx < _workingLinks.Count;
        _editLinkButton.Enabled = hasSelection;
        _removeLinkButton.Enabled = hasSelection;
        _moveUpButton.Enabled = hasSelection && idx > 0;
        _moveDownButton.Enabled = hasSelection && idx < _workingLinks.Count - 1;
    }

    private void AddFilesViaPicker()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "選擇常用檔案",
            Multiselect = true,
            Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt;*.log;*.md)|*.txt;*.log;*.md|程式碼 (*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml)|*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml",
            CheckFileExists = true
        };

        if (ofd.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        int? lastAddedIndex = null;
        foreach (var file in ofd.FileNames)
        {
            var normalized = Path.GetFullPath(file);
            var existingIdx = _workingLinks.FindIndex(l =>
                l.FilePath.Equals(normalized, StringComparison.OrdinalIgnoreCase));
            if (existingIdx >= 0)
            {
                lastAddedIndex = existingIdx;
                continue;
            }

            _workingLinks.Add(new FavoriteFileLink
            {
                Name = Path.GetFileName(normalized),
                FilePath = normalized
            });
            lastAddedIndex = _workingLinks.Count - 1;
        }

        RefreshLinksListView(lastAddedIndex);
    }

    private void AddLinkManually()
    {
        using var dlg = new FavoriteFileLinkEditDialog(existing: null, _palette, _uiScalePercent);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var path = dlg.LinkFilePath;
        var existingIdx = _workingLinks.FindIndex(l =>
            l.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
        {
            _workingLinks[existingIdx].Name = string.IsNullOrWhiteSpace(dlg.LinkName)
                ? Path.GetFileName(path)
                : dlg.LinkName;
            RefreshLinksListView(existingIdx);
            return;
        }

        _workingLinks.Add(new FavoriteFileLink
        {
            Name = string.IsNullOrWhiteSpace(dlg.LinkName) ? Path.GetFileName(path) : dlg.LinkName,
            FilePath = path
        });
        RefreshLinksListView(_workingLinks.Count - 1);
    }

    private void EditSelectedLink()
    {
        var idx = SelectedLinkIndex;
        if (idx < 0 || idx >= _workingLinks.Count)
        {
            return;
        }

        using var dlg = new FavoriteFileLinkEditDialog(_workingLinks[idx], _palette, _uiScalePercent);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var path = dlg.LinkFilePath;
        var duplicateIdx = _workingLinks.FindIndex(l =>
            l.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (duplicateIdx >= 0 && duplicateIdx != idx)
        {
            MessageBox.Show(
                this,
                "此檔案路徑已存在於常用檔案連結清單中。",
                "MyNotepad",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            RefreshLinksListView(duplicateIdx);
            return;
        }

        _workingLinks[idx].Name = string.IsNullOrWhiteSpace(dlg.LinkName)
            ? Path.GetFileName(path)
            : dlg.LinkName;
        _workingLinks[idx].FilePath = path;
        RefreshLinksListView(idx);
    }

    private void MoveSelectedLink(int delta)
    {
        var idx = SelectedLinkIndex;
        var target = idx + delta;
        if (idx < 0 || target < 0 || target >= _workingLinks.Count)
        {
            return;
        }

        (_workingLinks[idx], _workingLinks[target]) = (_workingLinks[target], _workingLinks[idx]);
        RefreshLinksListView(target);
    }

    private void RemoveSelectedLink()
    {
        var idx = SelectedLinkIndex;
        if (idx < 0 || idx >= _workingLinks.Count)
        {
            return;
        }

        _workingLinks.RemoveAt(idx);
        var nextSelection = _workingLinks.Count == 0
            ? (int?)null
            : Math.Min(idx, _workingLinks.Count - 1);
        RefreshLinksListView(nextSelection);
    }

    private void AdjustListColumns()
    {
        if (_linksListView.Columns.Count < 2)
        {
            return;
        }

        var available = Math.Max(200, _linksListView.ClientSize.Width - 4);
        var nameWidth = Math.Clamp(
            available / 3,
            UiScaleService.ScaleInt(140, _uiScalePercent),
            UiScaleService.ScaleInt(220, _uiScalePercent));
        _linksListView.Columns[0].Width = nameWidth;
        _linksListView.Columns[1].Width = Math.Max(UiScaleService.ScaleInt(120, _uiScalePercent), available - nameWidth);
    }

    private void OnDrawCategoryItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _categoryList.Items.Count)
        {
            return;
        }

        var isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var backColor = isSelected ? _palette.TabHoverBack : _palette.TabStripBack;
        using (var bgBrush = new SolidBrush(backColor))
        {
            e.Graphics.FillRectangle(bgBrush, e.Bounds);
        }

        if (isSelected)
        {
            using var accentBrush = new SolidBrush(_palette.TabAccent);
            e.Graphics.FillRectangle(accentBrush, e.Bounds.X, e.Bounds.Y + 6, 3, e.Bounds.Height - 12);
        }

        var text = _categoryList.Items[e.Index]?.ToString() ?? string.Empty;
        var textRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            e.Font ?? Font,
            textRect,
            _palette.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void OnDrawListColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var bg = new SolidBrush(_palette.TabStripBack))
        {
            e.Graphics.FillRectangle(bg, e.Bounds);
        }

        using (var pen = new Pen(_palette.BorderColor))
        {
            e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            e.Header?.Text ?? string.Empty,
            Font,
            textRect,
            _palette.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void OnDrawListItem(object? sender, DrawListViewItemEventArgs e)
    {
        var backColor = e.Item.Selected ? _palette.SelectionBack : _palette.EditorBack;
        using var bg = new SolidBrush(backColor);
        e.Graphics.FillRectangle(bg, e.Bounds);
    }

    private void OnDrawListSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null)
        {
            return;
        }

        var isSelected = e.Item.Selected;
        var foreColor = e.ColumnIndex == 0 || isSelected ? _palette.TextPrimary : _palette.TextMuted;
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            e.SubItem.Text,
            Font,
            textRect,
            foreColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}
