using System.Windows.Controls;

namespace XiaoheiDesktopPet.UI;

public sealed record SettingsSearchEntry(
    string Title,
    string CategoryLabel,
    SettingsCategory Category,
    string Keywords,
    Func<FrameworkElement?> ResolveTarget,
    Func<Expander?>? ResolveExpander = null);
