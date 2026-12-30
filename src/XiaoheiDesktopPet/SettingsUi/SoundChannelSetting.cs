using System.ComponentModel;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SoundChannelSetting : INotifyPropertyChanged
{
    private readonly Func<SoundLevel> _read;
    private readonly Action<SoundLevel> _write;

    public string DisplayName { get; }
    public string MuteLabel { get; }
    public string VolumeLabel { get; }

    public int Volume
    {
        get => _read().Volume;
        set => _write(_read() with { Volume = value });
    }

    public string VolumeText => $"{Volume}%";

    public bool Muted
    {
        get => _read().Muted;
        set => _write(_read() with { Muted = value });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SoundChannelSetting(string channelName, Func<SoundLevel> read, Action<SoundLevel> write)
    {
        DisplayName = string.IsNullOrEmpty(channelName)
            ? channelName
            : string.Concat(char.ToUpperInvariant(channelName[0]).ToString(), channelName.AsSpan(1));
        MuteLabel = SettingLabels.MuteChannel(channelName);
        VolumeLabel = SettingLabels.VolumeOfChannel(channelName);
        _read = read;
        _write = write;
    }

    public void Refresh()
    {
        Announce(nameof(Volume));
        Announce(nameof(VolumeText));
        Announce(nameof(Muted));
    }

    private void Announce(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
