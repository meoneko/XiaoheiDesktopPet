using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

// What the row claims is what the last read of the file said.
public sealed class ConnectorViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ToolConnector _connector;
    private readonly ConnectorTexts _texts;
    private readonly SettingsStore _settings;
    private readonly CompanionHub _hub;
    private readonly Action<string> _copy;
    private ConnectorSnapshot? _found;
    private int _reads;
    private bool _isBusy;

    public string? Message { get; private set; }

    // The latest button press, for whoever has to wait for it.
    public Task Pending { get; private set; } = Task.CompletedTask;

    public string FilePath => _connector.ConfigPath ?? string.Empty;

    public string Title => _texts.Title;

    public string Heading => _texts.Heading;

    public string FileLabel => _texts.FileLabel;

    public string? Warning => _texts.Warning;

    public string DisconnectText => _texts.DisconnectText;

    public string CopyText => _texts.CopyText;

    public string Reports => _texts.Reports;

    public ConnectorState? State => _found?.State;

    public string StateText => _found?.State switch
    {
        null => ConnectorLabels.Checking,
        ConnectorState.NotFound => _texts.NotFound,
        ConnectorState.Connected => _texts.Connected,
        ConnectorState.OtherFolder => ConnectorLabels.OtherFolder,
        ConnectorState.OutOfDate => McpLabels.OutOfDate,
        ConnectorState.NameTaken => McpLabels.NameTaken,
        ConnectorState.Unreadable => _texts.Problem(_found.Problem ?? ConfigOutcome.Unavailable),
        _ => _found.HasOwnEntries ? ConnectorLabels.PartlyConnected : _texts.NotConnected
    };

    public string ConnectText
    {
        get
        {
            if (_found?.State == ConnectorState.OtherFolder)
            {
                return ConnectorLabels.Repair;
            }

            bool isStale = (_found?.State == ConnectorState.OutOfDate) || (_found?.IsOutdated == true);
            return isStale ? _texts.UpdateText : _texts.ConnectText;
        }
    }

    private bool IsCopyOnly => _texts.CopyOnlyWhenUnreadable && (_found?.State == ConnectorState.Unreadable);

    public bool CanConnect => CanCopy
        && !_isBusy
        && !IsCopyOnly
        && (FilePath.Length > 0)
        && (_found?.State != ConnectorState.NotFound)
        && (_found?.State != ConnectorState.NameTaken)
        && ((_found?.State != ConnectorState.Connected) || _found.IsOutdated);

    // An unreadable file cannot say, and pressing it says why.
    public bool CanDisconnect => !_isBusy
        && !IsCopyOnly
        && (FilePath.Length > 0)
        && ((_found?.HasOwnEntries == true) || (_found?.State == ConnectorState.Unreadable));

    // Pasted by hand, the entries would do the same harm as installed ones.
    public bool CanCopy => (_found?.CanBeCommand == true) && _connector.Supports(_found.Version);

    public IReadOnlyList<string> Notes
    {
        get
        {
            var notes = new List<string>();
            if (_found?.OtherExe is string other)
            {
                notes.Add(ConnectorLabels.OtherPet(other));
            }

            if (_found?.HooksDisabled == true)
            {
                notes.Add(_texts.HooksDisabled);
            }

            if (_found?.CanBeCommand == false)
            {
                notes.Add(_found.HasUnsafePath ? ConnectorLabels.UnsafePath : ConnectorLabels.NotThePetProgram);
            }

            if ((_found != null) && (_found.State != ConnectorState.NotFound))
            {
                notes.AddRange(_texts.Notes(_found));
            }

            notes.AddRange(_texts.ClosingNotes);
            return notes;
        }
    }

    // Set only while entries of ours are in the file and nothing would hear them.
    public string? ServerText
    {
        get
        {
            if (_found?.HasOwnEntries != true)
            {
                return null;
            }

            return _hub.Status switch
            {
                CompanionServerStatus.Running => null,
                CompanionServerStatus.Off => _texts.ServerOff,
                _ => CompanionViewModel.StatusFor(_hub)
            };
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ConnectorViewModel(ToolConnector connector, SettingsStore settings, CompanionHub hub, Action<string> copy)
    {
        _connector = connector;
        _texts = ConnectorTexts.For(connector);
        _settings = settings;
        _hub = hub;
        _copy = copy;
        _hub.Changed += Announce;
        _settings.Changed += OnSettingsChanged;
    }

    public void Dispose()
    {
        _hub.Changed -= Announce;
        _settings.Changed -= OnSettingsChanged;
    }

    public async Task RefreshAsync()
    {
        int read = ++_reads;
        ConnectorSnapshot found;
        try
        {
            found = await Task.Run(_connector.Inspect);
        }
        catch (Exception)
        {
            // Left at "checking", the row would offer nothing at all.
            found = new ConnectorSnapshot(ConnectorState.Unreadable) { Problem = ConfigOutcome.Unavailable };
        }

        // A slower, older read must not undo a newer one.
        if (read == _reads)
        {
            _found = found;
            Announce();
        }
    }

    public Task ConnectAsync() => Pending = ChangeAsync(_connector.Connect, isConnecting: true);

    public Task DisconnectAsync() => Pending = ChangeAsync(_connector.Disconnect, isConnecting: false);

    public Task CopyAsync() => Pending = CopySnippetAsync();

    private async Task ChangeAsync(Func<ConfigWrite> change, bool isConnecting)
    {
        _isBusy = true;
        Message = null;
        Announce();
        try
        {
            ConfigWrite write = await Task.Run(change);
            Message = Describe(write, isConnecting);
            if (isConnecting && (write.Outcome is ConfigOutcome.Changed or ConfigOutcome.Unchanged))
            {
                _settings.Update(settings => settings with { CompanionServer = true });
            }
        }
        catch (Exception)
        {
            // A button must answer whatever went wrong; nobody awaits this task to hear of it.
            Message = ConnectorLabels.Failed;
        }
        finally
        {
            _isBusy = false;
        }

        await RefreshAsync();
    }

    private async Task CopySnippetAsync()
    {
        try
        {
            _copy(await Task.Run(_connector.Snippet));
            Message = _texts.Copied;
        }
        catch (ExternalException)
        {
            Message = ConnectorLabels.ClipboardBusy;
        }
        catch (Exception)
        {
            Message = ConnectorLabels.Failed;
        }

        Announce();
    }

    private string Describe(ConfigWrite write, bool isConnecting) => write.Outcome switch
    {
        ConfigOutcome.Changed => isConnecting
            ? _texts.ConnectedNow(write.BackupPath)
            : _texts.DisconnectedNow(write.BackupPath),
        ConfigOutcome.Unchanged => ConnectorLabels.NothingToChange,
        _ when CanCopy => $"{_texts.Refused(write.Outcome)} {ConnectorLabels.CanStillCopy}",
        _ => _texts.Refused(write.Outcome)
    };

    // An MCP entry names the port, so the row is read again when that changes.
    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if (current.CompanionPort != previous.CompanionPort)
        {
            Message = null;
            _ = RefreshAsync();
        }
    }

    // Everything here follows from the same few facts, so it is all said again at once.
    private void Announce() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
