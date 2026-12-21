using MyNotepad.Models;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class SessionServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"mynotepad_sess_{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoadSessionWithBackupsRoundTripsCleanly()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var tabId = Guid.NewGuid().ToString("N");
        service.SaveBackup(tabId, "暫存未存檔的文字內容\r\nLine 2");

        var state = new SessionState
        {
            ActiveTabIndex = 0,
            NextUntitledNumber = 3,
            Tabs =
            [
                new SessionTabRecord
                {
                    Id = tabId,
                    Title = "new 1",
                    IsDirty = true,
                    HasBackup = true,
                    CaretPosition = 12,
                    FirstVisibleLine = 1,
                    EncodingName = "UTF-8",
                    EolMode = "CRLF",
                    LanguageId = "json"
                }
            ]
        };

        service.SaveSession(state);

        var loaded = service.LoadSession();
        Assert.Single(loaded.Tabs);
        Assert.Equal(3, loaded.NextUntitledNumber);
        Assert.Equal(12, loaded.Tabs[0].CaretPosition);
        Assert.Equal("暫存未存檔的文字內容\r\nLine 2", service.ReadBackup(tabId));
    }

    [Fact]
    public void ClosedTabRingBufferSupportsRestoreAndEvictsOldest()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);
        var closedTabs = new List<ClosedTabRecord>();

        for (var i = 1; i <= 25; i++)
        {
            var doc = new TabDocument
            {
                Title = $"new {i}",
                IsDirty = true
            };
            service.RecordClosedTab(doc, $"content-{i}", closedTabs);
        }

        Assert.Equal(20, closedTabs.Count);

        var (record, content) = service.PopClosedTab(closedTabs);
        Assert.NotNull(record);
        Assert.Equal("new 25", record!.Title);
        Assert.Equal("content-25", content);
        Assert.Equal(19, closedTabs.Count);
    }

    [Fact]
    public void SaveAndLoadSettingsPreservesEditorZoom()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var settings = new AppSettings
        {
            FontFamily = "Courier New",
            FontSize = 11f,
            EditorZoom = 4
        };

        service.SaveSettings(settings);

        var loaded = service.LoadSettings();
        Assert.Equal(4, loaded.EditorZoom);
    }

    [Fact]
    public void SaveAndLoadSettingsPreservesAndNormalizesUiScalePercent()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var settings = new AppSettings { UiScalePercent = 125 };
        service.SaveSettings(settings);
        Assert.Equal(125, service.LoadSettings().UiScalePercent);

        File.WriteAllText(paths.SettingsFilePath, """{"UiScalePercent": 0}""");
        Assert.Equal(100, service.LoadSettings().UiScalePercent);

        File.WriteAllText(paths.SettingsFilePath, """{"UiScalePercent": 50}""");
        Assert.Equal(75, service.LoadSettings().UiScalePercent);

        File.WriteAllText(paths.SettingsFilePath, """{"UiScalePercent": 500}""");
        Assert.Equal(200, service.LoadSettings().UiScalePercent);
    }

    [Fact]
    public void SaveAndLoadSettingsPreservesAndSanitizesFavoriteFileLinks()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var settings = new AppSettings
        {
            FavoriteFileLinks =
            [
                new FavoriteFileLink { Name = "  Hosts 檔案  ", FilePath = @"  C:\Windows\System32\drivers\etc\hosts  " },
                new FavoriteFileLink { Name = "", FilePath = @"D:\Notes\todo.md" },
                new FavoriteFileLink { Name = "Duplicate", FilePath = @"d:\notes\TODO.md" },
                new FavoriteFileLink { Name = "EmptyPath", FilePath = "   " }
            ]
        };

        service.SaveSettings(settings);

        var loaded = service.LoadSettings();
        Assert.Equal(2, loaded.FavoriteFileLinks.Count);
        Assert.Equal("Hosts 檔案", loaded.FavoriteFileLinks[0].Name);
        Assert.Equal(@"C:\Windows\System32\drivers\etc\hosts", loaded.FavoriteFileLinks[0].FilePath);
        Assert.Equal("todo.md", loaded.FavoriteFileLinks[1].Name);
        Assert.Equal(@"D:\Notes\todo.md", loaded.FavoriteFileLinks[1].FilePath);
    }

    [Fact]
    public void LoadSettingsHandlesMissingOrNullFavoriteFileLinks()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);
        File.WriteAllText(paths.SettingsFilePath, """{"displayMode":"Dark","favoriteFileLinks":null}""");

        var loaded = service.LoadSettings();
        Assert.Equal("Dark", loaded.DisplayMode);
        Assert.NotNull(loaded.FavoriteFileLinks);
        Assert.Empty(loaded.FavoriteFileLinks);
        Assert.NotNull(loaded.RecentFiles);
        Assert.Empty(loaded.RecentFiles);
    }

    [Fact]
    public void RecordRecentFile_MovesDuplicateToTopAndEnforcesMaxCount()
    {
        var recent = new List<string>();
        for (var i = 1; i <= 5; i++)
        {
            SessionService.RecordRecentFile(recent, $@"C:\Docs\file{i}.txt", maxCount: 3);
        }

        Assert.Equal([@"C:\Docs\file5.txt", @"C:\Docs\file4.txt", @"C:\Docs\file3.txt"], recent);

        SessionService.RecordRecentFile(recent, @"c:\docs\FILE3.TXT", maxCount: 3);
        Assert.Equal([@"c:\docs\FILE3.TXT", @"C:\Docs\file5.txt", @"C:\Docs\file4.txt"], recent);
    }

    [Fact]
    public void SessionRoundTripPreservesPinnedTabsAndCustomTitles()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var state = new SessionState
        {
            ActiveTabIndex = 0,
            NextUntitledNumber = 2,
            Tabs =
            [
                new SessionTabRecord { Id = "pin1", Title = "會議筆記", IsDirty = true, IsPinned = true, HasBackup = true }
            ]
        };

        service.SaveSession(state);
        var loaded = service.LoadSession();

        Assert.Single(loaded.Tabs);
        Assert.Equal("會議筆記", loaded.Tabs[0].Title);
        Assert.True(loaded.Tabs[0].IsPinned);
    }

    [Fact]
    public void RecordSearchHistory_DeduplicatesCaseSensitivelyAndEnforcesLimit()
    {
        var history = new List<string>();
        SessionService.RecordSearchHistory(history, "alpha", maxCount: 3);
        SessionService.RecordSearchHistory(history, "Alpha", maxCount: 3);
        SessionService.RecordSearchHistory(history, "beta", maxCount: 3);
        SessionService.RecordSearchHistory(history, "alpha", maxCount: 3);

        Assert.Equal(["alpha", "beta", "Alpha"], history);

        SessionService.RecordSearchHistory(history, "gamma", maxCount: 3);
        Assert.Equal(["gamma", "alpha", "beta"], history);
    }

    [Fact]
    public void SettingsRoundTripPreservesSearchHistory()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);
        var settings = new AppSettings
        {
            FindHistory = ["TODO", "FIXME", "TODO", ""],
            ReplaceHistory = ["DONE"]
        };

        service.SaveSettings(settings);
        var loaded = service.LoadSettings();

        Assert.Equal(["TODO", "FIXME"], loaded.FindHistory);
        Assert.Equal(["DONE"], loaded.ReplaceHistory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
