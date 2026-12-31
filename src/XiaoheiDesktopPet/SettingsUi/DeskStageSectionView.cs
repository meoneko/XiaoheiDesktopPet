using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

internal sealed class DeskStageSectionView : StackPanel
{
    private const double ZoomTextWidth = 40;
    private const double ZoomSmallStep = 5;
    private const double ZoomLargeStep = 25;

    private readonly SettingsViewModel _model;

    public DeskStageSectionView(SettingsViewModel model)
    {
        _model = model;
        Children.Add(BuildStageModes());
        Children.Add(BuildDesk());
        Children.Add(new WardrobeSectionView(model.Wardrobe));
    }

    private GroupBox BuildStageModes()
        => new()
        {
            Header = SettingLabels.StageModeTitle,
            Content = SettingsControlFactory.BuildChoices(_model.StageModes)
        };

    private GroupBox BuildDesk()
    {
        FrameworkElement taken = SettingsControlFactory.BuildWarning(SettingLabels.DeskShortcutTaken);
        taken.SetBinding(
            VisibilityProperty,
            new Binding(nameof(SettingsViewModel.IsDeskShortcutTaken))
            {
                Source = _model,
                Converter = new BooleanToVisibilityConverter()
            });

        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildToggleRow(
            SettingLabels.LockDesk, SettingLabels.DeskNote, _model, nameof(SettingsViewModel.DeskLocked)));
        body.Children.Add(taken);
        body.Children.Add(SettingsControlFactory.BuildToggleRow(
            SettingLabels.Knitting, SettingLabels.KnittingNote, _model, nameof(SettingsViewModel.Knitting)));
        body.Children.Add(BuildZoom());
        body.Children.Add(BuildLayouts());
        return new GroupBox { Header = SettingLabels.Desk, Content = body };
    }

    private StackPanel BuildLayouts()
    {
        StackPanel layouts = SettingsControlFactory.BuildChoices(_model.DeskLayouts);
        layouts.Margin = new Thickness(0, SettingsControlFactory.Gap, 0, 0);
        layouts.Children.Insert(0, SettingsControlFactory.BuildNote(SettingLabels.DeskLayoutTitle));
        return layouts;
    }

    private DockPanel BuildZoom()
    {
        TextBlock name = SettingsControlFactory.BuildNote(SettingLabels.DeskZoom);
        name.Margin = new Thickness(0, 0, SettingsControlFactory.Gap, 0);
        DockPanel.SetDock(name, Dock.Left);

        var value = new TextBlock { MinWidth = ZoomTextWidth, TextAlignment = TextAlignment.Right };
        value.SetBinding(TextBlock.TextProperty, new Binding(nameof(SettingsViewModel.DeskZoomText)) { Source = _model });
        DockPanel.SetDock(value, Dock.Right);

        var slider = new Slider
        {
            Minimum = DeskPlacement.MinZoom,
            Maximum = DeskPlacement.MaxZoom,
            TickFrequency = ZoomSmallStep,
            IsSnapToTickEnabled = true,
            SmallChange = ZoomSmallStep,
            LargeChange = ZoomLargeStep
        };
        AutomationProperties.SetName(slider, SettingLabels.DeskZoom);
        slider.SetBinding(
            RangeBase.ValueProperty,
            new Binding(nameof(SettingsViewModel.DeskZoom)) { Source = _model, Mode = BindingMode.TwoWay });

        var row = new DockPanel { Margin = new Thickness(0, SettingsControlFactory.Gap, 0, 0) };
        row.Children.Add(name);
        row.Children.Add(value);
        row.Children.Add(slider);
        return row;
    }
}
