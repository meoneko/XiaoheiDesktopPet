using System.IO;
using System.Text;
using System.Text.Json;

namespace XiaoheiDesktopPet.Connectors;

// What installing our hooks into any tool shares. Everything public reads or writes the disk, so a window calls
// it off its own thread.
public abstract class ToolConnector
{
    private const string PetExeName = "XiaoheiDesktopPet.exe";
    private const string HostExeName = "dotnet.exe";
    private const int BackupsSearched = 10;

    private readonly string? _directory;
    private readonly ConfigFile? _file;

    public string? ConfigPath { get; }

    protected string ExePath { get; }

    private protected static byte[] NothingYet => "{}\n"u8.ToArray();

    private protected ToolConnector(
        string? configDirectory,
        string configName,
        string exePath,
        TimeProvider time,
        Func<string, string?>? linkTarget)
    {
        _directory = configDirectory;
        ExePath = exePath;
        if (configDirectory != null)
        {
            ConfigPath = Path.Combine(configDirectory, configName);
            _file = new ConfigFile(ConfigPath, time, linkTarget);
        }
    }

    public ConnectorSnapshot Inspect()
    {
        (bool isPresent, Version? version) = Find();
        ConnectorSnapshot unreadable = WithProgramFacts(
            new ConnectorSnapshot(ConnectorState.Unreadable) { Version = version });
        if (_file == null)
        {
            return unreadable with { Problem = ConfigOutcome.Unsupported };
        }

        try
        {
            byte[]? content = _file.Read();
            if ((content == null) && !IsFound(isPresent))
            {
                return unreadable with { State = ConnectorState.NotFound };
            }

            return WithProgramFacts(Describe(content ?? NothingYet, version));
        }
        catch (JsonException)
        {
            return unreadable with { Problem = ConfigOutcome.Invalid };
        }
        catch (InvalidDataException)
        {
            return unreadable with { Problem = ConfigOutcome.UnexpectedShape };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return unreadable with { Problem = ConfigOutcome.Unavailable };
        }
    }

    public ConfigWrite Connect()
    {
        (bool isPresent, Version? version) = Find();
        if ((_file == null) || !Supports(version) || !CanBeCommand)
        {
            return new ConfigWrite(ConfigOutcome.Unsupported);
        }

        if (!IsFound(isPresent))
        {
            return new ConfigWrite(ConfigOutcome.Unavailable);
        }

        return _file.Change(content => Connected(content ?? NothingYet, version));
    }

    public ConfigWrite Disconnect()
        => _file?.Change(content => content == null ? null : Disconnected(_file, content))
            ?? new ConfigWrite(ConfigOutcome.Unsupported);

    // The same entries for someone who would rather paste them.
    public string Snippet() => Encoding.UTF8.GetString(Connected(NothingYet, Find().Version));

    public virtual bool Supports(Version? version) => true;

    protected virtual bool CanBeCommand
    {
        get
        {
            string name = Path.GetFileName(ExePath);
            return (name.Length > 0) && !name.Equals(HostExeName, StringComparison.OrdinalIgnoreCase);
        }
    }

    protected bool IsPetProgram(string path)
    {
        string name = Path.GetFileName(path);
        return name.Equals(PetExeName, StringComparison.OrdinalIgnoreCase)
            || name.Equals(Path.GetFileName(ExePath), StringComparison.OrdinalIgnoreCase);
    }

    protected virtual ConnectorSnapshot WithProgramFacts(ConnectorSnapshot found)
        => found with { CanBeCommand = CanBeCommand };

    // Whether the tool is on this machine, and its version where one can be read without running it.
    protected abstract (bool IsPresent, Version? Version) Find();

    protected abstract ConnectorSnapshot Describe(byte[] content, Version? version);

    protected abstract byte[] Connected(byte[] content, Version? version);

    protected abstract bool HasOwn(byte[] content);

    protected abstract bool IsConnectingOf(byte[] original, byte[] connected);

    // "before" is the newest backup without our entries, when there is one.
    protected abstract byte[] Removed(byte[] content, byte[]? before);

    private protected virtual bool IsFound(bool isPresent) => isPresent || Directory.Exists(_directory);

    // With nothing else changed since it was connected, the file from before comes back byte for byte.
    private byte[]? Disconnected(ConfigFile file, byte[] content)
    {
        if (!HasOwn(content))
        {
            return content;
        }

        byte[]? before = null;
        foreach (string backup in file.Backups().Take(BackupsSearched))
        {
            if (WithoutOurs(backup) is not byte[] original)
            {
                continue;
            }

            if (IsConnectingOf(original, content))
            {
                return original;
            }

            before ??= original;
        }

        // A file connecting made goes again, unless it is the far end of a link, which would be left pointing
        // at nothing.
        bool isOursAlone = (before == null) && IsConnectingOf(NothingYet, content) && !file.IsLink;
        return isOursAlone ? null : Removed(content, before);
    }

    private byte[]? WithoutOurs(string backup)
    {
        try
        {
            byte[] original = File.ReadAllBytes(backup);
            return HasOwn(original) ? null : original;
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return null;
        }
    }
}
