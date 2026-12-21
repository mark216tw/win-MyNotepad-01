using System.Drawing.Text;
using MyNotepad.Services;

namespace MyNotepad.Models;

public sealed class AppSettings
{
    public string DisplayMode { get; set; } = "System";
    public string ThemeColor { get; set; } = "classic-blue";
    public int UiScalePercent { get; set; } = UiScaleService.DefaultPercent;
    public string FontFamily { get; set; } = DetectDefaultFontFamily();
    public float FontSize { get; set; } = 11f;
    public int EditorZoom { get; set; }
    public bool WordWrap { get; set; }
    public bool ShowLineNumbers { get; set; } = true;
    public bool ShowWhitespace { get; set; }
    public bool ShowEndOfLine { get; set; }
    public bool ShowToolbar { get; set; } = true;
    public int TabWidth { get; set; } = 4;
    public bool UseSpacesForTabs { get; set; } = true;
    public int LargeFileThresholdMb { get; set; } = 20;
    public bool HasSavedWindowBounds { get; set; }
    public int WindowX { get; set; }
    public int WindowY { get; set; }
    public int WindowWidth { get; set; } = 1100;
    public int WindowHeight { get; set; } = 720;
    public bool WindowMaximized { get; set; }
    public List<FavoriteFileLink> FavoriteFileLinks { get; set; } = [];
    public List<string> RecentFiles { get; set; } = [];
    public List<string> FindHistory { get; set; } = [];
    public List<string> ReplaceHistory { get; set; } = [];

    public static string DetectDefaultFontFamily()
    {
        try
        {
            using var fonts = new InstalledFontCollection();
            var names = new HashSet<string>(
                fonts.Families.Select(f => f.Name),
                StringComparer.OrdinalIgnoreCase);

            if (names.Contains("Cascadia Mono"))
            {
                return "Cascadia Mono";
            }

            if (names.Contains("Consolas"))
            {
                return "Consolas";
            }
        }
        catch
        {
            // Fall back to Courier New if font enumeration is unavailable
        }

        return "Courier New";
    }
}
