using System.ComponentModel;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SettingChoice : INotifyPropertyChanged
{
    private readonly Func<bool> _isChosen;
    private readonly Action _choose;

    public string Label { get; }

    public bool IsChosen
    {
        get => _isChosen();
        set
        {
            // WPF also writes false to the radio buttons it unchecks.
            if (value && !_isChosen())
            {
                _choose();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingChoice(string label, Func<bool> isChosen, Action choose)
    {
        Label = label;
        _isChosen = isChosen;
        _choose = choose;
    }

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChosen)));
}
