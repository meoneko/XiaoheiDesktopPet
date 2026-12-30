using System.ComponentModel;
using System.Globalization;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class TypingViewModel : INotifyPropertyChanged, IDisposable
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    private readonly TypingProgress _typing;

    public string TodayText => $"Hôm nay: {Times(_typing.Today)}";

    public string TotalText => $"Tổng cộng: {Times(_typing.Total)}";

    public string? SaveWarning { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public TypingViewModel(TypingProgress typing, FileLoadOutcome loadOutcome)
    {
        _typing = typing;
        SaveWarning = loadOutcome is FileLoadOutcome.NewerVersion or FileLoadOutcome.Inaccessible
            ? SettingLabels.ProgressLoadNotice(loadOutcome)
            : null;
        _typing.Changed += OnTypingChanged;
    }

    public void Reset() => _typing.Reset();

    public void Dispose() => _typing.Changed -= OnTypingChanged;

    private static string Times(long count) => $"{count.ToString("N0", Vietnamese)} lần";

    private void OnTypingChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TodayText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalText)));
    }
}
