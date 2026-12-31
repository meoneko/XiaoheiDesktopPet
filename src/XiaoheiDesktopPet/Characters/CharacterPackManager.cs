using System.IO;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Manages dynamic character pack discovery, single-active-pack RAM eviction,
/// Taskbar-appropriate DecodePixelHeight capping, and debounced hot-reload watching.
/// </summary>
public sealed class CharacterPackManager : ICharacterPackWatcher, IDisposable
{
    public const int DefaultDecodePixelHeight = 256;
    public static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan MissingPackRetry = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly CharacterPackDiskReader _diskReader;
    private readonly IDebounceScheduler _debounceScheduler;
    private readonly bool _ownsDebounceScheduler;
    private readonly TimeSpan _debounceDelay;
    private readonly TimeProvider _time;

    private CharacterSpritePack? _activePack;
    private string? _activePackId;
    private string? _missingPackId;
    private long _missingSince;
    private FileSystemWatcher? _watcher;
    private bool _disposed;

    public string CharactersRootDirectory { get; }
    public int MaxDecodePixelHeight { get; }

    public int ResidentPackCount
    {
        get
        {
            lock (_gate)
            {
                return _activePack != null ? 1 : 0;
            }
        }
    }

    public string? ActivePackId
    {
        get
        {
            lock (_gate)
            {
                return _activePackId;
            }
        }
    }

    public event EventHandler<CharacterPackReloadedEventArgs>? ActivePackReloaded;
    public event EventHandler? AvailablePacksChanged;

    public CharacterPackManager(
        string charactersRootDirectory,
        int maxDecodePixelHeight = DefaultDecodePixelHeight,
        TimeSpan? debounceDelay = null,
        IDebounceScheduler? debounceScheduler = null,
        TimeProvider? time = null)
    {
        if (string.IsNullOrWhiteSpace(charactersRootDirectory))
        {
            throw new ArgumentException("Characters root directory must be provided.", nameof(charactersRootDirectory));
        }

        if (maxDecodePixelHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDecodePixelHeight), "DecodePixelHeight must be positive.");
        }

        _time = time ?? TimeProvider.System;
        CharactersRootDirectory = charactersRootDirectory;
        MaxDecodePixelHeight = maxDecodePixelHeight;
        _diskReader = new CharacterPackDiskReader(maxDecodePixelHeight);
        _debounceDelay = debounceDelay ?? DefaultDebounceDelay;

        if (debounceScheduler != null)
        {
            _debounceScheduler = debounceScheduler;
            _ownsDebounceScheduler = false;
        }
        else
        {
            _debounceScheduler = new TimerDebounceScheduler();
            _ownsDebounceScheduler = true;
        }
    }

    /// <summary>
    /// Scans the characters root directory for valid character packs without decoding their bitmaps.
    /// </summary>
    public IReadOnlyList<DiscoveredCharacterPack> DiscoverPacks()
    {
        var discovered = new List<DiscoveredCharacterPack>();
        if (!Directory.Exists(CharactersRootDirectory))
        {
            return discovered;
        }

        string[] directories;
        try
        {
            directories = Directory.GetDirectories(CharactersRootDirectory);
        }
        catch
        {
            return discovered;
        }

        Array.Sort(directories, StringComparer.OrdinalIgnoreCase);

        foreach (string dir in directories)
        {
            DiscoveredCharacterPack? entry = _diskReader.TryInspectPackDirectory(dir);
            if (entry != null)
            {
                discovered.Add(entry);
            }
        }

        return discovered;
    }

    /// <summary>
    /// Returns the active pack for <paramref name="skinId"/>, evicting any previously cached pack
    /// so at most one character pack is resident in memory at any time.
    /// </summary>
    public CharacterSpritePack? GetPack(string skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
        {
            EvictAll();
            return null;
        }

        lock (_gate)
        {
            if ((_activePack != null) && string.Equals(_activePackId, skinId, StringComparison.OrdinalIgnoreCase))
            {
                return _activePack;
            }

            // Asked for on every frame. A change of the folder ends the wait; the time limit is for a pack whose
            // files were locked at the last change.
            if ((_watcher != null) && string.Equals(_missingPackId, skinId, StringComparison.OrdinalIgnoreCase)
                && (_time.GetElapsedTime(_missingSince) < MissingPackRetry))
            {
                return null;
            }

            // Single-active-pack memory policy: always evict previous pack before decoding the next.
            _activePack = null;
            _activePackId = null;

            CharacterSpritePack? loaded = _diskReader.TryLoadPack(CharactersRootDirectory, skinId);
            if (loaded != null)
            {
                _activePack = loaded;
                _activePackId = skinId;
            }

            _missingPackId = loaded == null ? skinId : null;
            _missingSince = _time.GetTimestamp();
            return loaded;
        }
    }

    /// <summary>
    /// Evicts any currently resident pack from the cache.
    /// </summary>
    public void EvictAll()
    {
        lock (_gate)
        {
            _activePack = null;
            _activePackId = null;
            _missingPackId = null;
        }
    }

    /// <summary>
    /// Starts watching the characters directory for rig.json, anim.json, sprite, and folder changes.
    /// </summary>
    public void StartWatching()
    {
        lock (_gate)
        {
            if (_disposed || (_watcher != null))
            {
                return;
            }

            if (!Directory.Exists(CharactersRootDirectory))
            {
                return;
            }

            var watcher = new FileSystemWatcher(CharactersRootDirectory)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite
                    | NotifyFilters.FileName
                    | NotifyFilters.DirectoryName
                    | NotifyFilters.CreationTime
                    | NotifyFilters.Size
            };

            watcher.Changed += OnWatcherEvent;
            watcher.Created += OnWatcherEvent;
            watcher.Deleted += OnWatcherEvent;
            watcher.Renamed += OnWatcherRenamed;
            watcher.Error += OnWatcherError;
            watcher.EnableRaisingEvents = true;

            _watcher = watcher;
        }
    }

    /// <summary>
    /// Stops watching the characters directory.
    /// </summary>
    public void StopWatching()
    {
        lock (_gate)
        {
            if (_watcher == null)
            {
                return;
            }

            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnWatcherEvent;
            _watcher.Created -= OnWatcherEvent;
            _watcher.Deleted -= OnWatcherEvent;
            _watcher.Renamed -= OnWatcherRenamed;
            _watcher.Error -= OnWatcherError;
            _watcher.Dispose();
            _watcher = null;
        }
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e)
    {
        if (IsRelevantPath(e.FullPath))
        {
            ScheduleDebouncedReload();
        }
    }

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        if (IsRelevantPath(e.FullPath) || IsRelevantPath(e.OldFullPath))
        {
            ScheduleDebouncedReload();
        }
    }

    // A full event buffer drops every waiting change, so which files changed is unknown: read the pack again.
    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        ScheduleDebouncedReload();
    }

    private static bool IsRelevantPath(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        string fileName = Path.GetFileName(fullPath);
        if (string.Equals(fileName, "rig.json", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, "anim.json", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Directory additions/removals directly under CharactersRootDirectory have no extension.
        return string.IsNullOrEmpty(Path.GetExtension(fileName));
    }

    private void ScheduleDebouncedReload()
    {
        _debounceScheduler.Schedule(_debounceDelay, ExecuteDebouncedReload);
    }

    private void ExecuteDebouncedReload()
    {
        string? activeId;
        CharacterSpritePack? reloadedPack = null;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _missingPackId = null;
            activeId = _activePackId;
            if (!string.IsNullOrWhiteSpace(activeId))
            {
                // The id stays when the files are half written, so that the next change loads the pack again.
                reloadedPack = _diskReader.TryLoadPack(CharactersRootDirectory, activeId);
                _activePack = reloadedPack;
            }
        }

        AvailablePacksChanged?.Invoke(this, EventArgs.Empty);

        if (!string.IsNullOrWhiteSpace(activeId))
        {
            ActivePackReloaded?.Invoke(this, new CharacterPackReloadedEventArgs(activeId, reloadedPack));
        }
    }

    public void Dispose()
    {
        StopWatching();

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _activePack = null;
            _activePackId = null;
        }

        if (_ownsDebounceScheduler)
        {
            _debounceScheduler.Dispose();
        }
    }
}
