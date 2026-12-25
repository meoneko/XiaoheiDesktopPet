using System.Windows.Controls;

namespace XiaoheiDesktopPet.UI;

public sealed class PrivacySectionView : StackPanel
{
    private const string ShieldNote =
        "Khi lá chắn bật, mèo che mắt: không phản ứng, không phát tiếng gõ và không đếm phím. " +
        "Đây chỉ là biện pháp hỗ trợ, không bảo đảm che được mọi trường hợp. " +
        "Công tắc tắt thì mèo vẫn che mắt khi một ứng dụng được bảo vệ đang ở phía trước hoặc khi bạn ở ô mật khẩu.";
    private const string PasswordNote =
        "Mèo tự che mắt khi bạn ở ô mật khẩu, cho đến khi bạn rời ô đó; ô chưa kiểm tra xong thì mèo gõ ẩn danh. " +
        "Việc nhận ra chỉ là cố gắng tốt nhất. Không nhận ra được: lời nhắc mật khẩu của sudo hoặc ssh trong " +
        "terminal; ứng dụng chạy bằng quyền quản trị; ô nhập do ứng dụng tự vẽ mà không báo cho Windows. " +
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
        Children.Add(SettingsWindow.BuildCheckBox(
            SettingLabels.ManualShield, model, nameof(SettingsViewModel.ManualShield)));
        Children.Add(BuildNote(ShieldNote));
        Children.Add(BuildNote(PasswordNote));
        Children.Add(new AppListView(model.ProtectedApps, ProtectedNote));
        Children.Add(new AppListView(model.TerminalApps, TerminalNote));
        Children.Add(new AppListView(model.PasswordStyleOnlyApps, PasswordStyleOnlyNote));
    }

    private static TextBlock BuildNote(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
    };
}
