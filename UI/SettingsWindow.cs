using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

public sealed class SettingsWindow : Window
{
    private const double InitialWidth = 460;
    private const double SmallestWidth = 300;
    private const double SmallestHeight = 200;
    private const double PageMargin = 16;
    internal const double Gap = 8;
    private const double CountTextWidth = 40;
    private const double ZoomSmallStep = 5;
    private const double ZoomLargeStep = 25;
    private const double ButtonWidth = 96;
    private const double ButtonPadding = 4;
    private const double WarningIconSize = 20;

    private readonly SettingsViewModel _model;
    // Arrow keys move by position, so the skins need aligned columns.
    private readonly UniformGrid _skinChoices = new() { Columns = 2 };
    private readonly TextBlock _folderError = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed
    };

    private readonly TypingViewModel _typing;
    private readonly CompanionViewModel _companion;
    private readonly ConnectorViewModel[] _connectors;

    public SettingsWindow(
        SettingsViewModel model,
        TypingViewModel typing,
        CompanionViewModel companion,
        params ConnectorViewModel[] connectors)
    {
        _connectors = connectors;
        _model = model;
        _typing = typing;
        _companion = companion;
        Title = $"{SettingLabels.Settings} - Xiaohei Desktop Pet";
        Width = InitialWidth;
        SizeToContent = SizeToContent.Height;
        MinWidth = SmallestWidth;
        MinHeight = SmallestHeight;
        FitToScreenUnderMouse();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;

        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            Content = BuildSections()
        };

        _model.PropertyChanged += OnModelChanged;
        Loaded += (_, _) => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    // A screen smaller than the content scrolls instead of cutting it off. CenterScreen opens on the screen
    // under the mouse, which need not be the primary one.
    private void FitToScreenUnderMouse()
    {
        var primary = System.Windows.Forms.Screen.FromPoint(default);
        var target = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
        double unitsPerPixel = SystemParameters.PrimaryScreenHeight / primary.Bounds.Height;
        MaxHeight = target.WorkingArea.Height * unitsPerPixel;
        MaxWidth = target.WorkingArea.Width * unitsPerPixel;
    }

    private StackPanel BuildSections()
    {
        var sections = new StackPanel { Margin = new Thickness(PageMargin) };
        if (_model.SaveWarning is string warning)
        {
            sections.Children.Add(BuildWarning(warning));
        }

        AddSection(sections, SettingLabels.StageModeTitle, BuildStageModes());
        AddSection(sections, SettingLabels.Desk, BuildDesk());
        FillChoices(_skinChoices, _model.Skins);
        AddSection(sections, SettingLabels.Skin, _skinChoices);
        AddSection(sections, SettingLabels.MiniCount, BuildMiniCount());
        AddSection(sections, SettingLabels.Sound, new SoundSectionView(_model));
        AddSection(
            sections,
            "Bàn phím",
            BuildCheckBox(SettingLabels.KeyboardReaction, _model, nameof(SettingsViewModel.KeyboardReaction)));
        AddSection(sections, SettingLabels.Privacy, new PrivacySectionView(_model));
        AddSection(sections, SettingLabels.Typing, new TypingSectionView(_typing));
        AddSection(
            sections,
            SettingLabels.GameGuard,
            BuildCheckBox(SettingLabels.GameGuardSwitch, _model, nameof(SettingsViewModel.GameGuard)));
        AddSection(
            sections,
            SettingLabels.SafeMode,
            BuildCheckBox(SettingLabels.SafeModeSwitch, _model, nameof(SettingsViewModel.AntiCheatSafeMode)),
            BuildNote(SettingLabels.SafeModeNote));
        AddSection(sections, SettingLabels.Companion, new CompanionSectionView(_companion));
        if (_connectors.Any(connector => connector.Warning != null))
        {
            sections.Children.Add(BuildNote(McpLabels.Intro));
        }

        foreach (IGrouping<string, ConnectorViewModel> tool in _connectors.GroupBy(connector => connector.Title))
        {
            UIElement[] parts = tool.Select(part => (UIElement)new ConnectorSectionView(part)).ToArray();
            AddSection(sections, tool.Key, parts);
        }

        AddSection(sections, SettingLabels.MenuStyle, BuildChoices(_model.MenuStyles));
        AddSection(sections, SettingLabels.ScreenSpan, BuildChoices(_model.ScreenSpans));
        AddSection(sections, SettingLabels.TaskbarPosition, BuildChoices(_model.TaskbarPositions));
        AddSection(sections, "Nơi lưu dữ liệu", BuildDataFolder());

        var close = BuildButton("Đóng", Close);
        close.IsCancel = true;
        close.HorizontalAlignment = HorizontalAlignment.Right;
        sections.Children.Add(close);
        return sections;
    }

    private UIElement[] BuildStageModes()
    {
        StackPanel choices = BuildChoices(_model.StageModes);
        return _model.IsDeskUntried
            ? new UIElement[] { choices, BuildNote(SettingLabels.DeskUntriedOnWindows11) }
            : new UIElement[] { choices };
    }

    internal static TextBlock BuildNote(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, Gap)
    };

    private static void AddSection(Panel sections, string title, params UIElement[] content)
    {
        var body = new StackPanel();
        foreach (UIElement element in content)
        {
            body.Children.Add(element);
        }

        sections.Children.Add(new GroupBox
        {
            Header = title,
            Content = body,
            Padding = new Thickness(Gap, Gap, Gap, 2),
            Margin = new Thickness(0, 0, 0, Gap)
        });
    }

    internal static StackPanel BuildChoices(IReadOnlyList<SettingChoice> choices)
    {
        var panel = new StackPanel();
        FillChoices(panel, choices);
        return panel;
    }

    // Radio buttons sharing a panel form one group.
    private static void FillChoices(Panel panel, IReadOnlyList<SettingChoice> choices)
    {
        KeyboardNavigation.SetDirectionalNavigation(panel, KeyboardNavigationMode.Cycle);
        panel.Children.Clear();
        foreach (SettingChoice choice in choices)
        {
            var button = new RadioButton();
            Label(button, choice.Label);
            button.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
            panel.Children.Add(button);
        }
    }

    // A TextBlock, because a plain string would swallow the underscore in a pack name as an access key.
    private static void Label(ContentControl control, string text)
    {
        control.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        control.Margin = new Thickness(0, 0, PageMargin, Gap);
        control.VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, text);
    }

    internal static CheckBox BuildCheckBox(string text, object source, string property)
    {
        var box = new CheckBox();
        Label(box, text);
        box.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(property) { Source = source, Mode = BindingMode.TwoWay });
        return box;
    }

    private UIElement[] BuildDesk()
    {
        var taken = BuildNote(SettingLabels.DeskShortcutTaken);
        taken.FontWeight = FontWeights.Bold;
        taken.SetBinding(
            VisibilityProperty,
            new Binding(nameof(SettingsViewModel.IsDeskShortcutTaken))
            {
                Source = _model,
                Converter = new BooleanToVisibilityConverter()
            });

        DockPanel zoom = BuildSlider(
            new Slider
            {
                Minimum = DeskPlacement.MinZoom,
                Maximum = DeskPlacement.MaxZoom,
                TickFrequency = ZoomSmallStep,
                SmallChange = ZoomSmallStep,
                LargeChange = ZoomLargeStep
            },
            SettingLabels.DeskZoom,
            nameof(SettingsViewModel.DeskZoom),
            nameof(SettingsViewModel.DeskZoomText));

        return new UIElement[]
        {
            BuildNote(SettingLabels.DeskNote),
            BuildCheckBox(SettingLabels.LockDesk, _model, nameof(SettingsViewModel.DeskLocked)),
            taken,
            BuildNote(SettingLabels.DeskZoom),
            zoom
        };
    }

    private DockPanel BuildMiniCount()
        => BuildSlider(
            new Slider
            {
                Minimum = PetSettings.MinMiniCount,
                Maximum = PetSettings.MaxMiniCount,
                TickFrequency = 1,
                SmallChange = 1,
                LargeChange = 1,
                TickPlacement = TickPlacement.BottomRight
            },
            SettingLabels.MiniCount,
            nameof(SettingsViewModel.MiniCount),
            nameof(SettingsViewModel.MiniCountText));

    private DockPanel BuildSlider(Slider slider, string name, string property, string textProperty)
    {
        var value = new TextBlock { MinWidth = CountTextWidth, TextAlignment = TextAlignment.Right };
        value.SetBinding(TextBlock.TextProperty, new Binding(textProperty) { Source = _model });
        DockPanel.SetDock(value, Dock.Right);

        slider.IsSnapToTickEnabled = true;
        AutomationProperties.SetName(slider, name);
        slider.SetBinding(RangeBase.ValueProperty, new Binding(property) { Source = _model, Mode = BindingMode.TwoWay });

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, Gap) };
        row.Children.Add(value);
        row.Children.Add(slider);
        return row;
    }

    private StackPanel BuildDataFolder()
    {
        var path = new TextBox
        {
            Text = _model.DataRoot,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, Gap)
        };
        AutomationProperties.SetName(path, "Đường dẫn thư mục dữ liệu");

        var open = BuildButton("Mở thư mục", _model.OpenDataFolder);
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.Margin = new Thickness(0, 0, 0, Gap);

        AutomationProperties.SetLiveSetting(_folderError, AutomationLiveSetting.Assertive);

        var panel = new StackPanel();
        panel.Children.Add(path);
        panel.Children.Add(open);
        panel.Children.Add(_folderError);
        return panel;
    }

    internal static Button BuildButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = ButtonWidth,
            Padding = new Thickness(Gap, ButtonPadding, Gap, ButtonPadding)
        };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => onClick();
        return button;
    }

    internal static DockPanel BuildWarning(string text)
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning, SystemColors.ControlTextColor, WarningIconSize, new Thickness(0, 0, Gap, 0));
        DockPanel.SetDock(icon, Dock.Left);

        var panel = new DockPanel { Margin = new Thickness(0, 0, 0, PageMargin) };
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Bold });
        return panel;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.Skins))
        {
            RefillSkins();
        }
        else if (e.PropertyName == nameof(SettingsViewModel.FolderError))
        {
            ShowFolderError();
        }
    }

    private void RefillSkins()
    {
        RadioButton? focused = _skinChoices.Children.OfType<RadioButton>().FirstOrDefault(b => b.IsKeyboardFocused);
        FillChoices(_skinChoices, _model.Skins);
        if (focused == null)
        {
            return;
        }

        string name = AutomationProperties.GetName(focused);
        RadioButton[] buttons = _skinChoices.Children.OfType<RadioButton>().ToArray();
        RadioButton? next = buttons.FirstOrDefault(b => AutomationProperties.GetName(b) == name)
            ?? buttons.FirstOrDefault(b => b.IsChecked == true);
        next?.Focus();
    }

    private void ShowFolderError()
    {
        _folderError.Text = _model.FolderError ?? string.Empty;
        _folderError.Visibility = _model.FolderError == null ? Visibility.Collapsed : Visibility.Visible;
        UIElementAutomationPeer.CreatePeerForElement(_folderError)
            .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
