using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Services;

public sealed class PortableJsonFile : IDisposable
{
    public const string VersionProperty = "schemaVersion";

    private static readonly TimeSpan WriteDelay = TimeSpan.FromMilliseconds(500);
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
    private static readonly JsonDocumentOptions NoDuplicates = new() { AllowDuplicateProperties = false };

    private enum FileState { Missing, Valid, Corrupt, Newer, Inaccessible }

    private readonly string _path;
    private readonly string _backupPath;
    private readonly int _schemaVersion;
    private readonly IDebounceScheduler _scheduler;
    private readonly bool _keepsUnknownContent;
    private readonly object _gate = new();
    private JsonObject? _pending;
    private bool _isReadOnly;

    public PortableJsonFile(
        string path, int schemaVersion, IDebounceScheduler scheduler, bool keepsUnknownContent = false)
    {
        _path = path;
        _backupPath = path + ".bak";
        _schemaVersion = schemaVersion;
        _scheduler = scheduler;
        _keepsUnknownContent = keepsUnknownContent;
    }

    public FileLoadOutcome Load(out JsonObject? document)
    {
        lock (_gate)
        {
            FileState state = Read(_path, out document);
            if (state is FileState.Newer or FileState.Inaccessible)
            {
                return StopSaving(state);
            }

            // A corrupt file that cannot be moved away would be copied over the backup by the next save.
            if ((state == FileState.Corrupt) && !TrySetAside())
            {
                _isReadOnly = true;
            }

            FileState backupState = Read(_backupPath, out JsonObject? backup);
            if (backupState == FileState.Newer)
            {
                return StopSaving(backupState);
            }

            if (state == FileState.Valid)
            {
                return FileLoadOutcome.Ok;
            }

            if (backupState == FileState.Inaccessible)
            {
                return StopSaving(backupState);
            }

            document = backup;
            if (state == FileState.Missing)
            {
                return FileLoadOutcome.Ok;
            }

            if (_isReadOnly)
            {
                return FileLoadOutcome.Inaccessible;
            }

            return backupState == FileState.Valid ? FileLoadOutcome.RestoredFromBackup : FileLoadOutcome.LostWithoutBackup;
        }
    }

    public void Save(JsonObject document)
    {
        lock (_gate)
        {
            if (_isReadOnly)
            {
                return;
            }

            document.Insert(0, VersionProperty, _schemaVersion);
            _pending = document;
        }

        _scheduler.Schedule(WriteDelay, Flush);
    }

    public void Flush() => TryFlush();

    // False while the latest document is not on disk.
    public bool TryFlush()
    {
        lock (_gate)
        {
            if ((_pending != null) && TryWrite(_pending))
            {
                _pending = null;
            }

            return !_isReadOnly && (_pending == null);
        }
    }

    public void Dispose()
    {
        Flush();
        _scheduler.Dispose();
    }

    private FileLoadOutcome StopSaving(FileState state)
    {
        _isReadOnly = true;
        return state == FileState.Newer ? FileLoadOutcome.NewerVersion : FileLoadOutcome.Inaccessible;
    }

    // Returns false to keep the document pending, so the next change or the exit flush tries again.
    private bool TryWrite(JsonObject document)
    {
        string temporaryPath = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            new FileInfo(_path).Directory?.Create();
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew))
            {
                stream.Write(Encoding.UTF8.GetBytes(document.ToJsonString(WriteOptions)));
                stream.Flush(flushToDisk: true);
            }

            FileState current = Read(_path, out _);
            if (current is FileState.Newer or FileState.Inaccessible)
            {
                return false;
            }

            if ((current == FileState.Corrupt) && !TrySetAside())
            {
                return false;
            }

            if (File.Exists(_path))
            {
                File.Replace(temporaryPath, _path, _backupPath);
            }
            else
            {
                File.Move(temporaryPath, _path);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            TryDelete(temporaryPath);
        }
    }

    private FileState Read(string path, out JsonObject? document)
    {
        document = null;
        try
        {
            string text = File.ReadAllText(path);
            JsonDocumentOptions options = _keepsUnknownContent ? NoDuplicates : default;
            if (JsonNode.Parse(text, documentOptions: options) is not JsonObject parsed
                || parsed[VersionProperty] is not JsonValue value
                || !value.TryGetValue(out int version)
                || (version < 1))
            {
                return FileState.Corrupt;
            }

            if (version > _schemaVersion)
            {
                return FileState.Newer;
            }

            // Throws for text anywhere in the file that could not be written back.
            if (_keepsUnknownContent)
            {
                _ = parsed.ToJsonString();
            }

            document = parsed;
            return FileState.Valid;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return FileState.Missing;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return FileState.Inaccessible;
        }
        // On first access JsonObject throws ArgumentException for a duplicated property name, and
        // InvalidOperationException for one holding half of a surrogate pair.
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            return FileState.Corrupt;
        }
    }

    private bool TrySetAside()
    {
        string target = _path + ".corrupt";
        for (int copy = 2; File.Exists(target); copy++)
        {
            target = $"{_path}.corrupt-{copy}";
        }

        try
        {
            File.Move(_path, target);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
