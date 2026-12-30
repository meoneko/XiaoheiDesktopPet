using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.SettingsUi;

public static class ConnectorLabels
{
    public const string Title = "Claude Code";
    public const string HooksHeading = "Cho pet thấy trợ lý đang làm gì (hook)";
    public const string Connect = "Kết nối";
    public const string Repair = "Sửa đường dẫn";
    public const string Update = "Cập nhật";
    public const string Disconnect = "Ngắt kết nối";
    public const string Copy = "Sao chép đoạn cấu hình";
    public const string FileName = "File cấu hình sẽ được sửa";

    public const string Checking = "Đang kiểm tra...";
    public const string NotFound = "Không tìm thấy Claude Code trên máy này.";
    public const string NotConnected = "Chưa kết nối.";
    public const string PartlyConnected = "Chưa kết nối đủ: file mới có một phần mục của pet.";
    public const string Connected = "Đã kết nối.";
    public const string OtherFolder = "Đang kết nối tới một pet ở thư mục khác.";

    public const string Reports =
        "Claude Code báo được: đang nghĩ, đang viết mã, chờ duyệt, xong, lỗi. Pet chỉ nhận mã phiên, tên sự kiện "
        + "và tên thư mục dự án, ngay trên máy này.";
    public const string WhatConnectingDoes =
        "Kết nối giữ bản cũ của file ngay cạnh nó và bật nhận trạng thái ở mục Trợ lý AI. Nếu phiên đang mở "
        + "chưa hiện huy hiệu, hãy mở phiên mới.";
    public const string DisconnectBeforeMoving = "Hãy ngắt kết nối trước khi xoá hoặc chuyển thư mục chứa pet.";
    public const string HooksDisabled =
        "File này đang đặt disableAllHooks nên Claude Code không chạy hook nào cho tới khi bạn bỏ nó.";
    public const string NotThePetProgram =
        "Pet đang chạy qua dotnet.exe nên không có lệnh nào để cài. Hãy chạy XiaoheiDesktopPet.exe.";
    public const string UnsafePath =
        "Đường dẫn pet có dấu % hoặc ! nên cmd.exe có thể chạy nhầm chương trình khác. Hãy chuyển pet sang thư mục "
        + "khác.";
    public const string ServerOff =
        "Máy chủ đang tắt: bật nhận trạng thái ở mục Trợ lý AI thì mới thấy huy hiệu.";

    public const string Copied =
        "Đã chép. Hãy gộp đoạn này vào file cấu hình ở trên, rồi bật nhận trạng thái ở mục Trợ lý AI.";
    public const string ClipboardBusy = "Không chép được vì một chương trình khác đang giữ clipboard. Hãy thử lại.";
    public const string NothingToChange = "Không có gì cần đổi.";
    public const string Failed = "Không làm được vì một lỗi không lường trước. Hãy mở lại Cài đặt để xem trạng thái.";

    public const string CanStillCopy = "Bạn vẫn có thể sao chép đoạn cấu hình rồi tự dán.";

    private const string LeftAlone = " File được giữ nguyên.";

    public static ConnectorTexts ClaudeCode { get; } =
        new(Title, NotFound, Reports, HooksDisabled, Problem, Refused, VersionNotes);

    public static string OtherPet(string path) => $"Pet đó: {path}";

    public static string UnknownVersion
        => $"Không đọc được phiên bản Claude Code. Cần {ClaudeCodeConnector.FirstWithArguments} trở lên; "
            + "phím Esc sẽ không được báo.";

    public static string TooOld(Version version)
        => $"Claude Code {version} quá cũ để cài hook: cần {ClaudeCodeConnector.FirstWithArguments} trở lên. "
            + "Hãy cập nhật rồi mở lại Cài đặt.";

    public static string NoInterrupt(Version version)
        => $"Claude Code {version} chưa báo được lúc bạn bấm Esc (cần {ClaudeCodeConnector.FirstWithInterrupt}): "
            + "huy hiệu tự mất sau 3 phút, hoặc 30 phút nếu đang chờ duyệt.";

    public static string ConnectedNow(string? backup)
        => backup == null ? "Đã kết nối, file cấu hình mới được tạo." : $"Đã kết nối. Bản cũ: {backup}";

    public static string Disconnected(string? backup) => $"Đã ngắt kết nối. Bản trước khi ngắt: {backup}";

    private static IEnumerable<string> VersionNotes(ConnectorSnapshot found)
    {
        if (found.Version is not Version version)
        {
            yield return UnknownVersion;
        }
        else if (ClaudeCodeConnector.IsTooOld(version))
        {
            yield return TooOld(version);
        }
        else if (version < ClaudeCodeConnector.FirstWithInterrupt)
        {
            yield return NoInterrupt(version);
        }
    }

    public static string Problem(ConfigOutcome problem) => problem switch
    {
        ConfigOutcome.Invalid => "File cấu hình không phải JSON hợp lệ.",
        ConfigOutcome.UnexpectedShape => "File cấu hình có cấu trúc không như mong đợi.",
        ConfigOutcome.Unsupported =>
            "CLAUDE_CONFIG_DIR không phải đường dẫn đầy đủ nên pet không biết file nào để sửa.",
        _ => "Không đọc được file cấu hình."
    };

    public static string Refused(ConfigOutcome outcome) => outcome switch
    {
        ConfigOutcome.Invalid => "File không phải JSON hợp lệ (không được có chú thích hay dấu phẩy thừa)." + LeftAlone,
        ConfigOutcome.UnexpectedShape => "File có cấu trúc không như mong đợi." + LeftAlone,
        ConfigOutcome.ReadOnly => "File đang để chỉ đọc." + LeftAlone,
        ConfigOutcome.HardLinked => "File còn một tên khác (hard link), ghi đè sẽ làm hai bên lệch nhau." + LeftAlone,
        ConfigOutcome.ChangedMeanwhile => "Chương trình khác vừa sửa file." + LeftAlone + " Hãy thử lại.",
        ConfigOutcome.Unsupported => "Không tự cài được với bản Claude Code hoặc cách chạy pet này." + LeftAlone,
        _ => "Không đọc hoặc ghi được file (bị khoá, thiếu quyền, đĩa đầy hoặc link trỏ vào chỗ trống)." + LeftAlone
    };
}
