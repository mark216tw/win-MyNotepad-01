using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class RenameTabDialog : Form
{
    private readonly TextBox _nameInput;

    public string TabTitle => _nameInput.Text.Trim();

    public RenameTabDialog(string currentTitle, ThemePalette palette, int uiScalePercent = UiScaleService.DefaultPercent)
    {
        var scale = UiScaleService.Normalize(uiScalePercent);
        Text = "重新命名暫存頁簽";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = UiScaleService.ScaleSize(new Size(340, 124), scale);
        Font = new Font("Segoe UI", UiScaleService.ScaleFontSize(9.5f, scale));

        var label = new Label
        {
            Text = "頁簽名稱：",
            Location = new Point(UiScaleService.ScaleInt(16, scale), UiScaleService.ScaleInt(16, scale)),
            AutoSize = true
        };

        _nameInput = new TextBox
        {
            Text = currentTitle,
            Location = new Point(UiScaleService.ScaleInt(16, scale), UiScaleService.ScaleInt(40, scale)),
            Width = UiScaleService.ScaleInt(308, scale),
            MaxLength = 80
        };

        var okButton = new Button
        {
            Text = "確定",
            Location = new Point(UiScaleService.ScaleInt(164, scale), UiScaleService.ScaleInt(80, scale)),
            Width = UiScaleService.ScaleInt(76, scale),
            Height = UiScaleService.ScaleInt(30, scale),
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };
        okButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_nameInput.Text))
            {
                _nameInput.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelButton = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Location = new Point(UiScaleService.ScaleInt(248, scale), UiScaleService.ScaleInt(80, scale)),
            Width = UiScaleService.ScaleInt(76, scale),
            Height = UiScaleService.ScaleInt(30, scale),
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };

        Controls.AddRange([label, _nameInput, okButton, cancelButton]);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        ApplyTheme(palette, label, okButton, cancelButton);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _nameInput.Focus();
        _nameInput.SelectAll();
    }

    private void ApplyTheme(ThemePalette palette, Label label, Button ok, Button cancel)
    {
        BackColor = palette.SurfaceBack;
        ForeColor = palette.TextPrimary;
        label.ForeColor = palette.TextPrimary;
        _nameInput.BackColor = palette.EditorBack;
        _nameInput.ForeColor = palette.TextPrimary;

        foreach (var btn in new[] { ok, cancel })
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
    }
}
