using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Settings;

public static class SettingLabels
{
    public const string Settings = "Cài đặt";
    public const string CategoryAppearance = "Ngoại hình";
    public const string CategoryDisplayAndInteraction = "Hiển thị & Tương tác";
    public const string CategorySound = "Âm thanh";
    public const string CategoryPrivacyAndSafety = "Riêng tư & An toàn";
    public const string CategoryAiCompanion = "Trợ lý AI";
    public const string CategoryDataAndSystem = "Dữ liệu & Hệ thống";
    public const string SearchPlaceholder = "Tìm cài đặt...";
    public const string SearchInputName = "Tìm cài đặt";
    public const string SearchClear = "Xóa tìm kiếm";
    public const string SearchNoResults = "Không tìm thấy cài đặt phù hợp";
    public const string PrivacyStatusDotName = "Trạng thái Riêng tư & An toàn";
    public const string CompanionStatusDotName = "Trạng thái Trợ lý AI";
    public const string PrivacyStatusActiveTooltip = "Lá chắn riêng tư hoặc Chế độ an toàn Anti-Cheat đang bật";
    public const string QuickDisableSafeMode = "Tắt chế độ an toàn";
    public const string SafeModeBannerTitle = "Chế độ an toàn Anti-Cheat đang bật";
    public const string SafeModeBannerBody = " — mèo đang ẩn và ngừng đọc bàn phím, chuột.";
    public const string Skin = "Đổi Skin / Màu lông";
    public const string MiniCount = "Số lượng bé nhỏ (3–12)";
    public const string Sound = "Âm thanh";
    public const string TraySound = "Âm thanh gõ phím & hiệu ứng";
    public const string SoundTheme = "Bộ âm gõ phím";
    public const string SoundThemeSubtitle = "Chọn chất âm khi mèo phản ứng theo nhịp gõ.";
    public const string ChannelVolumes = "Âm lượng theo kênh";
    public const string ChannelVolumesSubtitle = "Bấm biểu tượng loa để tắt/mở tiếng nhanh từng kênh.";
    public const string AlertTestTitle = "Kiểm tra âm cảnh báo";
    public const string AlertTestDescription = "Dùng cho chuông Trợ lý AI khi làm xong hoặc chờ duyệt.";
    public const string TypingChannel = "gõ phím";
    public const string EffectsChannel = "hiệu ứng";
    public const string AlertChannel = "cảnh báo";
    public const string TestAlert = "Nghe thử";
    public const string TestAlertName = "Nghe thử âm cảnh báo";
    public const string AlertIsMuted = "Cảnh báo đang tắt tiếng nên không nghe thử được.";
    public const string AlertVolumeIsZero = "Âm lượng cảnh báo đang là 0% nên không nghe thử được.";
    public const string SoftPop = "Soft Pop (Êm tai)";
    public const string Marimba = "Marimba (Nhẹ nhàng)";
    public const string CatChirp = "Cat Chirp (Meow nhẹ)";
    public const string MuteTypingAndEffects = "Tắt tiếng gõ phím & hiệu ứng";
    public const string KeyboardReaction = "Phản ứng khi gõ phím";
    public const string ManualShield = "Che mắt mèo (lá chắn riêng tư)";
    public const string ManualShieldSummary =
        "Tạm ngừng phản ứng, âm gõ phím và đếm phím. Tự động bật khi ở ô mật khẩu hoặc ứng dụng được bảo vệ.";
    public const string PasswordNoteTitle = "Lưu ý nhận diện ô mật khẩu";
    public const string AdvancedAppLists = "Danh sách ứng dụng nâng cao";
    public const string ShieldByHand = "Đang che mắt: bạn đã bật lá chắn";
    public const string ShieldByApp = "Đang che mắt: ứng dụng được bảo vệ";
    public const string ShieldByPassword = "Đang che mắt: ô mật khẩu";
    public const string Privacy = "Riêng tư khi gõ phím";
    public const string ProtectedApps = "Ứng dụng được bảo vệ (che mắt)";
    public const string TerminalApps = "Terminal (gõ ẩn danh)";
    public const string PasswordStyleOnlyApps = "Office và đồ họa (chỉ kiểm tra kiểu mật khẩu của Windows)";
    public const string StageModeTitle = "Chế độ hiển thị";
    public const string DesktopOnly = "Chỉ mèo 2D trên thanh Taskbar";
    public const string DeskOnly = "Chỉ mèo 3D bên bàn phím";
    public const string DualStage = "Cả mèo 2D và mèo 3D";
    public const string DeskRuntimeLink = "https://developer.microsoft.com/microsoft-edge/webview2/";
    public const string DeskRuntimeMissing =
        "Chưa mở được mèo 3D vì máy thiếu Microsoft Edge WebView2 Runtime. Bấm vào đây để tải: " + DeskRuntimeLink;
    public const string DeskPageMissing =
        "Thiếu tệp giao diện của mèo 3D nên chỉ hiện mèo 2D. Hãy tạo tệp bằng lệnh npm run build trong " +
        "thư mục src/DeskStage.Web.";
    public const string DeskKeepsCrashing =
        "Mèo 3D bị lỗi hai lần trong một phút nên đã chuyển về chỉ mèo 2D.";
    public const string Desk = "Mèo 3D bên bàn phím";
    public const string LockDesk = "Khóa mèo 3D (bấm xuyên qua)";
    public const string CloseDesk = "Đóng mèo 3D";
    public const string DeskZoom = "Cỡ mèo 3D";
    public const string DeskLayoutTitle = "Bàn phím của mèo 3D";
    public const string DeskLayout65 = "Bàn phím 65%, có chuột";
    public const string DeskLayout98 = "Bàn phím 98 phím, có chuột";
    public const string DeskLayout108 = "Bàn phím 108 phím, có chuột";
    public const string DeskLayoutMacBook = "MacBook, có bàn di chuột kính";
    public const string DeskNote =
        "Kéo bàn phím hoặc bàn để đặt chỗ, bấm vào mèo để vuốt ve. Khi khóa, mọi cú bấm đi xuyên qua; mở khóa ở " +
        "đây, ở biểu tượng khay hệ thống hoặc bằng " + DeskShortcut.Keys + ".";
    public const string DeskShortcutTaken =
        "Ứng dụng khác đang giữ phím " + DeskShortcut.Keys + " nên phím này chưa dùng được. Hãy khóa và mở khóa " +
        "ở đây hoặc ở biểu tượng khay hệ thống.";
    public const string Wardrobe = "Tủ đồ của mèo 3D";
    public const string OpenWardrobe = "Mở tủ đồ";
    public const string WearNothing = "Không";
    public static readonly IReadOnlyList<(WardrobeSlot Slot, string Name)> WardrobeSlots = new[]
    {
        (WardrobeSlot.Head, "Trên đầu"),
        (WardrobeSlot.Face, "Trên mặt"),
        (WardrobeSlot.Neck, "Ở cổ"),
        (WardrobeSlot.Headset, "Tai nghe")
    };

    public static string WardrobeNote(string catName) => $"Trang phục riêng của {catName}.";

    public static string HowToEarn(WardrobeItem item) => item.EarnedBy switch
    {
        EarnedBy.KnittingHat => $"{item.Name} - Đan len để mở",
        EarnedBy.KnittingScarf => $"{item.Name} - Đan xong mũ rồi đan tiếp để mở",
        EarnedBy.FishingGoldCrown or EarnedBy.FishingDiamondCrown => $"{item.Name} - Câu cá để mở",
        _ => $"{item.Name} - Sắp có"
    };

    // Items earned at the same moment come from the same activity.
    public static string Earned(IReadOnlyList<WardrobeItem> items)
    {
        string names = string.Join(", ", items.Select(item => item.Name));
        bool isCaught = items[0].EarnedBy is EarnedBy.FishingGoldCrown or EarnedBy.FishingDiamondCrown;
        return isCaught
            ? $"Mèo 3D đã câu được: {names}. Mở tủ đồ để đội thử."
            : $"Mèo 3D đã đan xong: {names}. Mở tủ đồ để mặc thử.";
    }

    public const string ActivityMenu = "Hoạt động";
    public const string Fishing = "Câu cá";
    public const string Cafe = "Quán cà phê";
    public const string Wand = "Cần câu mèo";
    public const string Piano = "Đàn piano";
    public const string CloseActivity = "Đóng hoạt động";
    public const string Knitting = "Đan len khi rảnh";
    public const string KnittingNote =
        "Khi bạn nghỉ tay, mèo 3D ngồi đan thay vì ngủ, nên máy tốn CPU hơn. Đan đủ 1 giờ 30 phút được mũ len, thêm " +
        "1 giờ 30 phút được khăn len.";
    public const string Activities = "Tiến trình hoạt động của mèo 3D";
    public const string ActivitiesNote =
        "Gồm thời gian đan len, cá và thức ăn đã câu được, lượt câu, ly đã pha ở quán cà phê và đồ đã mở khóa. " +
        "Không gồm số lần gõ phím.";
    public const string ClearActivities = "Xóa tiến trình hoạt động";
    public const string ClearActivitiesQuestion =
        "Thời gian đan len về 0, cá và thức ăn mất hết, lượt câu về 5, sổ ly của quán cà phê trống lại, đồ đã mở khóa " +
        "bị khóa lại. Không lấy lại được. Xóa?";

    public const string MenuStyle = "Kiểu menu bong bóng";
    public const string NekoGlassCard = "Thẻ kính mờ (Neko Glass Card)";
    public const string RadialCatWheel = "Vòng tròn game (Radial Cat Wheel)";
    public const string ScreenSpan = "Màn hình hiển thị";
    public const string AllScreens = "Tất cả màn hình (Chạy xuyên màn)";
    public const string PrimaryScreen = "Chỉ màn hình chính";
    public const string TaskbarPosition = "Vị trí trên thanh Taskbar";
    public const string InsideTaskbar = "Ngồi ngay trên thanh Taskbar (Taskbar Pet)";
    public const string AboveTaskbar = "Đứng mép trên thanh Taskbar";

    public const string Typing = "Số lần gõ phím";
    public const string GameGuard = "Game Guard (khi mở toàn màn hình)";
    public const string GameGuardSwitch = "Giảm còn 30 FPS và không tự đẩy lên trên khi có ứng dụng toàn màn hình";

    public const string SafeMode = "Chế độ an toàn Anti-Cheat";
    public const string SafeModeSwitch = "Bật: ẩn mèo và ngừng đọc bàn phím, chuột";
    public const string SafeModeCaveat =
        "Chế độ này chỉ làm giảm khả năng xung đột, không bảo đảm tương thích với bất kỳ phần mềm anti-cheat nào.";
    public const string SafeModeNote =
        "Bật trước khi vào game có anti-cheat nghiêm ngặt. Chỉ bạn bật và tắt được, ở đây hoặc từ biểu tượng ở " +
        "khay hệ thống. " + SafeModeCaveat;
    public const string SafeModeHidesPet =
        "Chế độ an toàn Anti-Cheat đang bật nên mèo ở ẩn. Tắt chế độ trong menu của biểu tượng ở khay hệ thống " +
        "để gọi mèo về.";
    public const string SafeModeNotSaved =
        "Không lưu được Chế độ an toàn Anti-Cheat: lần mở sau có thể không còn bật. Hãy kiểm tra trước khi vào game.";

    public const string Companion = "Trợ lý AI";
    public const string CompanionSwitch = "Nhận trạng thái từ trợ lý AI trên máy này";
    public const string CompanionPort = "Cổng";
    public const string CompanionApplyPort = "Áp dụng";
    public const string CompanionPortInvalid = "Cổng phải là số từ 1024 đến 65535. Cổng cũ được giữ nguyên.";
    public const string CompanionNote =
        "Chỉ chương trình trên máy này đọc được khóa trong thư mục dữ liệu mới gửi được trạng thái. " +
        "Trang web và máy khác bị từ chối.";
    public const string CompanionFinishedChime = "Kêu chuông khi trợ lý làm xong hoặc gặp lỗi";
    public const string CompanionChimeNote =
        "Chuông chờ duyệt chỉ kêu với công cụ có báo yêu cầu duyệt (Claude Code có báo). " +
        "Mọi chuông theo âm lượng và tắt tiếng của kênh cảnh báo trong mục Âm thanh.";
    public const string CompanionOff = "Máy chủ đang tắt.";
    public const string CompanionTokenUnavailable =
        "Máy chủ đang tắt vì không đọc hoặc ghi được khóa trong thư mục dữ liệu.";

    private const string ProgressFile = "Tệp tiến độ (số lần gõ phím)";

    public static string CompanionRunning(int port) => $"Máy chủ đang chạy tại 127.0.0.1:{port}.";

    public static string CompanionPortBusy(int port)
        => $"Cổng {port} đang bận nên máy chủ đang tắt. Chọn cổng khác, hoặc đóng chương trình đang dùng cổng này " +
            "rồi bấm Áp dụng.";

    public static string CompanionFailed(int port) => $"Máy chủ đang tắt vì Windows không cho mở cổng {port}.";

    public static string CompanionSessionCount(int count) => $"Số phiên đang theo dõi: {count}";

    public static string MiniCountValue(int count) => $"{count} bé";

    public static string PercentValue(int percent) => $"{percent}%";

    public static string AppCount(int count) => $"{count} ứng dụng";

    public static string MuteChannel(string channel) => $"Tắt tiếng {channel}";

    public static string VolumeOfChannel(string channel) => $"Âm lượng {channel}";

    public static string? ProgressLoadNotice(FileLoadOutcome outcome) => outcome switch
    {
        FileLoadOutcome.RestoredFromBackup => $"{ProgressFile} bị lỗi. Đã khôi phục từ bản sao lưu.",
        FileLoadOutcome.LostWithoutBackup => $"{ProgressFile} bị lỗi, không có bản sao lưu. Đếm lại từ 0.",
        FileLoadOutcome.NewerVersion => $"{ProgressFile} do phiên bản mới hơn tạo ra. Số đếm lần này không được lưu.",
        FileLoadOutcome.Inaccessible => $"Không mở được {ProgressFile.ToLowerInvariant()}. Số đếm lần này không được lưu.",
        _ => null
    };

    public static string? LoadNotice(FileLoadOutcome outcome) => outcome switch
    {
        FileLoadOutcome.RestoredFromBackup => "Tệp cài đặt bị lỗi. Đã khôi phục từ bản sao lưu.",
        FileLoadOutcome.LostWithoutBackup =>
            "Tệp cài đặt bị lỗi và không có bản sao lưu. Đang dùng cài đặt mặc định.",
        FileLoadOutcome.NewerVersion =>
            "Tệp cài đặt do phiên bản mới hơn tạo ra. Thay đổi lần này sẽ không được lưu.",
        FileLoadOutcome.Inaccessible => "Không mở được tệp cài đặt. Thay đổi lần này sẽ không được lưu.",
        _ => null
    };
}
