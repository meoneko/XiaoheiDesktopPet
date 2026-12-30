using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.SettingsUi;

public static class McpLabels
{
    public const string Heading = "Cho trợ lý làm vui mèo (MCP)";
    public const string Intro =
        "Mỗi công cụ dưới đây có hai phần, bật và gỡ riêng. Hook: pet thấy trợ lý đang làm gì. MCP: trợ lý được "
        + "làm mèo vui và để lại ghi chú, không đọc được gì của bạn. Mục MCP nằm trong file cấu hình của công cụ, "
        + "bản cũ của file nằm ngay cạnh. Hãy gỡ mục này trước khi xoá pet.";
    public const string TokenWarning =
        "Mục này chứa token của pet dưới dạng chữ thường: đừng chia sẻ hay đưa lên git.";

    public const string Connect = "Thêm MCP";
    public const string Update = "Cập nhật MCP";
    public const string Disconnect = "Gỡ MCP";
    public const string Copy = "Sao chép mục MCP";
    public const string FileName = "File chứa mục MCP";

    public const string Connected = "Đã thêm.";
    public const string NotConnected = "Chưa thêm.";
    public const string OutOfDate = "Cần cập nhật: mục trong file không còn khớp với pet này.";
    public const string NameTaken =
        "File đã có một mục tên " + McpConnector.EntryName + " không phải do pet tạo. Pet không sửa hay gỡ nó.";
    public const string OldPort = "Mục đang trỏ tới cổng cũ. Cập nhật chỉ đổi địa chỉ.";
    public const string OtherToken =
        "Mục đang giữ token khác: pet đã được cài lại, đổi thư mục dữ liệu, hoặc đó là mục của một pet khác. "
        + "Cập nhật sẽ dùng token và cổng của pet này.";

    public const string ClaudeCodeReports =
        "Claude Code gọi được set_mood và show_note. Phiên đang mở chưa thấy thì hãy mở phiên mới.";
    public const string AntigravityReports =
        "Antigravity gọi được set_mood và show_note. Ứng dụng, IDE và agy cùng đọc file này; chưa thấy thì hãy "
        + "làm mới máy chủ MCP hoặc mở lại công cụ.";
    public const string Disabled =
        "Mục này đang đặt \"disabled\": true nên Antigravity không dùng tới khi bạn bật lại.";

    public const string ServerOff =
        "Máy chủ đang tắt: bật nhận trạng thái ở mục Trợ lý AI thì trợ lý mới gọi được.";
    public const string Copied =
        "Đã chép, kèm token, và đã xin Windows không lưu vào lịch sử hay đồng bộ clipboard. Hãy gộp vào file ở "
        + "trên rồi bật nhận trạng thái ở mục Trợ lý AI.";

    private const string UnknownFolder = "Không xác định được thư mục người dùng nên pet không biết file nào để sửa.";
    private const string LeftAlone = " File được giữ nguyên.";

    public static ConnectorTexts ClaudeCode { get; } =
        For(ConnectorLabels.Title, ConnectorLabels.NotFound, ClaudeCodeReports, ConnectorLabels.Problem);

    public static ConnectorTexts Antigravity { get; } = For(
        AntigravityLabels.Title,
        AntigravityLabels.NotFound,
        AntigravityReports,
        problem => problem == ConfigOutcome.Unsupported ? UnknownFolder : ConnectorLabels.Problem(problem));

    public static string ConnectedNow(string? backup)
        => backup == null ? "Đã ghi mục MCP vào file cấu hình mới." : $"Đã ghi mục MCP. Bản cũ (file riêng tư): {backup}";

    public static string Disconnected(string? backup) => $"Đã gỡ. Bản trước khi gỡ (còn chứa token): {backup}";

    public static string Refused(ConfigOutcome outcome) => outcome switch
    {
        ConfigOutcome.NameTaken => NameTaken + LeftAlone,
        ConfigOutcome.Unavailable => "Không đọc hoặc ghi được file cấu hình hoặc token của pet." + LeftAlone,
        ConfigOutcome.Unsupported => "Không xác định được file cấu hình để sửa." + LeftAlone,
        _ => ConnectorLabels.Refused(outcome)
    };

    private static ConnectorTexts For(
        string title, string notFound, string reports, Func<ConfigOutcome, string> problem)
        => new(title, notFound, reports, Disabled, problem, Refused, Notes)
        {
            Heading = Heading,
            Connected = Connected,
            NotConnected = NotConnected,
            ConnectText = Connect,
            UpdateText = Update,
            DisconnectText = Disconnect,
            CopyText = Copy,
            FileLabel = FileName,
            CopyOnlyWhenUnreadable = true,
            Warning = TokenWarning,
            ServerOff = ServerOff,
            Copied = Copied,
            ConnectedNow = ConnectedNow,
            DisconnectedNow = Disconnected,
            ClosingNotes = Array.Empty<string>()
        };

    private static IEnumerable<string> Notes(ConnectorSnapshot found)
    {
        if (found.State == ConnectorState.OutOfDate)
        {
            yield return found.HasOtherToken ? OtherToken : OldPort;
        }
        else if (found.State == ConnectorState.Unreadable)
        {
            yield return ConnectorLabels.CanStillCopy;
        }
    }
}
