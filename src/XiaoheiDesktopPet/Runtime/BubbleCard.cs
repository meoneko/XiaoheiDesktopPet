using System.Windows.Controls;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.World;
using static XiaoheiDesktopPet.Runtime.BubbleMenuParts;
using static XiaoheiDesktopPet.Theme.VectorIcons;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>Neko Glass Card: one glass card with a title row, two big tiles, two tabs and the skins.</summary>
internal sealed class BubbleCard
{
    private enum Tab { Tricks, Squad }

    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly BubbleMenuActions _actions;
    private readonly Action _redraw;

    private Tab _tab = Tab.Tricks;

    public BubbleCard(PetWorld world, SettingsStore settings, BubbleMenuActions actions, Action redraw)
    {
        _world = world;
        _settings = settings;
        _actions = actions;
        _redraw = redraw;
    }

    public Border Build()
    {
        var bodyStack = new StackPanel
        {
            Orientation = Orientation.Vertical
        };
        bodyStack.Children.Add(BuildHeader());
        bodyStack.Children.Add(BuildQuickTiles());
        bodyStack.Children.Add(BuildTabBar());
        bodyStack.Children.Add(_tab == Tab.Tricks ? BuildTricks() : BuildSquad());
        bodyStack.Children.Add(BuildSkinRow());

        return new Border
        {
            Width = 348,
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(13),
            Background = new SolidColorBrush(GlassBg),
            BorderBrush = new SolidColorBrush(GlassBorder),
            BorderThickness = new Thickness(1.2),
            Effect = CreateDeepShadow(),
            RenderTransformOrigin = new Point(0.5, 0.9),
            Child = bodyStack
        };
    }

    private Grid BuildHeader()
    {
        bool insideTaskbar = _settings.Current.WalkInsideTaskbar;
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid titleGrid = BuildTitle();
        Grid.SetColumn(titleGrid, 0);
        headerGrid.Children.Add(titleGrid);

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        // Taskbar stance toggle pill
        headerActions.Children.Add(CreateCompactHeaderPill(
            IconPin,
            insideTaskbar ? "Taskbar" : "Mép trên",
            "Đổi vị trí đứng trên / mép trên Taskbar",
            _actions.ToggleTaskbarPosition));

        // Switch to Radial Cat Wheel button
        headerActions.Children.Add(CreateCompactHeaderPill(
            IconWheel,
            "Vòng",
            "Chuyển sang kiểu Radial Cat Wheel",
            _actions.ToggleMenuStyle,
            margin: new Thickness(4, 0, 0, 0),
            accentTint: Color.FromArgb(42, 129, 140, 248),
            accentFg: Color.FromRgb(165, 180, 252)));

        headerActions.Children.Add(CreateIconOnlyButton(
            IconSettings, TextMuted, SettingLabels.Settings, _actions.OpenSettings, margin: new Thickness(4, 0, 0, 0)));

        // Close icon button
        headerActions.Children.Add(CreateIconOnlyButton(
            IconClose,
            TextMuted,
            "Đóng menu (Esc)",
            _actions.CloseMenu,
            margin: new Thickness(4, 0, 0, 0)));

        Grid.SetColumn(headerActions, 1);
        headerGrid.Children.Add(headerActions);
        return headerGrid;
    }

    private Grid BuildTitle()
    {
        var skin = _world.CurrentSkin;
        var titleGrid = new Grid
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            ClipToBounds = true
        };
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var skinDot = new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(skin.BodyColor),
            BorderBrush = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
            BorderThickness = new Thickness(1.2),
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(skinDot, 0);
        titleGrid.Children.Add(skinDot);

        var skinTitle = new TextBlock
        {
            Text = skin.Name,
            ToolTip = skin.Name,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextPrimary),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        };
        Grid.SetColumn(skinTitle, 1);
        titleGrid.Children.Add(skinTitle);

        var countBadge = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 1.5, 6, 1.5),
            Margin = new Thickness(6, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromArgb(46, 52, 211, 153)),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = $"{_world.MiniBlobCount} bé",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183))
            }
        };
        Grid.SetColumn(countBadge, 2);
        titleGrid.Children.Add(countBadge);
        return titleGrid;
    }

    private Grid BuildQuickTiles()
    {
        var quickGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var slingTile = CreateQuickActionTile(
            IconSlingshot,
            _world.SlingshotModeArmed ? "Súng cao su • Bật" : "Súng cao su",
            "Shift+Kéo",
            Color.FromRgb(251, 113, 133),
            _world.SlingshotModeArmed,
            _actions.ToggleSlingshot);
        Grid.SetColumn(slingTile, 0);
        quickGrid.Children.Add(slingTile);

        var recallTile = CreateQuickActionTile(
            IconRecall,
            "Gọi cả đàn về",
            "Đúp chuột",
            Color.FromRgb(52, 211, 153),
            false,
            _actions.RecallAll);
        Grid.SetColumn(recallTile, 2);
        quickGrid.Children.Add(recallTile);
        return quickGrid;
    }

    private Border BuildTabBar()
    {
        var tabBar = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(3),
            Margin = new Thickness(0, 0, 0, 9),
            Background = new SolidColorBrush(Color.FromArgb(85, 8, 10, 16))
        };

        var tabGrid = new Grid();
        tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var tricksTabBtn = CreateSegmentTabButton(IconSpark, "Biến trò", _tab == Tab.Tricks, () =>
        {
            _tab = Tab.Tricks;
            _redraw();
        });
        Grid.SetColumn(tricksTabBtn, 0);
        tabGrid.Children.Add(tricksTabBtn);

        var squadTabBtn = CreateSegmentTabButton(IconPaw, "Đội hình", _tab == Tab.Squad, () =>
        {
            _tab = Tab.Squad;
            _redraw();
        });
        Grid.SetColumn(squadTabBtn, 1);
        tabGrid.Children.Add(squadTabBtn);

        tabBar.Child = tabGrid;
        return tabBar;
    }

    private Grid BuildTricks()
    {
        var trickGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        for (int i = 0; i < 5; i++)
        {
            trickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var tricks = new (string Icon, string Label, bool Active, Action OnClick)[]
        {
            Formation(IconTower, "Tháp", FormationMode.TowerStack),
            Formation(IconBowling, "Bowling", FormationMode.BowlingGame),
            (IconSpark, "Hợp thể", _world.CurrentFormation == FormationMode.MegaMerged, _actions.ToggleMerge),
            Formation(IconEye, "Ló đầu", FormationMode.PeekSquad),
            (IconMoon, "Ngủ", false, _actions.TakeNap)
        };

        for (int i = 0; i < tricks.Length; i++)
        {
            var t = tricks[i];
            var margin = new Thickness(0, 0, i < tricks.Length - 1 ? 5 : 0, 0);
            var btn = CreateVerticalTrickTile(t.Icon, t.Label, t.Active, t.OnClick, margin);
            Grid.SetColumn(btn, i);
            trickGrid.Children.Add(btn);
        }
        return trickGrid;

        (string, string, bool, Action) Formation(string icon, string label, FormationMode formation)
            => (icon, label, _world.CurrentFormation == formation, () => _actions.SetFormation(formation));
    }

    private StackPanel BuildSquad()
    {
        var squadPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };

        var formGrid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var f1 = CreateFormationChip("Diễu hành", FormationMode.ParadeLine);
        var f2 = CreateFormationChip("Quỹ đạo", FormationMode.OrbitRing);
        var f3 = CreateFormationChip("Tự do", FormationMode.FreeRoam);
        Grid.SetColumn(f1, 0);
        Grid.SetColumn(f2, 2);
        Grid.SetColumn(f3, 4);
        formGrid.Children.Add(f1);
        formGrid.Children.Add(f2);
        formGrid.Children.Add(f3);
        squadPanel.Children.Add(formGrid);

        squadPanel.Children.Add(BuildMiniCountRow());
        return squadPanel;
    }

    private Border BuildMiniCountRow()
    {
        var stepperRow = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 5, 8, 5),
            Background = new SolidColorBrush(TileBg),
            BorderBrush = new SolidColorBrush(TileBorder),
            BorderThickness = new Thickness(1)
        };

        var stepGrid = new Grid();
        stepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        stepGrid.Children.Add(new TextBlock
        {
            Text = "Số lượng Hắc Hưu (3–12)",
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            Foreground = new SolidColorBrush(TextMuted),
            VerticalAlignment = VerticalAlignment.Center
        });

        var stepBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        stepBtns.Children.Add(CreateStepperButton("−", () => _actions.ChangeMiniCount(-1)));
        stepBtns.Children.Add(new TextBlock
        {
            Text = _world.MiniBlobCount.ToString(),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextPrimary),
            Width = 24,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        stepBtns.Children.Add(CreateStepperButton("+", () => _actions.ChangeMiniCount(1)));
        Grid.SetColumn(stepBtns, 1);
        stepGrid.Children.Add(stepBtns);

        stepperRow.Child = stepGrid;
        return stepperRow;
    }

    private Border BuildSkinRow()
    {
        var skinFooter = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 9, 0, 0)
        };

        var skinGrid = new Grid();
        skinGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        skinGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        skinGrid.Children.Add(new TextBlock
        {
            Text = "Màu lông",
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(TextMuted),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        var swatches = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        for (int i = 0; i < _world.SkinRegistry.Skins.Count; i++)
        {
            int idx = i;
            var s = _world.SkinRegistry.Skins[i];
            swatches.Children.Add(CreateSkinSwatchDot(s, idx == _world.CurrentSkinIndex, () => _actions.SelectSkin(s)));
        }

        Grid.SetColumn(swatches, 1);
        skinGrid.Children.Add(swatches);
        skinFooter.Child = skinGrid;
        return skinFooter;
    }

    private static Border CreateQuickActionTile(
        string iconData,
        string title,
        string shortcut,
        Color accent,
        bool active,
        Action onClick)
    {
        var bgNormal = active ? Color.FromArgb(52, accent.R, accent.G, accent.B) : TileBg;
        var bgHover = active ? Color.FromArgb(72, accent.R, accent.G, accent.B) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(145, accent.R, accent.G, accent.B) : TileBorder;

        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconBox = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(active ? accent : Color.FromArgb(44, accent.R, accent.G, accent.B)),
            Child = VectorIconElement.Create(iconData, active ? Colors.White : accent, 15)
        };
        topRow.Children.Add(iconBox);

        var badge = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(5, 1.5, 5, 1.5),
            Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = shortcut,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(196, 204, 222))
            }
        };
        Grid.SetColumn(badge, 1);
        topRow.Children.Add(badge);

        var stack = new StackPanel();
        stack.Children.Add(topRow);
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary)
        });

        var tile = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 8, 9, 8),
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = stack
        };

        return AsButton(tile, bgNormal, bgHover, onClick);
    }

    private static Border CreateSegmentTabButton(string iconData, string text, bool active, Action onClick)
    {
        var fg = active ? TextPrimary : TextMuted;
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(VectorIconElement.Create(iconData, fg, 13, new Thickness(0, 0, 5, 0)));
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(fg),
            VerticalAlignment = VerticalAlignment.Center
        });

        var bgNormal = active ? Color.FromArgb(40, 255, 255, 255) : Colors.Transparent;
        var btn = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 5.5, 6, 5.5),
            Background = new SolidColorBrush(bgNormal),
            Cursor = Cursors.Hand,
            Child = row
        };

        if (!active)
        {
            btn.MouseEnter += (_, _) => btn.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
            btn.MouseLeave += (_, _) => btn.Background = new SolidColorBrush(Colors.Transparent);
        }

        OnClick(btn, onClick);
        return btn;
    }

    private static Border CreateVerticalTrickTile(string iconData, string label, bool active, Action onClick, Thickness margin)
    {
        var accent = Color.FromRgb(165, 180, 252);
        var bgNormal = active ? Color.FromArgb(56, 99, 102, 241) : TileBg;
        var bgHover = active ? Color.FromArgb(74, 99, 102, 241) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(135, 129, 140, 248) : TileBorder;
        var fg = active ? accent : TextPrimary;

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(VectorIconElement.Create(iconData, fg, 15, new Thickness(0, 0, 0, 4)));
        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10.5,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(fg),
            HorizontalAlignment = HorizontalAlignment.Center
        });

        var tile = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(3, 7, 3, 7),
            Margin = margin,
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = stack
        };

        return AsButton(tile, bgNormal, bgHover, onClick);
    }

    private Border CreateFormationChip(string label, FormationMode formation)
    {
        bool active = _world.CurrentFormation == formation;
        var bgNormal = active ? Color.FromArgb(54, 56, 189, 248) : TileBg;
        var bgHover = active ? Color.FromArgb(72, 56, 189, 248) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(135, 56, 189, 248) : TileBorder;
        var fg = active ? Color.FromRgb(186, 230, 253) : TextPrimary;

        var chip = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 6, 6, 6),
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(fg),
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };

        return AsButton(chip, bgNormal, bgHover, () => _actions.SetFormation(formation));
    }
}
