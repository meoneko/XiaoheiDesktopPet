using System.Windows.Controls;
using System.Windows.Threading;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class WardrobeSectionView : GroupBox
{
    private readonly WardrobeViewModel _model;

    public WardrobeSectionView(WardrobeViewModel model)
    {
        _model = model;
        // The card style is keyed to the base type, which a derived control does not get by itself.
        SetResourceReference(StyleProperty, typeof(GroupBox));
        Header = SettingLabels.Wardrobe;
        Fill();
        model.CatChanged += Fill;
    }

    public static SettingsSearchEntry SearchEntry(FrameworkElement root) => new(
        SettingLabels.Wardrobe,
        SettingLabels.CategoryDisplayAndInteraction,
        SettingsCategory.DisplayAndInteraction,
        "tu do trang phuc mu non kinh no khan tai nghe meo 3d",
        () => SettingsSearchNavigator.FindSectionTarget(root, SettingLabels.Wardrobe));

    public static void ShowIn(SettingsWindow window)
    {
        SettingsSidebar sidebar = ((Grid)window.Content).Children.OfType<SettingsSidebar>().Single();
        // Later than the window's own first focus, which would otherwise win.
        window.Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            () => new SettingsSearchNavigator().Navigate(sidebar, SearchEntry(window)));
    }

    private void Fill()
    {
        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.WardrobeNote(_model.CatName)));
        foreach ((WardrobeSlot slot, string name) in SettingLabels.WardrobeSlots)
        {
            var title = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold };
            var choices = new WrapPanel { Margin = new Thickness(0, 2, 0, SettingsControlFactory.Gap) };
            SettingsControlFactory.FillChoices(choices, _model.Choices(slot));
            foreach (WardrobeItem item in WardrobeCatalog.Items.Where(item => (item.Slot == slot) && item.IsLocked))
            {
                choices.Children.Add(
                    SettingsControlFactory.BuildUnavailableChoice(SettingLabels.ComingSoon(item.Name)));
            }

            body.Children.Add(title);
            body.Children.Add(choices);
        }

        Content = body;
    }
}
