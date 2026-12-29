using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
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
    private const double ButtonWidth = 96;
    private const double ButtonPadding = 4;
    private const double WarningIconSize = 20;

    private readonly SettingsViewModel _model;
    private readonly TextBlock _folderError = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed
    };

    private readonly TypingViewModel _typing;
    private readonly CompanionViewModel _companion;
    private readonly ConnectorViewModel[] _connectors;
    private readonly Dictionary<SettingsCategory, StackPanel> _pages = new();
    private readonly SettingsSearchIndex _searchIndex = new();
    private readonly SettingsSidebar _sidebar;
    private readonly SettingsInfoBarView _infoBars;
    private readonly ScrollViewer _pageScroller;
    private DispatcherTimer? _highlightTimer;
    private AppearancePageView? _appearancePage;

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

        _sidebar = new SettingsSidebar(_searchIndex);
        _infoBars = new SettingsInfoBarView(_model);
        _pageScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            Content = BuildAllPages()
        };

        Content = BuildShell();

        _sidebar.CategorySelected += ShowCategory;
        _sidebar.SearchResultSelected += NavigateToSearchResult;
        ShowCategory(SettingsCategory.Appearance);
        UpdateSidebarStatuses();

        _model.PropertyChanged += OnModelChanged;
        _companion.PropertyChanged += OnCompanionChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        KeyDown += OnWindowKeyDown;
        Loaded += (_, _) => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _model.PropertyChanged -= OnModelChanged;
            _companion.PropertyChanged -= OnCompanionChanged;
            _infoBars.Dispose();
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
        _infoBars.Margin = new Thickness(PageMargin, 14, PageMargin, 0);
        DockPanel.SetDock(_infoBars, Dock.Top);
        contentPane.Children.Add(_infoBars);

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

    public void RegisterSearchEntry(SettingsSearchEntry entry) => _searchIndex.Register(entry);

    private StackPanel BuildAppearancePage()
    {
        _appearancePage = new AppearancePageView(_model);
        _pages[SettingsCategory.Appearance] = _appearancePage;

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.Skin,
            SettingLabels.CategoryAppearance,
            SettingsCategory.Appearance,
            "skin mau long meo tieu hac mochi cam tam the",
            () => FindSectionTarget(_appearancePage, SettingLabels.Skin)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.MiniCount,
            SettingLabels.CategoryAppearance,
            SettingsCategory.Appearance,
            "so luong be nho mini count dan meo",
            () => FindSectionTarget(_appearancePage, SettingLabels.MiniCount)));
        return _appearancePage;
    }

    private StackPanel BuildDisplayAndInteractionPage()
    {
        var page = new DisplayInteractionPageView(_model);
        _pages[SettingsCategory.DisplayAndInteraction] = page;

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.TaskbarPosition,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "taskbar thanh tac vu ngoi dung mep tren",
            () => FindSectionTarget(page, SettingLabels.TaskbarPosition)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.ScreenSpan,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "man hinh tat ca man hinh chinh multi monitor",
            () => FindSectionTarget(page, SettingLabels.ScreenSpan)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.MenuStyle,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "menu bong bong glass card radial wheel vong tron",
            () => FindSectionTarget(page, SettingLabels.MenuStyle)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.KeyboardReaction,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "ban phim go phim phan ung nhun nhay",
            () => FindSectionTarget(page, SettingLabels.KeyboardReaction)));
        return page;
    }

    private StackPanel BuildSoundPage()
    {
        StackPanel page = CreatePage(SettingsCategory.Sound, SettingLabels.CategorySound);
        var soundSection = new SoundSectionView(_model);
        page.Children.Add(soundSection);
        RegisterSearchEntry(new SettingsSearchEntry(
            "Âm lượng & Bộ âm gõ phím",
            SettingLabels.CategorySound,
            SettingsCategory.Sound,
            "am luong tat tieng mute nghe thu canh bao hieu ung bo am soft pop marimba cat chirp",
            () => soundSection));
        return page;
    }

    private StackPanel BuildPrivacyAndSafetyPage()
    {
        StackPanel page = CreatePage(SettingsCategory.PrivacyAndSafety, SettingLabels.CategoryPrivacyAndSafety);
        var privacySection = new PrivacySectionView(_model);
        page.Children.Add(privacySection);

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.ManualShield,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "che mat la chan rieng tu mat khau password",
            () => FindSectionTarget(privacySection, SettingLabels.ManualShield)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.GameGuard,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "game guard fullscreen 30 fps toan man hinh",
            () => FindSectionTarget(privacySection, SettingLabels.GameGuardSwitch)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.SafeMode,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "anti-cheat safe mode an meo game chong gian lan",
            () => FindSectionTarget(privacySection, SettingLabels.SafeModeSwitch)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.ProtectedApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "keepass 1password bitwarden ung dung bao ve",
            () => FindSectionTarget(privacySection, SettingLabels.ProtectedApps)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.TerminalApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "terminal cmd pwsh powershell an danh",
            () => FindSectionTarget(privacySection, SettingLabels.TerminalApps)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.PasswordStyleOnlyApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "office word excel photoshop do hoa",
            () => FindSectionTarget(privacySection, SettingLabels.PasswordStyleOnlyApps)));
        return page;
    }

    private StackPanel BuildAiCompanionPage()
    {
        StackPanel page = CreatePage(SettingsCategory.AiCompanion, SettingLabels.CategoryAiCompanion);
        GroupBox companionSection = AddSection(page, SettingLabels.Companion, new CompanionSectionView(_companion));
        RegisterSearchEntry(new SettingsSearchEntry(
            "Máy chủ Trợ lý AI & Cổng (Port)",
            SettingLabels.CategoryAiCompanion,
            SettingsCategory.AiCompanion,
            "tro ly ai companion server cong port chuong",
            () => companionSection));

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

            GroupBox toolSection = AddSection(page, tool.Key, rows.ToArray());
            RegisterSearchEntry(new SettingsSearchEntry(
                $"Kết nối {tool.Key}",
                SettingLabels.CategoryAiCompanion,
                SettingsCategory.AiCompanion,
                $"{tool.Key} hook mcp ket noi",
                () => toolSection));
        }

        return page;
    }

    private StackPanel BuildDataAndSystemPage()
    {
        StackPanel page = CreatePage(SettingsCategory.DataAndSystem, SettingLabels.CategoryDataAndSystem);
        GroupBox typingSection = AddSection(page, SettingLabels.Typing, new TypingSectionView(_typing));
        GroupBox dataSection = AddSection(page, "Nơi lưu dữ liệu", BuildDataFolder());

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.Typing,
            SettingLabels.CategoryDataAndSystem,
            SettingsCategory.DataAndSystem,
            "so lan go phim dem phim dat lai reset hom nay tong cong",
            () => typingSection));
        RegisterSearchEntry(new SettingsSearchEntry(
            "Nơi lưu dữ liệu",
            SettingLabels.CategoryDataAndSystem,
            SettingsCategory.DataAndSystem,
            "thu muc du lieu folder appdata mo thu muc",
            () => dataSection));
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

    private void NavigateToSearchResult(SettingsSearchEntry entry)
    {
        _sidebar.Select(entry.Category);
        FrameworkElement? target = entry.ResolveTarget();
        if (target == null)
        {
            return;
        }

        Expander? expander = entry.ResolveExpander?.Invoke() ?? FindAncestorExpander(target);
        if (expander != null && !expander.IsExpanded)
        {
            expander.IsExpanded = true;
        }

        target.UpdateLayout();
        target.BringIntoView();
        FocusTarget(target);
        HighlightTarget(target);
    }

    private static FrameworkElement FindSectionTarget(FrameworkElement page, string label)
    {
        FrameworkElement? match = FindNamedOrHeaderedElement(page, label);
        return match ?? page;
    }

    private static FrameworkElement? FindNamedOrHeaderedElement(DependencyObject root, string label)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is GroupBox box && Equals(box.Header, label))
            {
                return box;
            }

            if (child is FrameworkElement element && AutomationProperties.GetName(element) == label)
            {
                return element;
            }

            FrameworkElement? nested = FindNamedOrHeaderedElement(child, label);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static Expander? FindAncestorExpander(DependencyObject element)
    {
        DependencyObject? current = LogicalTreeHelper.GetParent(element);
        while (current != null)
        {
            if (current is Expander expander)
            {
                return expander;
            }

            current = LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static void FocusTarget(FrameworkElement target)
    {
        Control? toFocus = target is Control control && control.Focusable && control.IsTabStop
            ? control
            : FindFirstFocusableControl(target);
        if (toFocus == null)
        {
            target.Focusable = true;
            if (!target.Focus())
            {
                FocusManager.SetFocusedElement(FocusManager.GetFocusScope(target), target);
            }

            return;
        }

        if (!toFocus.Focus())
        {
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(toFocus), toFocus);
        }
    }

    private static Control? FindFirstFocusableControl(DependencyObject root)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is Control control
                && control.Focusable
                && control.IsTabStop
                && control.Visibility == Visibility.Visible
                && control.IsEnabled)
            {
                return control;
            }

            Control? nested = FindFirstFocusableControl(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private void HighlightTarget(FrameworkElement target)
    {
        if (target is not Control && target is not Border)
        {
            return;
        }

        _highlightTimer?.Stop();
        if (target is Control control)
        {
            object? previousBrush = control.ReadLocalValue(Control.BorderBrushProperty);
            object? previousThickness = control.ReadLocalValue(Control.BorderThicknessProperty);
            control.SetResourceReference(Control.BorderBrushProperty, FluentThemeKeys.AccentBrush);
            control.BorderThickness = new Thickness(2);
            ScheduleRestore(() => RestoreControlBorder(control, previousBrush, previousThickness));
        }
        else if (target is Border border)
        {
            object? previousBrush = border.ReadLocalValue(Border.BorderBrushProperty);
            object? previousThickness = border.ReadLocalValue(Border.BorderThicknessProperty);
            border.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.AccentBrush);
            border.BorderThickness = new Thickness(2);
            ScheduleRestore(() => RestoreBorder(border, previousBrush, previousThickness));
        }
    }

    private void ScheduleRestore(Action restore)
    {
        _highlightTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _highlightTimer.Tick += (_, _) =>
        {
            _highlightTimer?.Stop();
            restore();
        };
        _highlightTimer.Start();
    }

    private static void RestoreControlBorder(Control control, object? previousBrush, object? previousThickness)
    {
        RestoreProperty(control, Control.BorderBrushProperty, previousBrush);
        RestoreProperty(control, Control.BorderThicknessProperty, previousThickness);
    }

    private static void RestoreBorder(Border border, object? previousBrush, object? previousThickness)
    {
        RestoreProperty(border, Border.BorderBrushProperty, previousBrush);
        RestoreProperty(border, Border.BorderThicknessProperty, previousThickness);
    }

    private static void RestoreProperty(DependencyObject target, DependencyProperty property, object? localValue)
    {
        if (localValue == DependencyProperty.UnsetValue)
        {
            target.ClearValue(property);
        }
        else
        {
            target.SetValue(property, localValue);
        }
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

    private static GroupBox AddSection(Panel sections, string title, params UIElement[] content)
    {
        var body = new StackPanel();
        foreach (UIElement element in content)
        {
            body.Children.Add(element);
        }

        var box = new GroupBox
        {
            Header = title,
            Content = body
        };
        sections.Children.Add(box);
        return box;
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
        else if (e.PropertyName is nameof(SettingsViewModel.ManualShield) or nameof(SettingsViewModel.AntiCheatSafeMode))
        {
            UpdateSidebarStatuses();
        }
    }

    private void OnCompanionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CompanionViewModel.ServerStatus) or nameof(CompanionViewModel.StatusText))
        {
            UpdateSidebarStatuses();
        }
    }

    private void UpdateSidebarStatuses()
    {
        _sidebar.UpdatePrivacyStatus(_model.ManualShield || _model.AntiCheatSafeMode);
        _sidebar.UpdateCompanionStatus(_companion.ServerStatus, _companion.StatusText);
    }

    private void RefillSkins() => _appearancePage?.RefillSkins();

    private void ShowFolderError()
    {
        _folderError.Text = _model.FolderError ?? string.Empty;
        _folderError.Visibility = _model.FolderError == null ? Visibility.Collapsed : Visibility.Visible;
        UIElementAutomationPeer.CreatePeerForElement(_folderError)
            .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
