using MyNotepad.Models;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class BackupCoordinatorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"mynotepad_bk_{Guid.NewGuid():N}");

    public BackupCoordinatorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void EnqueuedOperationsExecuteInOrderAndFlushBeforeCompletion()
    {
        var paths = new AppPaths(appBaseDirectory: _tempDir, localAppDataDirectory: _tempDir);
        var sessionService = new SessionService(paths);
        using var coordinator = new BackupCoordinator(sessionService);

        coordinator.EnqueueSaveBackup("tab1", "first");
        coordinator.EnqueueSaveBackup("tab1", "second");
        coordinator.EnqueueSaveBackup("tab2", "temporary");
        coordinator.EnqueueDeleteBackup("tab2");
        coordinator.EnqueueSaveSession(new SessionState { ActiveTabIndex = 1, NextUntitledNumber = 3 });
        coordinator.EnqueueSaveSettings(new AppSettings { FontSize = 14f, WordWrap = false, UiScalePercent = 125 });

        coordinator.FlushAndComplete(TimeSpan.FromSeconds(5));

        Assert.Equal("second", sessionService.ReadBackup("tab1"));
        Assert.False(sessionService.BackupExists("tab2"));

        var loadedSession = sessionService.LoadSession();
        Assert.Equal(1, loadedSession.ActiveTabIndex);
        Assert.Equal(3, loadedSession.NextUntitledNumber);

        var loadedSettings = sessionService.LoadSettings();
        Assert.Equal(14f, loadedSettings.FontSize);
        Assert.False(loadedSettings.WordWrap);
        Assert.Equal(125, loadedSettings.UiScalePercent);
    }

    [Fact]
    public void CorruptedSessionAndSettingsFilesArePreservedBeforeFallback()
    {
        var paths = new AppPaths(appBaseDirectory: _tempDir, localAppDataDirectory: _tempDir);
        var sessionService = new SessionService(paths);

        File.WriteAllText(paths.SettingsFilePath, "{ invalid json");
        File.WriteAllText(paths.SessionFilePath, "{ invalid json");

        var settings = sessionService.LoadSettings();
        var session = sessionService.LoadSession();

        Assert.NotNull(settings);
        Assert.NotNull(session);
        Assert.NotEmpty(Directory.GetFiles(paths.DataDirectory, "settings.json.corrupted.*"));
        Assert.NotEmpty(Directory.GetFiles(paths.DataDirectory, "session.json.corrupted.*"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
