using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class ExternalChangeBar : UserControl
{
    private readonly Label _messageLabel;
    private readonly Button _reloadButton;
    private readonly Button _monitorButton;
    private readonly Button _dismissButton;
    private ThemePalette _palette = ThemeService.Dark;
    private Font? _ownedFont;

    public string? TargetTabId { get; private set; }

    public event Action? ReloadRequested;
    public event Action? EnableMonitorRequested;
    public event Action? DismissRequested;

    public ExternalChangeBar()
    {
        Height = 36;
        Dock = DockStyle.Top;
        Visible = false;
        Padding = new Padding(12, 5, 10, 5);
        Font = new Font("Segoe UI", 9f);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _reloadButton = CreateButton("重新載入");
        _monitorButton = CreateButton("監控檔案 (Tail)");
        _dismissButton = CreateButton("忽略");

        _reloadButton.Click += (_, _) => ReloadRequested?.Invoke();
        _monitorButton.Click += (_, _) => EnableMonitorRequested?.Invoke();
        _dismissButton.Click += (_, _) => DismissRequested?.Invoke();

        buttonPanel.Controls.AddRange([_reloadButton, _monitorButton, _dismissButton]);

        _messageLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        Controls.Add(_messageLabel);
        Controls.Add(buttonPanel);
        SetUiScale(UiScaleService.DefaultPercent);
    }

    public void SetUiScale(int percent)
    {
        var normalized = UiScaleService.Normalize(percent);
        Height = UiScaleService.ScaleInt(36, normalized);
        Padding = UiScaleService.ScalePadding(new Padding(12, 5, 10, 5), normalized);
        UiScaleService.ReplaceFont(
            this,
            new Font("Segoe UI", UiScaleService.ScaleFontSize(9f, normalized)),
            ref _ownedFont);

        var btnMinSize = new Size(UiScaleService.ScaleInt(64, normalized), UiScaleService.ScaleInt(24, normalized));
        var btnPad = UiScaleService.ScalePadding(new Padding(6, 0, 6, 0), normalized);
        var btnMargin = UiScaleService.ScalePadding(new Padding(6, 1, 0, 0), normalized);
        foreach (var btn in new[] { _reloadButton, _monitorButton, _dismissButton })
        {
            btn.MinimumSize = btnMinSize;
            btn.Height = btnMinSize.Height;
            btn.Padding = btnPad;
            btn.Margin = btnMargin;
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

    public void ShowExternalModification(string tabId, string fileName, bool isMonitoring)
    {
        TargetTabId = tabId;
        _messageLabel.Text = $"「{fileName}」已在外部被修改，是否重新載入最新內容？";
        _reloadButton.Visible = true;
        _monitorButton.Visible = !isMonitoring;
        _dismissButton.Text = "忽略";
        Visible = true;
    }

    public void ShowMissingOnDisk(string tabId, string fileName)
    {
        TargetTabId = tabId;
        _messageLabel.Text = $"「{fileName}」已被外部刪除或移動，目前內容已保留在編輯器中。";
        _reloadButton.Visible = false;
        _monitorButton.Visible = false;
        _dismissButton.Text = "知道了";
        Visible = true;
    }

    public void Clear()
    {
        TargetTabId = null;
        Visible = false;
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.TabHoverBack;
        ForeColor = palette.TextPrimary;
        _messageLabel.ForeColor = palette.TextPrimary;

        foreach (var btn in new[] { _reloadButton, _monitorButton, _dismissButton })
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var accentBrush = new SolidBrush(_palette.TabAccent);
        e.Graphics.FillRectangle(accentBrush, 0, 0, 4, Height);

        using var borderPen = new Pen(_palette.BorderColor);
        e.Graphics.DrawLine(borderPen, 0, Height - 1, Width, Height - 1);
    }

    private static Button CreateButton(string text)
    {
        return new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(64, 24),
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(6, 0, 6, 0),
            Margin = new Padding(6, 1, 0, 0),
            UseCompatibleTextRendering = false
        };
    }
}
