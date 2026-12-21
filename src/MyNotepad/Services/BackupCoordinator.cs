using System.Threading.Channels;
using MyNotepad.Models;

namespace MyNotepad.Services;

/// <summary>
/// Serializes backup and session/settings persistence onto a single background worker
/// so disk flushes never block the UI thread while preserving write ordering.
/// </summary>
public sealed class BackupCoordinator : IDisposable
{
    private readonly SessionService _sessionService;
    private readonly Channel<WorkItem> _channel;
    private readonly Task _workerTask;
    private bool _disposed;

    public BackupCoordinator(SessionService sessionService)
    {
        _sessionService = sessionService;
        _channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        _workerTask = Task.Run(ProcessQueueAsync);
    }

    public void EnqueueSaveBackup(string tabId, string content)
    {
        if (_disposed)
        {
            _sessionService.SaveBackup(tabId, content);
            return;
        }

        _channel.Writer.TryWrite(new WorkItem(WorkKind.SaveBackup, tabId, content, null, null));
    }

    public void EnqueueDeleteBackup(string tabId)
    {
        if (_disposed)
        {
            _sessionService.DeleteBackup(tabId);
            return;
        }

        _channel.Writer.TryWrite(new WorkItem(WorkKind.DeleteBackup, tabId, null, null, null));
    }

    public void EnqueueSaveSession(SessionState stateSnapshot)
    {
        if (_disposed)
        {
            _sessionService.SaveSession(stateSnapshot);
            return;
        }

        _channel.Writer.TryWrite(new WorkItem(WorkKind.SaveSession, null, null, stateSnapshot, null));
    }

    public void EnqueueSaveSettings(AppSettings settings)
    {
        var snapshot = CloneSettings(settings);
        if (_disposed)
        {
            _sessionService.SaveSettings(snapshot);
            return;
        }

        _channel.Writer.TryWrite(new WorkItem(WorkKind.SaveSettings, null, null, null, snapshot));
    }

    public void FlushAndComplete(TimeSpan? timeout = null)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _channel.Writer.TryComplete();

        try
        {
            _workerTask.Wait(timeout ?? TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            AppLogger.Error("Error waiting for background backup worker to finish.", ex);
        }
    }

    public void Dispose()
    {
        FlushAndComplete();
    }

    private async Task ProcessQueueAsync()
    {
        await foreach (var item in _channel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                switch (item.Kind)
                {
                    case WorkKind.SaveBackup when item.TabId is not null && item.Content is not null:
                        _sessionService.SaveBackup(item.TabId, item.Content);
                        break;
                    case WorkKind.DeleteBackup when item.TabId is not null:
                        _sessionService.DeleteBackup(item.TabId);
                        break;
                    case WorkKind.SaveSession when item.SessionState is not null:
                        _sessionService.SaveSession(item.SessionState);
                        break;
                    case WorkKind.SaveSettings when item.Settings is not null:
                        _sessionService.SaveSettings(item.Settings);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error($"Background persistence task '{item.Kind}' failed.", ex);
            }
        }
    }

    private static AppSettings CloneSettings(AppSettings source) => new()
    {
        DisplayMode = source.DisplayMode,
        ThemeColor = source.ThemeColor,
        UiScalePercent = source.UiScalePercent,
        FontFamily = source.FontFamily,
        FontSize = source.FontSize,
        EditorZoom = source.EditorZoom,
        WordWrap = source.WordWrap,
        ShowLineNumbers = source.ShowLineNumbers,
        ShowWhitespace = source.ShowWhitespace,
        ShowEndOfLine = source.ShowEndOfLine,
        ShowToolbar = source.ShowToolbar,
        TabWidth = source.TabWidth,
        UseSpacesForTabs = source.UseSpacesForTabs,
        LargeFileThresholdMb = source.LargeFileThresholdMb,
        WindowX = source.WindowX,
        WindowY = source.WindowY,
        WindowWidth = source.WindowWidth,
        WindowHeight = source.WindowHeight,
        WindowMaximized = source.WindowMaximized,
        HasSavedWindowBounds = source.HasSavedWindowBounds,
        FavoriteFileLinks = source.FavoriteFileLinks
            .Select(link => new FavoriteFileLink { Name = link.Name, FilePath = link.FilePath })
            .ToList(),
        RecentFiles = [.. source.RecentFiles]
    };

    private enum WorkKind
    {
        SaveBackup,
        DeleteBackup,
        SaveSession,
        SaveSettings
    }

    private readonly record struct WorkItem(
        WorkKind Kind,
        string? TabId,
        string? Content,
        SessionState? SessionState,
        AppSettings? Settings);
}
