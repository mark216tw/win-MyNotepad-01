using MyNotepad.Services;

namespace MyNotepad.UI;

public enum QuickSwitcherItemKind
{
    OpenTab,
    FavoriteLink,
    RecentFile
}

public sealed record QuickSwitcherItem(
    QuickSwitcherItemKind Kind,
    string Title,
    string Subtitle,
    string Badge,
    int? OpenTabIndex = null,
    string? FilePath = null);

public sealed class QuickSwitcherDialog : Form
{
    private readonly ThemePalette _palette;
    private readonly int _uiScalePercent;
    private readonly IReadOnlyList<QuickSwitcherItem> _allItems;
    private readonly TextBox _searchBox;
    private readonly ListBox _listBox;
    private readonly Label _hintLabel;

    public QuickSwitcherItem? SelectedItem { get; private set; }

    public QuickSwitcherDialog(
        IReadOnlyList<QuickSwitcherItem> items,
        ThemePalette palette,
        int uiScalePercent = UiScaleService.DefaultPercent)
    {
        _palette = palette;
        _uiScalePercent = UiScaleService.Normalize(uiScalePercent);
        _allItems = items;

        Text = "快速切換 (Ctrl+P)";
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimumSize = UiScaleService.ScaleSize(new Size(460, 320), _uiScalePercent);
        ClientSize = UiScaleService.ScaleSize(new Size(580, 400), _uiScalePercent);
        Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(9.5f, _uiScalePercent));
        KeyPreview = true;

        var searchPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = UiScaleService.ScaleInt(46, _uiScalePercent),
            Padding = UiScaleService.ScalePadding(new Padding(12, 10, 12, 8), _uiScalePercent)
        };

        _searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(10.5f, _uiScalePercent)),
            PlaceholderText = "輸入關鍵字篩選已開啟頁簽、常用檔案連結或最近檔案..."
        };
        _searchBox.TextChanged += (_, _) => RefreshFilter();
        _searchBox.KeyDown += OnSearchBoxKeyDown;
        searchPanel.Controls.Add(_searchBox);

        _hintLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = UiScaleService.ScaleInt(26, _uiScalePercent),
            Padding = UiScaleService.ScalePadding(new Padding(12, 0, 12, 0), _uiScalePercent),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "↑↓ 選擇  ·  Enter 切換／開啟  ·  Esc 關閉",
            Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(8.5f, _uiScalePercent))
        };

        _listBox = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = UiScaleService.ScaleInt(44, _uiScalePercent),
            IntegralHeight = false
        };
        _listBox.DrawItem += OnDrawItem;
        _listBox.DoubleClick += (_, _) => ConfirmSelection();
        _listBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ConfirmSelection();
                e.Handled = true;
            }
        };

        Controls.Add(_listBox);
        Controls.Add(searchPanel);
        Controls.Add(_hintLabel);

        ApplyTheme(searchPanel);
        RefreshFilter();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _searchBox.Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down)
        {
            MoveSelection(1);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Up)
        {
            MoveSelection(-1);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Enter)
        {
            ConfirmSelection();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void MoveSelection(int delta)
    {
        if (_listBox.Items.Count == 0)
        {
            return;
        }

        var next = _listBox.SelectedIndex + delta;
        if (next < 0)
        {
            next = _listBox.Items.Count - 1;
        }
        else if (next >= _listBox.Items.Count)
        {
            next = 0;
        }

        _listBox.SelectedIndex = next;
    }

    private void RefreshFilter()
    {
        var query = _searchBox.Text.Trim();
        var terms = string.IsNullOrEmpty(query)
            ? []
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        _listBox.BeginUpdate();
        try
        {
            _listBox.Items.Clear();
            foreach (var item in _allItems)
            {
                if (Matches(item, terms))
                {
                    _listBox.Items.Add(item);
                }
            }

            if (_listBox.Items.Count > 0)
            {
                _listBox.SelectedIndex = 0;
            }
        }
        finally
        {
            _listBox.EndUpdate();
        }
    }

    private static bool Matches(QuickSwitcherItem item, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        foreach (var term in terms)
        {
            var matched = item.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Subtitle.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Badge.Contains(term, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                return false;
            }
        }

        return true;
    }

    private void ConfirmSelection()
    {
        if (_listBox.SelectedItem is QuickSwitcherItem item)
        {
            SelectedItem = item;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private void OnDrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listBox.Items.Count)
        {
            return;
        }

        var item = (QuickSwitcherItem)_listBox.Items[e.Index];
        var isSelected = (e.State & DrawItemState.Selected) != 0;

        var bg = isSelected ? _palette.TabActiveBack : _palette.EditorBack;
        using (var bgBrush = new SolidBrush(bg))
        {
            e.Graphics.FillRectangle(bgBrush, e.Bounds);
        }

        if (isSelected)
        {
            using var accentBrush = new SolidBrush(_palette.TabAccent);
            e.Graphics.FillRectangle(accentBrush, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
        }

        using var borderPen = new Pen(_palette.BorderColor);
        e.Graphics.DrawLine(borderPen, e.Bounds.Left + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);

        // Badge pill on right
        using var badgeFont = new Font("Segoe UI", UiScaleService.ScaleFontSize(8f, _uiScalePercent));
        var badgeSize = TextRenderer.MeasureText(item.Badge, badgeFont);
        var padH = UiScaleService.ScaleInt(16, _uiScalePercent);
        var badgeRect = new Rectangle(
            e.Bounds.Right - badgeSize.Width - padH,
            e.Bounds.Top + UiScaleService.ScaleInt(6, _uiScalePercent),
            badgeSize.Width + UiScaleService.ScaleInt(6, _uiScalePercent),
            UiScaleService.ScaleInt(18, _uiScalePercent));

        using (var pillBrush = new SolidBrush(_palette.TabInactiveBack))
        {
            e.Graphics.FillRectangle(pillBrush, badgeRect);
        }

        TextRenderer.DrawText(
            e.Graphics,
            item.Badge,
            badgeFont,
            badgeRect,
            _palette.TabAccent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        // Title
        var leftPad = UiScaleService.ScaleInt(12, _uiScalePercent);
        var titleRect = new Rectangle(
            e.Bounds.Left + leftPad,
            e.Bounds.Top + UiScaleService.ScaleInt(4, _uiScalePercent),
            Math.Max(40, badgeRect.Left - e.Bounds.Left - UiScaleService.ScaleInt(18, _uiScalePercent)),
            UiScaleService.ScaleInt(20, _uiScalePercent));
        using var titleFont = new Font("Segoe UI", UiScaleService.ScaleFontSize(9.5f, _uiScalePercent), isSelected ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(
            e.Graphics,
            item.Title,
            titleFont,
            titleRect,
            _palette.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Subtitle
        var subRect = new Rectangle(
            e.Bounds.Left + leftPad,
            e.Bounds.Top + UiScaleService.ScaleInt(23, _uiScalePercent),
            Math.Max(40, e.Bounds.Width - leftPad * 2),
            UiScaleService.ScaleInt(18, _uiScalePercent));
        using var subFont = new Font("Segoe UI", UiScaleService.ScaleFontSize(8.2f, _uiScalePercent));
        TextRenderer.DrawText(
            e.Graphics,
            item.Subtitle,
            subFont,
            subRect,
            _palette.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private void ApplyTheme(Panel searchPanel)
    {
        BackColor = _palette.SurfaceBack;
        ForeColor = _palette.TextPrimary;
        searchPanel.BackColor = _palette.SurfaceBack;
        _searchBox.BackColor = _palette.EditorBack;
        _searchBox.ForeColor = _palette.TextPrimary;
        _listBox.BackColor = _palette.EditorBack;
        _listBox.ForeColor = _palette.TextPrimary;
        _hintLabel.BackColor = _palette.SurfaceBack;
        _hintLabel.ForeColor = _palette.TextMuted;

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, _palette.IsDark);
    }
}
