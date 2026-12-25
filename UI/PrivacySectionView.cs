using System.Windows.Controls;

namespace XiaoheiDesktopPet.UI;

public sealed class PrivacySectionView : StackPanel
{
    private const string ShieldNote =
        "Khi lá chắn bật, mèo che mắt: không phản ứng, không phát tiếng gõ và không đếm phím. " +
        "Đây chỉ là biện pháp hỗ trợ, không bảo đảm che được mọi trường hợp. " +
        "Công tắc tắt thì mèo vẫn che mắt khi một ứng dụng được bảo vệ đang ở phía trước.";
    private const string ProtectedNote =
        "Nhập tên tiến trình, ví dụ KeePass hoặc KeePass.exe. Không nhận ra được tiện ích của trình quản lý " +
        "mật khẩu trong trình duyệt: hãy bật công tắc che mắt trước khi gõ bí mật ở đó.";
    private const string TerminalNote =
        "Trong terminal, mèo vẫn nhún theo nhịp gõ nhưng không biết bạn gõ phím nào. Cửa sổ console cổ điển " +
        "của Windows luôn được coi là terminal. Không nhận ra được terminal nằm trong trình soạn thảo như " +
        "VS Code: hãy bật công tắc che mắt trước khi gõ bí mật ở đó.";

    public PrivacySectionView(SettingsViewModel model)
    {
        Children.Add(SettingsWindow.BuildCheckBox(
            SettingLabels.ManualShield, model, nameof(SettingsViewModel.ManualShield)));
        Children.Add(new TextBlock
        {
            Text = ShieldNote,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        });
        Children.Add(new AppListView(model.ProtectedApps, ProtectedNote));
        Children.Add(new AppListView(model.TerminalApps, TerminalNote));
    }
}
