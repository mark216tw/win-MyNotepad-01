using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class SearchResultsPanel : UserControl
{
    private readonly Panel _headerPanel;
    private readonly Label _titleLabel;
    private readonly Button _closeButton;
    private readonly ListBox _resultsList;
    private readonly List<SearchMatch> _matches = [];
    private ThemePalette _palette = ThemeService.Dark;
    private Font? _titleFont;
    private Font? _closeFont;
    private Font? _listFont;

    public event Action<SearchMatch>? MatchActivated;
    public event Action? CloseRequested;

    public SearchResultsPanel()
    {
        Height = 180;
        Dock = DockStyle.Bottom;
        Visible = false;

        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(8, 0, 4, 0)
        };

        _titleLabel = new Label
        {
            Text = "搜尋結果",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };

        _closeButton = new Button
        {
            Text = "×",
            Dock = DockStyle.Right,
            Width = 26,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10f)
        };
        _closeButton.FlatAppearance.BorderSize = 0;
        _closeButton.Click += (_, _) => CloseRequested?.Invoke();

        _headerPanel.Controls.Add(_titleLabel);
        _headerPanel.Controls.Add(_closeButton);

        _resultsList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            Font = new Font("Courier New", 9.5f),
            IntegralHeight = false
        };
        _resultsList.DoubleClick += (_, _) => ActivateSelected();
        _resultsList.MouseUp += OnResultsListMouseUp;
        _resultsList.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ActivateSelected();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                CopySelectedResult();
                e.Handled = true;
            }
        };

        Controls.Add(_resultsList);
        Controls.Add(_headerPanel);
        SetUiScale(UiScaleService.DefaultPercent);
    }

    public void SetUiScale(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        _headerPanel.Height = UiScaleService.ScaleInt(26, normalized);
        _headerPanel.Padding = UiScaleService.ScalePadding(new Padding(8, 0, 4, 0), normalized);
        _closeButton.Width = UiScaleService.ScaleInt(26, normalized);

        UiScaleService.ReplaceFont(
            _titleLabel,
            new Font("Segoe UI", UiScaleService.ScaleFontSize(9f, normalized), FontStyle.Bold),
            ref _titleFont);
        UiScaleService.ReplaceFont(
            _closeButton,
            new Font("Segoe UI", UiScaleService.ScaleFontSize(10f, normalized)),
            ref _closeFont);
        UiScaleService.ReplaceFont(
            _resultsList,
            new Font("Courier New", UiScaleService.ScaleFontSize(9.5f, normalized)),
            ref _listFont);
        _resultsList.ItemHeight = UiScaleService.ScaleInt(18, normalized);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont?.Dispose();
            _closeFont?.Dispose();
            _listFont?.Dispose();
            _titleFont = null;
            _closeFont = null;
            _listFont = null;
        }

        base.Dispose(disposing);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.SurfaceBack;
        _headerPanel.BackColor = palette.TabStripBack;
        _titleLabel.ForeColor = palette.TextPrimary;
        _closeButton.BackColor = palette.TabStripBack;
        _closeButton.ForeColor = palette.TextPrimary;
        _resultsList.BackColor = palette.EditorBack;
        _resultsList.ForeColor = palette.EditorFore;
    }

    public void ShowResults(string pattern, IReadOnlyList<SearchMatch> matches)
    {
        _matches.Clear();
        _matches.AddRange(matches);

        _titleLabel.Text = $"搜尋 \"{pattern}\" — 共 {matches.Count} 筆結果";
        _resultsList.BeginUpdate();
        _resultsList.Items.Clear();

        foreach (var m in matches)
        {
            _resultsList.Items.Add($"[{m.TabTitle}] Line {m.LineNumber}, Col {m.Column}: {m.LinePreview.Trim()}");
        }

        _resultsList.EndUpdate();
        Visible = true;
    }

    private void ActivateSelected()
    {
        var idx = _resultsList.SelectedIndex;
        if (idx >= 0 && idx < _matches.Count)
        {
            MatchActivated?.Invoke(_matches[idx]);
        }
    }

    private void OnResultsListMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || _resultsList.Items.Count == 0)
        {
            return;
        }

        var idx = _resultsList.IndexFromPoint(e.Location);
        if (idx >= 0 && idx < _resultsList.Items.Count)
        {
            _resultsList.SelectedIndex = idx;
        }

        var menu = new ContextMenuStrip { Renderer = ThemeService.CreateToolStripRenderer(_palette) };
        var copyOne = new ToolStripMenuItem("複製此筆結果 (Ctrl+C)", null, (_, _) => CopySelectedResult())
        {
            Enabled = _resultsList.SelectedIndex >= 0
        };
        var copyAll = new ToolStripMenuItem("複製全部結果", null, (_, _) => CopyAllResults());
        menu.Items.Add(copyOne);
        menu.Items.Add(copyAll);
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
        menu.Show(_resultsList, e.Location);
    }

    private void CopySelectedResult()
    {
        if (_resultsList.SelectedItem is string text && !string.IsNullOrEmpty(text))
        {
            Clipboard.SetText(text);
        }
    }

    private void CopyAllResults()
    {
        if (_resultsList.Items.Count == 0)
        {
            return;
        }

        var all = string.Join(Environment.NewLine, _resultsList.Items.Cast<object>().Select(o => o.ToString()));
        if (!string.IsNullOrEmpty(all))
        {
            Clipboard.SetText(all);
        }
    }
}
