namespace MyNotepad.Services;

public static class UiScaleService
{
    public const int DefaultPercent = 100;
    public const int MinPercent = 75;
    public const int MaxPercent = 200;
    public const int StepPercent = 10;
    public const float MinFontPointSize = 6f;

    public static readonly int[] PresetPercents = [75, 80, 90, 100, 110, 125, 150, 175, 200];

    public static int Normalize(int percent) =>
        percent <= 0 ? DefaultPercent : Math.Clamp(percent, MinPercent, MaxPercent);

    public static float GetFactor(int percent) =>
        Normalize(percent) / 100f;

    public static int StepUp(int percent) =>
        Math.Clamp(Normalize(percent) + StepPercent, MinPercent, MaxPercent);

    public static int StepDown(int percent) =>
        Math.Clamp(Normalize(percent) - StepPercent, MinPercent, MaxPercent);

    public static int ScaleInt(int value, int percent) =>
        Math.Max(1, (int)Math.Round(value * GetFactor(percent), MidpointRounding.AwayFromZero));

    public static float ScaleFloat(float value, int percent) =>
        value * GetFactor(percent);

    public static float ScaleFontSize(float basePointSize, int percent) =>
        Math.Max(MinFontPointSize, basePointSize * GetFactor(percent));

    public static Size ScaleSize(Size size, int percent) =>
        new(ScaleInt(size.Width, percent), ScaleInt(size.Height, percent));

    public static Padding ScalePadding(Padding padding, int percent) =>
        new(
            padding.Left > 0 ? ScaleInt(padding.Left, percent) : 0,
            padding.Top > 0 ? ScaleInt(padding.Top, percent) : 0,
            padding.Right > 0 ? ScaleInt(padding.Right, percent) : 0,
            padding.Bottom > 0 ? ScaleInt(padding.Bottom, percent) : 0);

    public static void ReplaceFont(Control control, Font newFont, ref Font? ownedFont)
    {
        var previous = ownedFont;
        ownedFont = newFont;
        control.Font = newFont;
        previous?.Dispose();
    }
}
