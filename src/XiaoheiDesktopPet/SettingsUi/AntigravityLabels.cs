using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.SettingsUi;

public static class AntigravityLabels
{
    public const string Title = "Antigravity";
    public const string NotFound = "Không tìm thấy Antigravity trên máy này.";
    public const string Reports =
        "Antigravity báo được: đang nghĩ, đang viết mã, xong, lỗi. Không hỗ trợ báo chờ duyệt, vì Antigravity "
        + "không có sự kiện nào cho việc đó. Pet chỉ nhận mã phiên, tên sự kiện và tên thư mục dự án, ngay trên "
        + "máy này.";
    public const string HooksDisabled =
        "Hook của pet trong file này đang đặt \"enabled\": false nên Antigravity không chạy cho tới khi bạn bật lại.";
    public const string SharedFile =
        "Theo tài liệu của Antigravity, ứng dụng, IDE và lệnh agy cùng đọc file này.";
    public const string WhileWaiting =
        "Antigravity không báo khi bạn huỷ lượt (Esc) hay lúc chờ bạn duyệt: huy hiệu giữ nguyên rồi tự mất sau 1 "
        + "phút, và hiện lại khi có việc mới.";
    public const string QuotedPath =
        "Đường dẫn pet có khoảng trắng hoặc ký tự đặc biệt: cần agy 1.5.8 trở lên, còn ứng dụng và IDE thì chưa "
        + "rõ. Nếu không thấy huy hiệu, hãy ngắt kết nối, chuyển pet sang thư mục không có các ký tự đó rồi kết "
        + "nối lại.";

    private const string UnknownFolder =
        "Không xác định được thư mục người dùng nên pet không biết file nào để sửa.";
    private const string CannotInstall = "Không tự cài được với đường dẫn hoặc cách chạy pet này. File được giữ nguyên.";

    public static ConnectorTexts Texts { get; } = new(
        Title,
        NotFound,
        Reports,
        HooksDisabled,
        problem => problem == ConfigOutcome.Unsupported ? UnknownFolder : ConnectorLabels.Problem(problem),
        outcome => outcome == ConfigOutcome.Unsupported ? CannotInstall : ConnectorLabels.Refused(outcome),
        Notes);

    private static IEnumerable<string> Notes(ConnectorSnapshot found)
    {
        yield return SharedFile;
        yield return WhileWaiting;
        if (found.HasQuotedPath && found.CanBeCommand)
        {
            yield return QuotedPath;
        }
    }
}
