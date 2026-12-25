using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace XiaoheiDesktopPet.UI;

public sealed class AppListView : StackPanel
{
    private const double ListHeight = 96;

    private readonly AppListSetting _list;
    private readonly ListBox _names = new()
    {
        Height = ListHeight,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
    };
    private readonly TextBox _entry = new() { VerticalContentAlignment = VerticalAlignment.Center };

    public AppListView(AppListSetting list, string note)
    {
        _list = list;
        Children.Add(new TextBlock { Text = list.Label, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
        Children.Add(new TextBlock
        {
            Text = note,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        });

        AutomationProperties.SetName(_names, list.Label);
        _names.SetBinding(
            ItemsControl.ItemsSourceProperty,
            new Binding(nameof(AppListSetting.Names)) { Source = list, Mode = BindingMode.OneWay });
        _names.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                RemoveSelected();
                e.Handled = true;
            }
        };
        Children.Add(_names);
        Children.Add(BuildEntryRow());
        Children.Add(BuildListButtons());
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
        Button button = SettingsWindow.BuildButton(text, onClick);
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
