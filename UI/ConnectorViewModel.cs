using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

// What the row claims is what the last read of the file said.
public sealed class ConnectorViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ClaudeCodeConnector _connector;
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

    public string StateText => _found?.State switch
    {
        null => ConnectorLabels.Checking,
        ConnectorState.NotFound => ConnectorLabels.NotFound,
        ConnectorState.Connected => ConnectorLabels.Connected,
        ConnectorState.OtherFolder => ConnectorLabels.OtherFolder,
        ConnectorState.Unreadable => ConnectorLabels.Problem(_found.Problem ?? ConfigOutcome.Unavailable),
        _ => _found.HasOwnEntries ? ConnectorLabels.PartlyConnected : ConnectorLabels.NotConnected
    };

    public string ConnectText
    {
        get
        {
            if (_found?.State == ConnectorState.OtherFolder)
            {
                return ConnectorLabels.Repair;
            }

            return _found?.IsOutdated == true ? ConnectorLabels.Update : ConnectorLabels.Connect;
        }
    }

    public bool CanConnect => CanCopy
        && !_isBusy
        && (FilePath.Length > 0)
        && (_found?.State != ConnectorState.NotFound)
        && ((_found?.State != ConnectorState.Connected) || _found.IsOutdated);

    // An unreadable file cannot say, and pressing it says why.
    public bool CanDisconnect => !_isBusy
        && (FilePath.Length > 0)
        && ((_found?.HasOwnEntries == true) || (_found?.State == ConnectorState.Unreadable));

    // Pasted by hand, the entries would do the same harm as installed ones.
    public bool CanCopy => (_found?.CanBeCommand == true) && !ClaudeCodeConnector.IsTooOld(_found.Version);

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
                notes.Add(ConnectorLabels.HooksDisabled);
            }

            if (_found?.CanBeCommand == false)
            {
                notes.Add(ConnectorLabels.NotThePetProgram);
            }

            if ((_found != null) && (_found.State != ConnectorState.NotFound))
            {
                AddVersionNote(notes, _found.Version);
            }

            notes.Add(ConnectorLabels.WhatConnectingDoes);
            notes.Add(ConnectorLabels.DisconnectBeforeMoving);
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
                CompanionServerStatus.PortBusy => SettingLabels.CompanionPortBusy(_hub.Port),
                CompanionServerStatus.TokenUnavailable => SettingLabels.CompanionTokenUnavailable,
                CompanionServerStatus.Failed => SettingLabels.CompanionFailed(_hub.Port),
                _ => ConnectorLabels.ServerOff
            };
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ConnectorViewModel(
        ClaudeCodeConnector connector, SettingsStore settings, CompanionHub hub, Action<string> copy)
    {
        _connector = connector;
        _settings = settings;
        _hub = hub;
        _copy = copy;
        _hub.Changed += Announce;
    }

    public void Dispose() => _hub.Changed -= Announce;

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
        string snippet = await Task.Run(_connector.Snippet);
        try
        {
            _copy(snippet);
            Message = ConnectorLabels.Copied;
        }
        catch (ExternalException)
        {
            Message = ConnectorLabels.ClipboardBusy;
        }

        Announce();
    }

    private string Describe(ConfigWrite write, bool isConnecting) => write.Outcome switch
    {
        ConfigOutcome.Changed => isConnecting
            ? ConnectorLabels.ConnectedNow(write.BackupPath)
            : ConnectorLabels.Disconnected(write.BackupPath),
        ConfigOutcome.Unchanged => ConnectorLabels.NothingToChange,
        _ when (_found?.CanBeCommand == true) && !ClaudeCodeConnector.IsTooOld(_found.Version)
            => $"{ConnectorLabels.Refused(write.Outcome)} {ConnectorLabels.CanStillCopy}",
        _ => ConnectorLabels.Refused(write.Outcome)
    };

    private static void AddVersionNote(List<string> notes, Version? version)
    {
        if (version == null)
        {
            notes.Add(ConnectorLabels.UnknownVersion);
        }
        else if (ClaudeCodeConnector.IsTooOld(version))
        {
            notes.Add(ConnectorLabels.TooOld(version));
        }
        else if (version < ClaudeCodeConnector.FirstWithInterrupt)
        {
            notes.Add(ConnectorLabels.NoInterrupt(version));
        }
    }

    // Everything here follows from the same few facts, so it is all said again at once.
    private void Announce() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
