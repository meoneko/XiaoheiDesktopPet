using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class AppListView : Expander
{
    private const double ListHeight = 96;
    private const double BadgeCornerRadius = 10;

    private readonly AppListSetting _list;
    private readonly TextBlock _countBadge = new()
    {
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly ListBox _names = new()
    {
        Height = ListHeight,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
    };
    private readonly TextBox _entry = new() { VerticalContentAlignment = VerticalAlignment.Center };

    public AppListView(AppListSetting list, string note)
    {
        _list = list;
        // As in WardrobeSectionView: a derived control does not get the style of its base type by itself.
        SetResourceReference(StyleProperty, typeof(Expander));
        IsExpanded = false;
        Margin = new Thickness(0, 0, 0, 6);
        AutomationProperties.SetName(this, list.Label);
        Header = BuildHeader(list.Label);
        Content = BuildBody(note);

        UpdateCountBadge();
        _list.PropertyChanged += (_, _) => UpdateCountBadge();
    }

    private DockPanel BuildHeader(string label)
    {
        AutomationProperties.SetName(_countBadge, $"Số lượng: {label}");
        _countBadge.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);

        var pill = new Border
        {
            CornerRadius = new CornerRadius(BadgeCornerRadius),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(SettingsWindow.Gap, 0, SettingsWindow.Gap, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _countBadge
        };
        pill.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.CardSubtleBrush);
        pill.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.CardBorderBrush);
        DockPanel.SetDock(pill, Dock.Right);

        var title = new TextBlock
        {
            Text = label,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var header = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        header.Children.Add(pill);
        header.Children.Add(title);
        return header;
    }

    private StackPanel BuildBody(string note)
    {
        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(note));

        AutomationProperties.SetName(_names, _list.Label);
        _names.SetBinding(
            ItemsControl.ItemsSourceProperty,
            new Binding(nameof(AppListSetting.Names)) { Source = _list, Mode = BindingMode.OneWay });
        _names.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                RemoveSelected();
                e.Handled = true;
            }
        };
        body.Children.Add(_names);
        body.Children.Add(BuildEntryRow());
        body.Children.Add(BuildListButtons());
        return body;
    }

    private void UpdateCountBadge()
    {
        _countBadge.Text = SettingLabels.AppCount(_list.Names.Count);
    }

    private DockPanel BuildEntryRow()
    {
        Button add = BuildButton("Thêm", $"Thêm vào {_list.Label}", AddEntry);
        add.Margin = new Thickness(SettingsWindow.Gap, 0, 0, 0);
        DockPanel.SetDock(add, Dock.Right);

        AutomationProperties.SetName(_entry, $"Tên tiến trình thêm vào: {_list.Label}");
        _entry.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                AddEntry();
                e.Handled = true;
            }
        };

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, SettingsWindow.Gap) };
        row.Children.Add(add);
        row.Children.Add(_entry);
        return row;
    }

    private WrapPanel BuildListButtons()
    {
        Button remove = BuildButton("Bỏ mục đang chọn", $"Bỏ khỏi {_list.Label}", RemoveSelected);
        remove.IsEnabled = false;
        _names.SelectionChanged += (_, _) => remove.IsEnabled = _names.SelectedItem != null;

        var buttons = new WrapPanel();
        buttons.Children.Add(remove);
        buttons.Children.Add(BuildButton("Khôi phục mặc định", $"Khôi phục mặc định: {_list.Label}", _list.Restore));
        return buttons;
    }

    private static Button BuildButton(string text, string screenReaderName, Action onClick)
    {
        Button button = SettingsControlFactory.BuildButton(text, onClick);
        AutomationProperties.SetName(button, screenReaderName);
        button.Margin = new Thickness(0, 0, SettingsWindow.Gap, SettingsWindow.Gap);
        return button;
    }

    private void AddEntry()
    {
        _list.Add(_entry.Text);
        _entry.Clear();
    }

    // The neighbour takes the selection, so the keyboard stays where it was in the list.
    private void RemoveSelected()
    {
        if (_names.SelectedItem is not string name)
        {
            return;
        }

        int index = _names.SelectedIndex;
        bool hadFocus = _names.IsKeyboardFocusWithin;
        _list.Remove(name);
        _names.SelectedIndex = Math.Min(index, _names.Items.Count - 1);
        if (hadFocus && (_names.SelectedItem != null))
        {
            _names.UpdateLayout();
            (_names.ItemContainerGenerator.ContainerFromItem(_names.SelectedItem) as ListBoxItem)?.Focus();
        }
    }
}
