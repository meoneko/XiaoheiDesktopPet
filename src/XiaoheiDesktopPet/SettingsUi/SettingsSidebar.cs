using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal sealed class SettingsSidebar : Border
{
    private const double IconSize = 16;
    private const double SearchIconSize = 14;
    private const double SidebarPadding = 10;
    private const double IconGap = 10;
    private const double StatusDotSize = 7;
    private const double ResultsMaxHeight = 240;
    private const string NavGroupName = "SettingsSidebarNav";

    private readonly SettingsSearchIndex _searchIndex;
    private readonly Dictionary<SettingsCategory, RadioButton> _items = new();
    private readonly Ellipse _privacyDot;
    private readonly Ellipse _companionDot;
    private readonly TextBox _searchBox;
    private readonly TextBlock _searchPlaceholder;
    private readonly Button _clearSearchButton;
    private readonly Border _searchResultsPanel;
    private readonly StackPanel _searchResultsList;
    private IReadOnlyList<SettingsSearchEntry> _currentHits = Array.Empty<SettingsSearchEntry>();

    public event Action<SettingsCategory>? CategorySelected;
    public event Action<SettingsSearchEntry>? SearchResultSelected;

    public SettingsCategory SelectedCategory { get; private set; } = SettingsCategory.Appearance;

    public SettingsSidebar(SettingsSearchIndex searchIndex)
    {
        _searchIndex = searchIndex;
        SetResourceReference(BackgroundProperty, FluentThemeKeys.SidebarBackgroundBrush);
        SetResourceReference(BorderBrushProperty, FluentThemeKeys.DividerBrush);
        BorderThickness = new Thickness(0, 0, 1, 0);
        Padding = new Thickness(SidebarPadding, 12, SidebarPadding, 12);

        (_searchBox, _searchPlaceholder, _clearSearchButton) = CreateSearchControls();
        _searchResultsList = new StackPanel();
        _searchResultsPanel = CreateResultsPanel(_searchResultsList);

        var navList = new StackPanel();
        KeyboardNavigation.SetDirectionalNavigation(navList, KeyboardNavigationMode.Cycle);

        AddCategory(navList, SettingsCategory.Appearance, SettingLabels.CategoryAppearance, VectorIcons.IconPalette);
        AddCategory(
            navList,
            SettingsCategory.DisplayAndInteraction,
            SettingLabels.CategoryDisplayAndInteraction,
            VectorIcons.IconMonitor);
        AddCategory(navList, SettingsCategory.Sound, SettingLabels.CategorySound, VectorIcons.IconSpeaker);
        _privacyDot = CreateStatusDot(SettingLabels.PrivacyStatusDotName, FluentThemeKeys.WarningBorderBrush);
        AddCategory(
            navList,
            SettingsCategory.PrivacyAndSafety,
            SettingLabels.CategoryPrivacyAndSafety,
            VectorIcons.IconEye,
            _privacyDot);
        _companionDot = CreateStatusDot(SettingLabels.CompanionStatusDotName, FluentThemeKeys.SuccessBrush);
        AddCategory(
            navList,
            SettingsCategory.AiCompanion,
            SettingLabels.CategoryAiCompanion,
            VectorIcons.IconSpark,
            _companionDot);
        AddCategory(navList, SettingsCategory.DataAndSystem, SettingLabels.CategoryDataAndSystem, VectorIcons.IconSettings);

        _items[SettingsCategory.Appearance].IsChecked = true;

        var sidebarStack = new StackPanel();
        sidebarStack.Children.Add(BuildSearchHeader());
        sidebarStack.Children.Add(_searchResultsPanel);
        sidebarStack.Children.Add(navList);
        Child = sidebarStack;
    }

    private FrameworkElement BuildSearchHeader()
    {
        var searchIcon = VectorIconElement.Create(
            VectorIcons.IconSearch,
            FluentThemeKeys.TextSecondaryBrush,
            SearchIconSize,
            new Thickness(8, 0, 6, 0));
        searchIcon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        searchIcon.IsHitTestVisible = false;

        var inputGrid = new Grid();
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(searchIcon, 0);
        inputGrid.Children.Add(searchIcon);

        Grid.SetColumn(_searchBox, 1);
        inputGrid.Children.Add(_searchBox);

        Grid.SetColumn(_searchPlaceholder, 1);
        inputGrid.Children.Add(_searchPlaceholder);

        Grid.SetColumn(_clearSearchButton, 2);
        inputGrid.Children.Add(_clearSearchButton);

        var container = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 10),
            Child = inputGrid
        };
        container.SetResourceReference(BackgroundProperty, FluentThemeKeys.InputBackgroundBrush);
        container.SetResourceReference(BorderBrushProperty, FluentThemeKeys.InputBorderBrush);
        return container;
    }

    private (TextBox Box, TextBlock Placeholder, Button Clear) CreateSearchControls()
    {
        var box = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0, 6, 4, 6),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(box, SettingLabels.SearchInputName);
        box.TextChanged += (_, _) => RefreshSearch();
        box.PreviewKeyDown += OnSearchBoxKeyDown;

        var placeholder = new TextBlock
        {
            Text = SettingLabels.SearchPlaceholder,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Margin = new Thickness(2, 0, 0, 0)
        };
        placeholder.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);

        var clear = new Button
        {
            Content = VectorIconElement.Create(VectorIcons.IconClose, FluentThemeKeys.TextSecondaryBrush, 11),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 4, 6, 4),
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetName(clear, SettingLabels.SearchClear);
        clear.Click += (_, _) =>
        {
            _searchBox.Text = string.Empty;
            _searchBox.Focus();
        };

        return (box, placeholder, clear);
    }

    private static Border CreateResultsPanel(StackPanel resultsList)
    {
        var scroller = new ScrollViewer
        {
            MaxHeight = ResultsMaxHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            Content = resultsList
        };

        var panel = new Border
        {
            Name = "SearchResultsPopup",
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            Margin = new Thickness(0, -4, 0, 10),
            Visibility = Visibility.Collapsed,
            Child = scroller
        };
        panel.SetResourceReference(BackgroundProperty, FluentThemeKeys.CardBackgroundBrush);
        panel.SetResourceReference(BorderBrushProperty, FluentThemeKeys.CardBorderStrongBrush);
        return panel;
    }

    private void RefreshSearch()
    {
        string text = _searchBox.Text;
        bool hasText = !string.IsNullOrWhiteSpace(text);
        _searchPlaceholder.Visibility = string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;
        _clearSearchButton.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

        _searchResultsList.Children.Clear();
        if (!hasText)
        {
            _currentHits = Array.Empty<SettingsSearchEntry>();
            _searchResultsPanel.Visibility = Visibility.Collapsed;
            return;
        }

        _currentHits = _searchIndex.Search(text);
        if (_currentHits.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = SettingLabels.SearchNoResults,
                Padding = new Thickness(8, 8, 8, 8),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
            _searchResultsList.Children.Add(empty);
        }
        else
        {
            foreach (SettingsSearchEntry hit in _currentHits)
            {
                _searchResultsList.Children.Add(BuildSearchResultButton(hit));
            }
        }

        _searchResultsPanel.Visibility = Visibility.Visible;
    }

    private Button BuildSearchResultButton(SettingsSearchEntry entry)
    {
        var title = new TextBlock
        {
            Text = entry.Title,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var category = new TextBlock
        {
            Text = entry.CategoryLabel,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        category.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);

        var content = new StackPanel();
        content.Children.Add(title);
        content.Children.Add(category);

        var button = new Button
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 1, 0, 1),
            MinWidth = 0,
            Content = content
        };
        AutomationProperties.SetName(button, $"{entry.Title} ({entry.CategoryLabel})");
        button.Click += (_, _) => ChooseSearchResult(entry);
        return button;
    }

    private void ChooseSearchResult(SettingsSearchEntry entry)
    {
        _searchResultsPanel.Visibility = Visibility.Collapsed;
        SearchResultSelected?.Invoke(entry);
    }

    private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _currentHits.Count > 0)
        {
            e.Handled = true;
            ChooseSearchResult(_currentHits[0]);
        }
        else if (e.Key == Key.Escape && _searchResultsPanel.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            _searchResultsPanel.Visibility = Visibility.Collapsed;
        }
        else if (e.Key == Key.Down && _searchResultsList.Children.Count > 0 && _searchResultsList.Children[0] is Button first)
        {
            e.Handled = true;
            first.Focus();
        }
    }

    public void Select(SettingsCategory category)
    {
        if (_items.TryGetValue(category, out RadioButton? button))
        {
            button.IsChecked = true;
        }
    }

    public void UpdatePrivacyStatus(bool isActive)
    {
        _privacyDot.Visibility = isActive ? Visibility.Visible : Visibility.Collapsed;
        _privacyDot.ToolTip = isActive ? SettingLabels.PrivacyStatusActiveTooltip : null;
    }

    public void UpdateCompanionStatus(CompanionServerStatus status, string statusText)
    {
        if (status == CompanionServerStatus.Off)
        {
            _companionDot.Visibility = Visibility.Collapsed;
            _companionDot.ToolTip = null;
            return;
        }

        string brushKey = status == CompanionServerStatus.Running
            ? FluentThemeKeys.SuccessBrush
            : FluentThemeKeys.DangerBrush;
        _companionDot.SetResourceReference(Shape.FillProperty, brushKey);
        _companionDot.Visibility = Visibility.Visible;
        _companionDot.ToolTip = statusText;
    }

    private static Ellipse CreateStatusDot(string automationName, string brushKey)
    {
        var dot = new Ellipse
        {
            Width = StatusDotSize,
            Height = StatusDotSize,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Visibility = Visibility.Collapsed
        };
        dot.SetResourceReference(Shape.FillProperty, brushKey);
        AutomationProperties.SetName(dot, automationName);
        return dot;
    }

    private void AddCategory(
        Panel navList,
        SettingsCategory category,
        string label,
        string iconPath,
        Ellipse? statusDot = null)
    {
        var row = new DockPanel { LastChildFill = true };
        UIElement icon = VectorIconElement.Create(
            iconPath,
            FluentThemeKeys.TextSecondaryBrush,
            IconSize,
            new Thickness(0, 0, IconGap, 0));
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);

        if (statusDot != null)
        {
            DockPanel.SetDock(statusDot, Dock.Right);
            row.Children.Add(statusDot);
        }

        row.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var button = new RadioButton
        {
            GroupName = NavGroupName,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = row
        };
        button.SetResourceReference(StyleProperty, FluentThemeKeys.SidebarNavItemStyle);
        AutomationProperties.SetName(button, label);
        button.Checked += (_, _) =>
        {
            SelectedCategory = category;
            CategorySelected?.Invoke(category);
        };

        _items[category] = button;
        navList.Children.Add(button);
    }
}
