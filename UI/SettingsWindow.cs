using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

public sealed class SettingsWindow : Window
{
    private const double InitialWidth = 840;
    private const double InitialHeight = 580;
    private const double SmallestWidth = 600;
    private const double SmallestHeight = 420;
    private const double SidebarWidth = 220;
    private const double PageMargin = 24;
    private const double PageMaxWidth = 640;
    internal const double Gap = 8;
    private const double CountTextWidth = 40;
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
    private readonly Dictionary<SettingsCategory, StackPanel> _pages = new();
    private readonly SettingsSidebar _sidebar;
    private readonly ScrollViewer _pageScroller;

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
        ResizeMode = ResizeMode.CanResize;
        MinWidth = SmallestWidth;
        MinHeight = SmallestHeight;
        FitToScreenUnderMouse();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;

        FluentThemeResources.ApplyCurrent(Resources);
        SetResourceReference(BackgroundProperty, FluentThemeKeys.WindowBackgroundBrush);
        SetResourceReference(ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        _sidebar = new SettingsSidebar();
        _pageScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            Content = BuildAllPages()
        };

        Content = BuildShell();

        _sidebar.CategorySelected += ShowCategory;
        ShowCategory(SettingsCategory.Appearance);

        _model.PropertyChanged += OnModelChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        KeyDown += OnWindowKeyDown;
        Loaded += (_, _) => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _model.PropertyChanged -= OnModelChanged;
        };
    }

    // CenterScreen opens on the screen under the mouse, which need not be the primary one.
    private void FitToScreenUnderMouse()
    {
        var primary = System.Windows.Forms.Screen.FromPoint(default);
        var target = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
        double unitsPerPixel = SystemParameters.PrimaryScreenHeight / primary.Bounds.Height;
        double maxWorkWidth = target.WorkingArea.Width * unitsPerPixel;
        double maxWorkHeight = target.WorkingArea.Height * unitsPerPixel;
        MaxWidth = maxWorkWidth;
        MaxHeight = maxWorkHeight;
        Width = Math.Min(InitialWidth, maxWorkWidth);
        Height = Math.Min(InitialHeight, maxWorkHeight);
    }

    private Grid BuildShell()
    {
        var shell = new Grid();
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SidebarWidth) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_sidebar, 0);
        shell.Children.Add(_sidebar);

        var contentPane = new DockPanel();
        if (_model.SaveWarning is string warning)
        {
            FrameworkElement banner = BuildWarning(warning);
            banner.Margin = new Thickness(PageMargin, 14, PageMargin, 0);
            DockPanel.SetDock(banner, Dock.Top);
            contentPane.Children.Add(banner);
        }

        contentPane.Children.Add(_pageScroller);
        Grid.SetColumn(contentPane, 1);
        shell.Children.Add(contentPane);
        return shell;
    }

    private StackPanel BuildAllPages()
    {
        // Keep all 6 pages mounted in the logical tree so screen readers and logical-tree queries see every control.
        var host = new StackPanel { Margin = new Thickness(PageMargin, 20, PageMargin, 28) };

        host.Children.Add(BuildAppearancePage());
        host.Children.Add(BuildDisplayAndInteractionPage());
        host.Children.Add(BuildSoundPage());
        host.Children.Add(BuildPrivacyAndSafetyPage());
        host.Children.Add(BuildAiCompanionPage());
        host.Children.Add(BuildDataAndSystemPage());

        return host;
    }

    private StackPanel CreatePage(SettingsCategory category, string title)
    {
        var page = new StackPanel
        {
            MaxWidth = PageMaxWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetName(page, $"Trang: {title}");
        page.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 14)
        });
        _pages[category] = page;
        return page;
    }

    private StackPanel BuildAppearancePage()
    {
        StackPanel page = CreatePage(SettingsCategory.Appearance, SettingLabels.CategoryAppearance);
        FillChoices(_skinChoices, _model.Skins);
        AddSection(page, SettingLabels.Skin, _skinChoices);
        AddSection(page, SettingLabels.MiniCount, BuildMiniCount());
        return page;
    }

    private StackPanel BuildDisplayAndInteractionPage()
    {
        StackPanel page = CreatePage(
            SettingsCategory.DisplayAndInteraction,
            SettingLabels.CategoryDisplayAndInteraction);
        AddSection(page, SettingLabels.TaskbarPosition, BuildChoices(_model.TaskbarPositions));
        AddSection(page, SettingLabels.ScreenSpan, BuildChoices(_model.ScreenSpans));
        AddSection(page, SettingLabels.MenuStyle, BuildChoices(_model.MenuStyles));
        AddSection(
            page,
            "Bàn phím",
            BuildCheckBox(SettingLabels.KeyboardReaction, _model, nameof(SettingsViewModel.KeyboardReaction)));
        return page;
    }

    private StackPanel BuildSoundPage()
    {
        StackPanel page = CreatePage(SettingsCategory.Sound, SettingLabels.CategorySound);
        AddSection(page, SettingLabels.Sound, new SoundSectionView(_model));
        return page;
    }

    private StackPanel BuildPrivacyAndSafetyPage()
    {
        StackPanel page = CreatePage(SettingsCategory.PrivacyAndSafety, SettingLabels.CategoryPrivacyAndSafety);
        AddSection(page, SettingLabels.Privacy, new PrivacySectionView(_model));
        AddSection(
            page,
            SettingLabels.GameGuard,
            BuildCheckBox(SettingLabels.GameGuardSwitch, _model, nameof(SettingsViewModel.GameGuard)));
        AddSection(
            page,
            SettingLabels.SafeMode,
            BuildCheckBox(SettingLabels.SafeModeSwitch, _model, nameof(SettingsViewModel.AntiCheatSafeMode)),
            BuildNote(SettingLabels.SafeModeNote));
        return page;
    }

    private StackPanel BuildAiCompanionPage()
    {
        StackPanel page = CreatePage(SettingsCategory.AiCompanion, SettingLabels.CategoryAiCompanion);
        AddSection(page, SettingLabels.Companion, new CompanionSectionView(_companion));
        if (_connectors.Any(connector => connector.Warning != null))
        {
            page.Children.Add(BuildNote(McpLabels.Intro));
        }

        foreach (IGrouping<string, ConnectorViewModel> tool in _connectors.GroupBy(connector => connector.Title))
        {
            var rows = new List<UIElement>();
            foreach (ConnectorViewModel part in tool)
            {
                if (rows.Count > 0)
                {
                    var divider = new Border
                    {
                        Height = 1,
                        Margin = new Thickness(0, 8, 0, 10)
                    };
                    divider.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DividerBrush);
                    rows.Add(divider);
                }

                rows.Add(new ConnectorSectionView(part));
            }

            AddSection(page, tool.Key, rows.ToArray());
        }

        return page;
    }

    private StackPanel BuildDataAndSystemPage()
    {
        StackPanel page = CreatePage(SettingsCategory.DataAndSystem, SettingLabels.CategoryDataAndSystem);
        AddSection(page, SettingLabels.Typing, new TypingSectionView(_typing));
        AddSection(page, "Nơi lưu dữ liệu", BuildDataFolder());
        return page;
    }

    private void ShowCategory(SettingsCategory category)
    {
        foreach (KeyValuePair<SettingsCategory, StackPanel> entry in _pages)
        {
            entry.Value.Visibility = entry.Key == category ? Visibility.Visible : Visibility.Collapsed;
        }

        _pageScroller.ScrollToTop();
    }

    internal static TextBlock BuildNote(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, Gap)
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
        return block;
    }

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
            Content = body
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

    private DockPanel BuildMiniCount()
    {
        var value = new TextBlock { MinWidth = CountTextWidth, TextAlignment = TextAlignment.Right };
        value.SetBinding(TextBlock.TextProperty, new Binding(nameof(SettingsViewModel.MiniCountText)) { Source = _model });
        DockPanel.SetDock(value, Dock.Right);

        var slider = new Slider
        {
            Minimum = PetSettings.MinMiniCount,
            Maximum = PetSettings.MaxMiniCount,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            LargeChange = 1,
            TickPlacement = TickPlacement.BottomRight
        };
        AutomationProperties.SetName(slider, SettingLabels.MiniCount);
        slider.SetBinding(
            RangeBase.ValueProperty,
            new Binding(nameof(SettingsViewModel.MiniCount)) { Source = _model, Mode = BindingMode.TwoWay });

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
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(path, "Đường dẫn thư mục dữ liệu");

        Button open = BuildButton("Mở thư mục", _model.OpenDataFolder);
        open.Margin = new Thickness(Gap, 0, 0, 0);
        DockPanel.SetDock(open, Dock.Right);

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, Gap) };
        row.Children.Add(open);
        row.Children.Add(path);

        AutomationProperties.SetLiveSetting(_folderError, AutomationLiveSetting.Assertive);
        _folderError.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.DangerBrush);

        var panel = new StackPanel();
        panel.Children.Add(BuildNote("Chứa tệp cài đặt, tiến độ gõ phím và khóa xác thực Trợ lý AI."));
        panel.Children.Add(row);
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

    internal static FrameworkElement BuildWarning(string text)
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning,
            FluentThemeKeys.WarningTextBrush,
            WarningIconSize,
            new Thickness(0, 0, Gap, 0));
        DockPanel.SetDock(icon, Dock.Left);

        var message = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);

        var panel = new DockPanel();
        panel.Children.Add(icon);
        panel.Children.Add(message);

        var card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, Gap),
            Child = panel
        };
        card.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WarningBackgroundBrush);
        card.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.WarningBorderBrush);
        return card;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!Dispatcher.HasShutdownStarted)
        {
            Dispatcher.BeginInvoke(() => FluentThemeResources.ApplyCurrent(Resources));
        }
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
