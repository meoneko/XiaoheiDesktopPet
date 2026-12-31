using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SettingsWindow : Window
{
    private const double InitialWidth = 940;
    private const double InitialHeight = 680;
    private const double SmallestWidth = 600;
    private const double SmallestHeight = 420;
    private const double SidebarWidth = 220;
    private const double PageMargin = 20;
    internal const double PageMaxWidth = 680;
    internal const double Gap = SettingsControlFactory.Gap;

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
    private readonly SettingsSearchNavigator _navigator = new();
    private readonly SettingsSidebar _sidebar;
    private readonly SettingsInfoBarView _infoBars;
    private readonly ScrollViewer _pageScroller;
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

        ApplyTheme();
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
        _sidebar.SearchResultSelected += entry => _navigator.Navigate(_sidebar, entry);
        ShowCategory(SettingsCategory.Appearance);
        UpdateSidebarStatuses();

        _model.PropertyChanged += OnModelChanged;
        _companion.PropertyChanged += OnCompanionChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SourceInitialized += (_, _) => ApplyTheme();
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
        var host = new StackPanel { Margin = new Thickness(PageMargin, 16, PageMargin, 20) };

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
            Margin = new Thickness(0, 0, 0, 10)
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
            () => SettingsSearchNavigator.FindSectionTarget(_appearancePage, SettingLabels.Skin)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.MiniCount,
            SettingLabels.CategoryAppearance,
            SettingsCategory.Appearance,
            "so luong be nho mini count dan meo",
            () => SettingsSearchNavigator.FindSectionTarget(_appearancePage, SettingLabels.MiniCount)));
        return _appearancePage;
    }

    private StackPanel BuildDisplayAndInteractionPage()
    {
        var page = new DisplayInteractionPageView(_model);
        _pages[SettingsCategory.DisplayAndInteraction] = page;

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.StageModeTitle,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "che do hien thi meo 2d meo 3d ca hai",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.StageModeTitle)));
        RegisterSearchEntry(WardrobeSectionView.SearchEntry(page));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.Desk,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "meo 3d ban phim khoa bam xuyen co phong to thu nho zoom",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.Desk)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.DeskLayoutTitle,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "meo 3d ban phim 65 98 108 macbook trackpad ban di chuot",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.Desk)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.TaskbarPosition,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "taskbar thanh tac vu ngoi dung mep tren",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.TaskbarPosition)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.ScreenSpan,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "man hinh tat ca man hinh chinh multi monitor",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.ScreenSpan)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.MenuStyle,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "menu bong bong glass card radial wheel vong tron",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.MenuStyle)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.KeyboardReaction,
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "ban phim go phim phan ung nhun nhay",
            () => SettingsSearchNavigator.FindSectionTarget(page, SettingLabels.KeyboardReaction)));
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
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.ManualShield)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.GameGuard,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "game guard fullscreen 30 fps toan man hinh",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.GameGuardSwitch)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.SafeMode,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "anti-cheat safe mode an meo game chong gian lan",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.SafeModeSwitch)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.PasswordNoteTitle,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "mat khau password o nhap sudo ssh",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.PasswordNoteTitle)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.ProtectedApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "keepass 1password bitwarden ung dung bao ve",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.ProtectedApps)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.TerminalApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "terminal cmd pwsh powershell an danh",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.TerminalApps)));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.PasswordStyleOnlyApps,
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "office word excel photoshop do hoa",
            () => SettingsSearchNavigator.FindSectionTarget(privacySection, SettingLabels.PasswordStyleOnlyApps)));
        return page;
    }

    private StackPanel BuildAiCompanionPage()
    {
        StackPanel page = CreatePage(SettingsCategory.AiCompanion, SettingLabels.CategoryAiCompanion);
        var companionCard = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 10),
            Child = new CompanionSectionView(_companion)
        };
        companionCard.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.CardBackgroundBrush);
        companionCard.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.CardBorderBrush);
        page.Children.Add(companionCard);

        RegisterSearchEntry(new SettingsSearchEntry(
            "Máy chủ Trợ lý AI & Cổng (Port)",
            SettingLabels.CategoryAiCompanion,
            SettingsCategory.AiCompanion,
            "tro ly ai companion server cong port chuong",
            () => companionCard));
        RegisterSearchEntry(new SettingsSearchEntry(
            "Cấu hình cổng & bảo mật",
            SettingLabels.CategoryAiCompanion,
            SettingsCategory.AiCompanion,
            "cong port bao mat",
            () => SettingsSearchNavigator.FindSectionTarget(companionCard, "Cấu hình cổng & bảo mật")));

        if (_connectors.Any(connector => connector.Warning != null))
        {
            var introNote = SettingsControlFactory.BuildNote(McpLabels.Intro);
            introNote.Margin = new Thickness(0);
            var introExpander = new Expander
            {
                Header = "Lưu ý về Hook & MCP",
                IsExpanded = false,
                Margin = new Thickness(0, 0, 0, 10),
                Content = introNote
            };
            AutomationProperties.SetName(introExpander, "Lưu ý về Hook & MCP");
            page.Children.Add(introExpander);
        }

        IGrouping<string, ConnectorViewModel>[] toolGroups = _connectors
            .GroupBy(connector => connector.Title)
            .ToArray();
        var toolsGrid = new UniformGrid
        {
            Columns = 2,
            Margin = new Thickness(0, 0, 0, 10)
        };
        for (int i = 0; i < toolGroups.Length; i++)
        {
            IGrouping<string, ConnectorViewModel> tool = toolGroups[i];
            var rows = new List<UIElement>();
            foreach (ConnectorViewModel part in tool)
            {
                if (rows.Count > 0)
                {
                    var divider = new Border
                    {
                        Height = 1,
                        Margin = new Thickness(0, 8, 0, 8)
                    };
                    divider.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DividerBrush);
                    rows.Add(divider);
                }

                rows.Add(new ConnectorSectionView(part));
            }

            var body = new StackPanel();
            foreach (UIElement element in rows)
            {
                body.Children.Add(element);
            }

            var toolSection = new GroupBox
            {
                Header = tool.Key,
                Content = body,
                Margin = i % 2 == 0 ? new Thickness(0, 0, 5, 0) : new Thickness(5, 0, 0, 0)
            };
            toolsGrid.Children.Add(toolSection);
            RegisterSearchEntry(new SettingsSearchEntry(
                $"Kết nối {tool.Key}",
                SettingLabels.CategoryAiCompanion,
                SettingsCategory.AiCompanion,
                $"{tool.Key} hook mcp ket noi",
                () => toolSection));
        }

        if (toolGroups.Length > 0)
        {
            page.Children.Add(toolsGrid);
        }

        return page;
    }

    private StackPanel BuildDataAndSystemPage()
    {
        StackPanel page = CreatePage(SettingsCategory.DataAndSystem, SettingLabels.CategoryDataAndSystem);
        GroupBox typingSection = AddSection(page, SettingLabels.Typing, new TypingSectionView(_typing));
        GroupBox activitySection = AddSection(page, SettingLabels.Activities, BuildActivities());
        GroupBox dataSection = AddSection(page, "Nơi lưu dữ liệu", BuildDataFolder());

        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.Typing,
            SettingLabels.CategoryDataAndSystem,
            SettingsCategory.DataAndSystem,
            "so lan go phim dem phim dat lai reset hom nay tong cong",
            () => typingSection));
        RegisterSearchEntry(new SettingsSearchEntry(
            SettingLabels.Activities,
            SettingLabels.CategoryDataAndSystem,
            SettingsCategory.DataAndSystem,
            "xoa tien trinh hoat dong dan len mu khan meo 3d",
            () => activitySection));
        RegisterSearchEntry(new SettingsSearchEntry(
            "Nơi lưu dữ liệu",
            SettingLabels.CategoryDataAndSystem,
            SettingsCategory.DataAndSystem,
            "thu muc du lieu folder appdata mo thu muc",
            () => dataSection));
        return page;
    }

    private StackPanel BuildActivities()
    {
        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.ActivitiesNote));
        body.Children.Add(new ConfirmedReset(
            SettingLabels.ClearActivities,
            SettingLabels.ClearActivitiesQuestion,
            "Xóa hết",
            "Xác nhận xóa tiến trình",
            _model.ClearActivities));
        return body;
    }

    private void ShowCategory(SettingsCategory category)
    {
        foreach (KeyValuePair<SettingsCategory, StackPanel> entry in _pages)
        {
            entry.Value.Visibility = entry.Key == category ? Visibility.Visible : Visibility.Collapsed;
        }

        _pageScroller.ScrollToTop();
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

        Button open = SettingsControlFactory.BuildButton("Mở thư mục", _model.OpenDataFolder);
        open.Margin = new Thickness(Gap, 0, 0, 0);
        DockPanel.SetDock(open, Dock.Right);

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, Gap) };
        row.Children.Add(open);
        row.Children.Add(path);

        AutomationProperties.SetLiveSetting(_folderError, AutomationLiveSetting.Assertive);
        _folderError.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.DangerBrush);

        var panel = new StackPanel();
        panel.Children.Add(SettingsControlFactory.BuildNote(
            "Chứa tệp cài đặt, tiến độ gõ phím và khóa xác thực Trợ lý AI."));
        panel.Children.Add(row);
        panel.Children.Add(_folderError);
        return panel;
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
            Dispatcher.BeginInvoke(ApplyTheme);
        }
    }

    private void ApplyTheme()
    {
        FluentThemePalette palette = FluentThemePalette.ResolveCurrent();
        FluentThemeResources.Apply(Resources, palette);
        WindowTitleBarTheme.Apply(this, palette.Mode);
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
