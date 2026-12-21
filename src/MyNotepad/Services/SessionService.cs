using System.Text;
using System.Text.Json;
using MyNotepad.Models;

namespace MyNotepad.Services;

public sealed class SessionService
{
    private const int MaxClosedTabs = 20;
    public const int MaxRecentFiles = 15;
    public const int MaxSearchHistory = 20;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly AppPaths _paths;

    public SessionService(AppPaths paths)
    {
        _paths = paths;
        _paths.EnsureDirectories();
    }

    public AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_paths.SettingsFilePath))
            {
                var json = File.ReadAllText(_paths.SettingsFilePath, Utf8NoBom);
                var loaded = JsonSerializer.Deserialize(json, AppJsonContext.Default.AppSettings);
                if (loaded is not null)
                {
                    loaded.UiScalePercent = UiScaleService.Normalize(loaded.UiScalePercent);
                    loaded.FavoriteFileLinks = SanitizeFavoriteFileLinks(loaded.FavoriteFileLinks);
                    loaded.RecentFiles = SanitizeRecentFiles(loaded.RecentFiles);
                    loaded.FindHistory = SanitizeSearchHistory(loaded.FindHistory);
                    loaded.ReplaceHistory = SanitizeSearchHistory(loaded.ReplaceHistory);
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load settings.json; preserving corrupted copy.", ex);
            PreserveCorruptedFile(_paths.SettingsFilePath);
        }

        return new AppSettings();
    }

    public void SaveSettings(AppSettings settings)
    {
        settings.UiScalePercent = UiScaleService.Normalize(settings.UiScalePercent);
        settings.FavoriteFileLinks = SanitizeFavoriteFileLinks(settings.FavoriteFileLinks);
        settings.RecentFiles = SanitizeRecentFiles(settings.RecentFiles);
        settings.FindHistory = SanitizeSearchHistory(settings.FindHistory);
        settings.ReplaceHistory = SanitizeSearchHistory(settings.ReplaceHistory);
        _paths.EnsureDirectories();
        var json = JsonSerializer.Serialize(settings, AppJsonContext.Default.AppSettings);
        WriteTextAtomic(_paths.SettingsFilePath, json);
    }

    public static List<FavoriteFileLink> SanitizeFavoriteFileLinks(IEnumerable<FavoriteFileLink>? links)
    {
        var result = new List<FavoriteFileLink>();
        if (links is null)
        {
            return result;
        }

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var link in links)
        {
            if (link is null || string.IsNullOrWhiteSpace(link.FilePath))
            {
                continue;
            }

            var trimmedPath = link.FilePath.Trim();
            if (!seenPaths.Add(trimmedPath))
            {
                continue;
            }

            var trimmedName = link.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(trimmedName))
            {
                trimmedName = Path.GetFileName(trimmedPath);
                if (string.IsNullOrEmpty(trimmedName))
                {
                    trimmedName = trimmedPath;
                }
            }

            result.Add(new FavoriteFileLink
            {
                Name = trimmedName,
                FilePath = trimmedPath
            });
        }

        return result;
    }

    public static List<string> SanitizeRecentFiles(IEnumerable<string>? paths, int maxCount = MaxRecentFiles)
    {
        var result = new List<string>();
        if (paths is null || maxCount <= 0)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var trimmed = path.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
                if (result.Count >= maxCount)
                {
                    break;
                }
            }
        }

        return result;
    }

    public static void RecordRecentFile(List<string> recentFiles, string filePath, int maxCount = MaxRecentFiles)
    {
        if (string.IsNullOrWhiteSpace(filePath) || maxCount <= 0)
        {
            return;
        }

        var trimmed = filePath.Trim();
        recentFiles.RemoveAll(p => string.Equals(p, trimmed, StringComparison.OrdinalIgnoreCase));
        recentFiles.Insert(0, trimmed);

        if (recentFiles.Count > maxCount)
        {
            recentFiles.RemoveRange(maxCount, recentFiles.Count - maxCount);
        }
    }

    public static List<string> SanitizeSearchHistory(IEnumerable<string>? entries, int maxCount = MaxSearchHistory)
    {
        var result = new List<string>();
        if (entries is null || maxCount <= 0)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (string.IsNullOrEmpty(entry))
            {
                continue;
            }

            if (seen.Add(entry))
            {
                result.Add(entry);
                if (result.Count >= maxCount)
                {
                    break;
                }
            }
        }

        return result;
    }

    public static void RecordSearchHistory(List<string> history, string value, int maxCount = MaxSearchHistory)
    {
        if (string.IsNullOrEmpty(value) || maxCount <= 0)
        {
            return;
        }

        history.RemoveAll(item => string.Equals(item, value, StringComparison.Ordinal));
        history.Insert(0, value);

        if (history.Count > maxCount)
        {
            history.RemoveRange(maxCount, history.Count - maxCount);
        }
    }

    public SessionState LoadSession()
    {
        try
        {
            if (File.Exists(_paths.SessionFilePath))
            {
                var json = File.ReadAllText(_paths.SessionFilePath, Utf8NoBom);
                var loaded = JsonSerializer.Deserialize(json, AppJsonContext.Default.SessionState);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load session.json; preserving corrupted copy.", ex);
            PreserveCorruptedFile(_paths.SessionFilePath);
        }

        return new SessionState();
    }

    public void SaveSession(SessionState state)
    {
        _paths.EnsureDirectories();
        var json = JsonSerializer.Serialize(state, AppJsonContext.Default.SessionState);
        WriteTextAtomic(_paths.SessionFilePath, json);
    }

    public void SaveBackup(string tabId, string content)
    {
        _paths.EnsureDirectories();
        var path = _paths.GetBackupFilePath(tabId);
        WriteTextAtomic(path, content);
    }

    public bool BackupExists(string tabId) => File.Exists(_paths.GetBackupFilePath(tabId));

    public string? ReadBackup(string tabId)
    {
        var path = _paths.GetBackupFilePath(tabId);
        if (!File.Exists(path))
        {
            return null;
        }

        return File.ReadAllText(path, Utf8NoBom);
    }

    public void DeleteBackup(string tabId)
    {
        var path = _paths.GetBackupFilePath(tabId);
        TryDeleteFile(path);
    }

    public ClosedTabRecord RecordClosedTab(
        TabDocument doc,
        string? contentSnapshot,
        List<ClosedTabRecord> closedTabs)
    {
        _paths.EnsureDirectories();

        var hasTrash = false;
        if (doc.IsUntitled || doc.IsDirty)
        {
            var trashPath = _paths.GetTrashFilePath(doc.Id);
            if (contentSnapshot is not null)
            {
                WriteTextAtomic(trashPath, contentSnapshot);
                hasTrash = true;
            }
            else if (BackupExists(doc.Id))
            {
                File.Copy(_paths.GetBackupFilePath(doc.Id), trashPath, overwrite: true);
                hasTrash = true;
            }
        }

        DeleteBackup(doc.Id);

        var record = new ClosedTabRecord
        {
            Id = doc.Id,
            Title = doc.Title,
            FilePath = doc.FilePath,
            WasDirty = doc.IsDirty,
            HasTrashBackup = hasTrash,
            EncodingName = doc.EncodingName,
            EolMode = doc.EolMode,
            LanguageId = doc.LanguageId,
            CaretPosition = doc.CaretPosition,
            FirstVisibleLine = doc.FirstVisibleLine,
            ClosedAtUtc = DateTime.UtcNow
        };

        closedTabs.Add(record);

        while (closedTabs.Count > MaxClosedTabs)
        {
            var oldest = closedTabs[0];
            closedTabs.RemoveAt(0);
            TryDeleteFile(_paths.GetTrashFilePath(oldest.Id));
        }

        return record;
    }

    public (ClosedTabRecord? Record, string? Content) PopClosedTab(List<ClosedTabRecord> closedTabs)
    {
        if (closedTabs.Count == 0)
        {
            return (null, null);
        }

        var lastIndex = closedTabs.Count - 1;
        var record = closedTabs[lastIndex];
        closedTabs.RemoveAt(lastIndex);

        string? content = null;
        if (record.HasTrashBackup)
        {
            var trashPath = _paths.GetTrashFilePath(record.Id);
            if (File.Exists(trashPath))
            {
                content = File.ReadAllText(trashPath, Utf8NoBom);
                TryDeleteFile(trashPath);
            }
        }

        return (record, content);
    }

    public void CleanupOrphanedFiles(IEnumerable<string> activeTabIds, IEnumerable<string> closedTabIds)
    {
        var activeSet = new HashSet<string>(activeTabIds, StringComparer.OrdinalIgnoreCase);
        var closedSet = new HashSet<string>(closedTabIds, StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(_paths.BackupDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(_paths.BackupDirectory, "*.bak"))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (!activeSet.Contains(id))
                {
                    TryDeleteFile(file);
                }
            }
        }

        if (Directory.Exists(_paths.TrashDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(_paths.TrashDirectory, "*.bak"))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (!closedSet.Contains(id))
                {
                    TryDeleteFile(file);
                }
            }
        }
    }

    public static void WriteTextAtomic(string targetPath, string content)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, Utf8NoBom))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    private static void PreserveCorruptedFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                var backupPath = $"{filePath}.corrupted.{stamp}";
                File.Copy(filePath, backupPath, overwrite: true);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"Could not preserve corrupted file '{filePath}'.", ex);
        }
    }

    private static void TryDeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup
        }
    }
}
