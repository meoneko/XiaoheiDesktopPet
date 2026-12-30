using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Connectors;

// Another program's config file. Every change leaves the file it replaced beside it, or changes nothing.
public sealed class ConfigFile
{
    // An agent that saves its config while it is read here must not fail.
    private const FileShare OwnerMayWrite = FileShare.ReadWrite | FileShare.Delete;
    private const string BackupSuffix = ".bak";

    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly Func<string, string?> _linkTarget;
    private readonly Action? _beforeReplace;

    public ConfigFile(
        string path, TimeProvider time, Func<string, string?>? linkTarget = null, Action? beforeReplace = null)
    {
        _path = path;
        _time = time;
        _linkTarget = linkTarget ?? FinalLinkTarget;
        _beforeReplace = beforeReplace;
    }

    public bool IsLink => _linkTarget(_path) != null;

    // Null when there is no file. A link to nothing is not that: it throws.
    public byte[]? Read()
    {
        string? link = _linkTarget(_path);
        return link == null ? ReadOrNull(_path) : ReadShared(link);
    }

    // Newest first.
    public string[] Backups()
    {
        string target = _linkTarget(_path) ?? _path;
        return new FileInfo(target).Directory is { Exists: true } folder
            ? folder.GetFiles($"{Path.GetFileName(target)}.*{BackupSuffix}")
                .Select(file => file.FullName)
                .OrderByDescending(Path.GetFileNameWithoutExtension, StringComparer.Ordinal)
                .ToArray()
            : Array.Empty<string>();
    }

    // The edit gets null for no file, and returns null to take the file away.
    public ConfigWrite Change(Func<byte[]?, byte[]?> edit)
    {
        try
        {
            string? link = _linkTarget(_path);
            if ((link != null) && !File.Exists(link))
            {
                return new ConfigWrite(ConfigOutcome.Unavailable);
            }

            string target = link ?? _path;
            byte[]? current = ReadOrNull(target);
            byte[]? next = edit(current);
            if (IsSame(current, next))
            {
                return new ConfigWrite(ConfigOutcome.Unchanged);
            }

            if (current != null)
            {
                if (File.GetAttributes(target).HasFlag(FileAttributes.ReadOnly))
                {
                    return new ConfigWrite(ConfigOutcome.ReadOnly);
                }

                // Replacing one name of a file leaves its other names with the old content.
                if (NameCount(target) > 1)
                {
                    return new ConfigWrite(ConfigOutcome.HardLinked);
                }
            }

            return Swap(target, current, next);
        }
        catch (JsonException)
        {
            return new ConfigWrite(ConfigOutcome.Invalid);
        }
        catch (NameTakenException)
        {
            return new ConfigWrite(ConfigOutcome.NameTaken);
        }
        catch (InvalidDataException)
        {
            return new ConfigWrite(ConfigOutcome.UnexpectedShape);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ConfigWrite(ConfigOutcome.Unavailable);
        }
    }

    private ConfigWrite Swap(string target, byte[]? current, byte[]? next)
    {
        string temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (next != null)
            {
                WriteBeside(temporary, target, current != null, next);
            }

            if (!IsSame(ReadOrNull(target), current))
            {
                return new ConfigWrite(ConfigOutcome.ChangedMeanwhile);
            }

            _beforeReplace?.Invoke();
            return current == null
                ? Create(temporary, target)
                : Replace(next == null ? null : temporary, target, current);
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    // Under the original's permissions from the first byte: the content may hold keys.
    private static void WriteBeside(string temporary, string target, bool hasOriginal, byte[] content)
    {
        var file = new FileInfo(temporary);
        file.Directory?.Create();
        using FileStream stream = hasOriginal
            ? file.Create(
                FileMode.CreateNew,
                FileSystemRights.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.None,
                new FileInfo(target).GetAccessControl(AccessControlSections.Access))
            : file.Open(FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(content);
        stream.Flush(flushToDisk: true);
    }

    private static ConfigWrite Create(string temporary, string target)
    {
        try
        {
            File.Move(temporary, target);
            return new ConfigWrite(ConfigOutcome.Changed);
        }
        catch (IOException) when (File.Exists(target))
        {
            return new ConfigWrite(ConfigOutcome.ChangedMeanwhile);
        }
    }

    // The old file itself becomes the backup, with its permissions, and whatever was written to it in the
    // last moment is in there too.
    private ConfigWrite Replace(string? temporary, string target, byte[] current)
    {
        string backup = NewBackupPath(target);
        try
        {
            if (temporary == null)
            {
                File.Move(target, backup);
            }
            else
            {
                File.Replace(temporary, target, backup);
            }
        }
        catch (IOException) when (!File.Exists(target) && File.Exists(backup))
        {
            // Windows can fail with the old file already renamed.
            File.Move(backup, target);
            throw;
        }

        return PutBackIfOthers(target, backup, current);
    }

    private static ConfigWrite PutBackIfOthers(string target, string backup, byte[] expected)
    {
        bool isExpected;
        try
        {
            isExpected = IsSame(File.ReadAllBytes(backup), expected);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program still holds it open for writing, so it is theirs.
            isExpected = false;
        }

        if (!isExpected)
        {
            try
            {
                File.Move(backup, target, overwrite: true);
                return new ConfigWrite(ConfigOutcome.ChangedMeanwhile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The swap is done and cannot be undone; what was there is in the backup.
            }
        }

        return new ConfigWrite(ConfigOutcome.Changed, backup);
    }

    private string NewBackupPath(string target)
    {
        string stem = $"{target}.{_time.GetLocalNow():yyyyMMdd-HHmmss}";
        string backup = stem + BackupSuffix;
        for (int copy = 2; File.Exists(backup); copy++)
        {
            backup = $"{stem}-{copy}{BackupSuffix}";
        }

        return backup;
    }

    private static bool IsSame(byte[]? one, byte[]? other)
        => (one == null) || (other == null) ? one == other : one.AsSpan().SequenceEqual(other);

    private static byte[] ReadShared(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, OwnerMayWrite);
        using var content = new MemoryStream();
        file.CopyTo(content);
        return content.ToArray();
    }

    private static byte[]? ReadOrNull(string path)
    {
        try
        {
            return ReadShared(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static string? FinalLinkTarget(string path)
        => new FileInfo(path).LinkTarget == null
            ? null
            : File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName;

    private static uint NameCount(string path)
    {
        using SafeFileHandle handle = File.OpenHandle(path, share: OwnerMayWrite);
        return GetFileInformationByHandle(handle, out FileInformation information) ? information.Links : 1;
    }

    private static void TryDelete(string? path)
    {
        try
        {
            if (path != null)
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct FileInformation
    {
        public uint Attributes;
        public long Created;
        public long Accessed;
        public long Written;
        public uint Volume;
        public uint SizeHigh;
        public uint SizeLow;
        public uint Links;
        public uint IndexHigh;
        public uint IndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);
}
