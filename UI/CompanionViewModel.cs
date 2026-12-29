using System.ComponentModel;
using System.Globalization;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

public sealed class CompanionViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SettingsStore _settings;
    private readonly CompanionHub _hub;
    private string _announcedStatus;

    public bool IsEnabled
    {
        get => _settings.Current.CompanionServer;
        set => _settings.Update(settings => settings with { CompanionServer = value });
    }

    public bool PlaysFinishedChime
    {
        get => _settings.Current.CompanionFinishedChime;
        set => _settings.Update(settings => settings with { CompanionFinishedChime = value });
    }

    public string PortText { get; set; }

    public string? PortError { get; private set; }

    public string StatusText => StatusFor(_hub);

    public CompanionServerStatus Status => _hub.Status;

    public CompanionServerStatus ServerStatus => _hub.Status;

    public string SessionCountText => SettingLabels.CompanionSessionCount(_hub.Sessions.All.Count);

    public event PropertyChangedEventHandler? PropertyChanged;

    public CompanionViewModel(SettingsStore settings, CompanionHub hub)
    {
        _settings = settings;
        _hub = hub;
        PortText = StoredPort();
        _announcedStatus = StatusText;
        _settings.Changed += OnSettingsChanged;
        _hub.Changed += OnHubChanged;
    }

    internal static string StatusFor(CompanionHub hub) => hub.Status switch
    {
        CompanionServerStatus.Running => SettingLabels.CompanionRunning(hub.Port),
        CompanionServerStatus.PortBusy => SettingLabels.CompanionPortBusy(hub.Port),
        CompanionServerStatus.TokenUnavailable => SettingLabels.CompanionTokenUnavailable,
        CompanionServerStatus.Failed => SettingLabels.CompanionFailed(hub.Port),
        _ => SettingLabels.CompanionOff
    };

    public void ApplyPort()
    {
        bool isPort = int.TryParse(PortText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            && PetSettings.IsCompanionPort(port);
        PortError = isPort ? null : SettingLabels.CompanionPortInvalid;
        Announce(nameof(PortError));
        if (!isPort)
        {
            return;
        }

        _settings.Update(settings => settings with { CompanionPort = port });
        // The number already stored changes nothing above, and applying it is how a busy port is tried again.
        _hub.Apply(IsEnabled, port);
        ShowStoredPort();
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _hub.Changed -= OnHubChanged;
    }

    private string StoredPort() => _settings.Current.CompanionPort.ToString(CultureInfo.InvariantCulture);

    private void ShowStoredPort()
    {
        PortText = StoredPort();
        Announce(nameof(PortText));
    }

    // Other settings leave the box alone, so a half typed port survives them.
    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        Announce(nameof(IsEnabled));
        Announce(nameof(PlaysFinishedChime));
        if (current.CompanionPort != previous.CompanionPort)
        {
            ShowStoredPort();
        }
    }

    // Events arrive often, and a screen reader reads the status out each time it is announced.
    private void OnHubChanged()
    {
        if (StatusText != _announcedStatus)
        {
            _announcedStatus = StatusText;
            Announce(nameof(StatusText));
            Announce(nameof(Status));
            Announce(nameof(ServerStatus));
        }

        Announce(nameof(SessionCountText));
    }

    private void Announce(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
