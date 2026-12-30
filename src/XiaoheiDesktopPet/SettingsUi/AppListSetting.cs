using System.ComponentModel;
using XiaoheiDesktopPet.Input;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class AppListSetting : INotifyPropertyChanged
{
    private readonly Func<AppList> _read;
    private readonly Action<AppList> _write;
    private readonly AppList _defaults;
    private AppList _shown;

    public string Label { get; }

    public IReadOnlyList<string> Names => _read().Names;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppListSetting(string label, Func<AppList> read, Action<AppList> write, AppList defaults)
    {
        Label = label;
        _read = read;
        _write = write;
        _defaults = defaults;
        _shown = read();
    }

    public void Add(string name) => _write(_read().Add(name));

    public void Remove(string name) => _write(_read().Remove(name));

    public void Restore() => _write(_defaults);

    // Announcing a list that did not change would drop the selection in it.
    public void Refresh()
    {
        AppList current = _read();
        if (!current.Equals(_shown))
        {
            _shown = current;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Names)));
        }
    }
}
