using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

public sealed class PrivacySectionView : StackPanel
{
    private const double CardCornerRadius = 8;
    private const double CardBottomMargin = 12;
    private const string ShieldNote =
        "Khi lá chắn bật, mèo che mắt: không phản ứng, không phát tiếng gõ và không đếm phím. " +
        "Đây chỉ là biện pháp hỗ trợ, không bảo đảm che được mọi trường hợp. " +
        "Công tắc tắt thì mèo vẫn che mắt khi một ứng dụng được bảo vệ đang ở phía trước hoặc khi bạn ở ô mật khẩu.";
    private const string PasswordNote =
        "Mèo tự che mắt khi bạn ở ô mật khẩu, cho đến khi bạn rời ô đó; ô chưa kiểm tra xong thì mèo gõ ẩn danh. " +
        "Việc nhận ra chỉ là cố gắng tốt nhất. Không nhận ra được: lời nhắc mật khẩu của sudo hoặc ssh trong " +
        "terminal; ứng dụng chạy bằng quyền quản trị; ô nhập do ứng dụng tự vẽ mà không báo cho Windows. " +
        "Ứng dụng \"hiện mật khẩu\" bằng cách đổi sang một ô khác có thể làm mèo bỏ che mắt khi mật khẩu đang hiện. " +
        "Khi cần chắc chắn, hãy bật công tắc che mắt.";
    private const string PasswordStyleOnlyNote =
        "Hỏi sâu vào các ứng dụng này có thể làm chúng treo, nên mèo chỉ nhận ra ô mật khẩu chuẩn của Windows. " +
        "Ô mật khẩu do chính chúng vẽ sẽ không được nhận ra.";
    private const string ProtectedNote =
        "Nhập tên tiến trình, ví dụ KeePass hoặc KeePass.exe. Không nhận ra được tiện ích của trình quản lý " +
        "mật khẩu trong trình duyệt: hãy bật công tắc che mắt trước khi gõ bí mật ở đó.";
    private const string TerminalNote =
        "Trong terminal, mèo vẫn nhún theo nhịp gõ nhưng không biết bạn gõ phím nào. Cửa sổ console cổ điển " +
        "của Windows luôn được coi là terminal. Không nhận ra được terminal nằm trong trình soạn thảo như " +
        "VS Code: hãy bật công tắc che mắt trước khi gõ bí mật ở đó.";

    public PrivacySectionView(SettingsViewModel model)
    {
        Children.Add(BuildQuickTogglesCard(model));
        Children.Add(BuildSafeModeCard(model));
        Children.Add(BuildSectionHeading(SettingLabels.AdvancedAppLists));
        Children.Add(new AppListView(model.ProtectedApps, ProtectedNote));
        Children.Add(new AppListView(model.TerminalApps, TerminalNote));
        Children.Add(new AppListView(model.PasswordStyleOnlyApps, PasswordStyleOnlyNote));
    }

    private static Border BuildQuickTogglesCard(SettingsViewModel model)
    {
        var content = new StackPanel();
        content.Children.Add(BuildToggleRow(
            SettingLabels.ManualShield,
            SettingLabels.ManualShieldSummary,
            model,
            nameof(SettingsViewModel.ManualShield)));
        content.Children.Add(BuildDivider());
        content.Children.Add(BuildToggleRow(
            SettingLabels.GameGuard,
            SettingLabels.GameGuardSwitch,
            model,
            nameof(SettingsViewModel.GameGuard),
            SettingLabels.GameGuardSwitch));
        content.Children.Add(BuildDivider());
        content.Children.Add(BuildPasswordCaveatExpander());

        var card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(CardCornerRadius),
            Padding = new Thickness(14, 12, 14, 8),
            Margin = new Thickness(0, 0, 0, CardBottomMargin),
            Child = content
        };
        card.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.CardBackgroundBrush);
        card.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.CardBorderBrush);
        return card;
    }

    private static DockPanel BuildToggleRow(
        string title,
        string summary,
        SettingsViewModel model,
        string propertyName,
        string? screenReaderName = null)
    {
        string accessibleName = screenReaderName ?? title;
        var toggle = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };
        AutomationProperties.SetName(toggle, accessibleName);
        toggle.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(propertyName) { Source = model, Mode = BindingMode.TwoWay });
        DockPanel.SetDock(toggle, Dock.Right);

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var summaryBlock = new TextBlock
        {
            Text = summary,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0)
        };
        summaryBlock.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);

        var info = new StackPanel();
        info.Children.Add(titleBlock);
        info.Children.Add(summaryBlock);

        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        row.Children.Add(toggle);
        row.Children.Add(info);
        return row;
    }

    private static Border BuildDivider()
    {
        var divider = new Border
        {
            Height = 1,
            Margin = new Thickness(0, 10, 0, 10)
        };
        divider.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DividerBrush);
        return divider;
    }

    private static Expander BuildPasswordCaveatExpander()
    {
        var notes = new StackPanel();
        notes.Children.Add(SettingsControlFactory.BuildNote(ShieldNote));
        notes.Children.Add(SettingsControlFactory.BuildNote(PasswordNote));

        var header = new TextBlock
        {
            Text = SettingLabels.PasswordNoteTitle,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);

        var expander = new Expander
        {
            Header = header,
            IsExpanded = false,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Margin = new Thickness(-14, 0, -14, 0),
            Content = notes
        };
        AutomationProperties.SetName(expander, SettingLabels.PasswordNoteTitle);
        return expander;
    }

    private static Border BuildSafeModeCard(SettingsViewModel model)
    {
        var toggle = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };
        AutomationProperties.SetName(toggle, SettingLabels.SafeModeSwitch);
        toggle.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SettingsViewModel.AntiCheatSafeMode)) { Source = model, Mode = BindingMode.TwoWay });
        DockPanel.SetDock(toggle, Dock.Right);

        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning,
            FluentThemeKeys.WarningTextBrush,
            16,
            new Thickness(0, 0, 6, 0));

        var titleText = new TextBlock
        {
            Text = SettingLabels.SafeMode,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(icon);
        titleRow.Children.Add(titleText);

        var summaryBlock = new TextBlock
        {
            Text = SettingLabels.SafeModeSwitch,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0)
        };
        summaryBlock.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);

        var info = new StackPanel();
        info.Children.Add(titleRow);
        info.Children.Add(summaryBlock);

        var headerRow = new DockPanel();
        headerRow.Children.Add(toggle);
        headerRow.Children.Add(info);

        var caveat = new TextBlock
        {
            Text = SettingLabels.SafeModeNote,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0)
        };
        caveat.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);

        var body = new StackPanel();
        body.Children.Add(headerRow);
        body.Children.Add(caveat);

        var card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(CardCornerRadius),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, CardBottomMargin),
            Child = body
        };
        card.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WarningBackgroundBrush);
        card.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.WarningBorderBrush);
        AutomationProperties.SetName(card, SettingLabels.SafeMode);
        return card;
    }

    private static TextBlock BuildSectionHeading(string text)
    {
        var heading = new TextBlock
        {
            Text = text,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 4, 0, 8)
        };
        heading.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
        return heading;
    }
}
