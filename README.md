# 🐾 Xiaohei Desktop Pet (C# / .NET 10 WPF)

Thú cưng màn hình Windows lấy cảm hứng từ **Mèo Tiểu Hắc & đàn Hắc Hưu**, viết hoàn toàn bằng **C# (.NET 10 WPF)** — không cần thư viện ngoài, trong suốt click-through trên nền desktop & thanh Taskbar, dễ đọc và dễ tùy chỉnh codebase.

---

## ✨ Tính năng đã có

- **Nền trong suốt click-through & đứng trên Taskbar**: Không chặn thao tác chuột trên Excel, Chrome, VS Code; tự động căn theo `SystemParameters.WorkArea.Bottom`.
- **Xếp tháp trên đầu (Tower Stack)**: Các bé tròn xếp chồng rung lắc vật lý ngay trên đầu mèo chính (có thể bắn đổ tháp!).
- **Súng cao su (`Shift + Kéo`)**: Kéo ngược pet bất kỳ để hiện ná cao su, dây thun co giãn và đường ngắm parabol; thả ra để bắn bay bật tường & va chạm!
- **Bowling mini**: Xếp đội hình pin bowling trên taskbar, kéo thả mèo chính để bắn đổ toàn bộ và ăn **STRIKE!**.
- **Menu bong bóng pastel nổi (Chuột phải vào pet)**:
  - 🏹 **Súng cao su** `[Shift+Kéo]`
  - ✨ **Biến trò ›** (Xếp tháp, Bowling, Hợp thể khổng lồ, Ló đầu trốn tìm, Ngủ trưa)
  - 🐾 **Đội hình ›** (Diễu hành, Quỹ đạo, Tự do, chỉnh số lượng **3–12 bé**)
  - 📣 **Gọi về** `[Đúp chuột]`
  - 🎨 **Đổi skin ›** (7 skin dựng sẵn: *Tiểu Hắc, Mochi Trắng, Mèo Cam Mướp, Tam Thể, Xám Anh, Sakura, Matcha*)
- **Tương tác chuột & bàn phím + âm thanh nhẹ**:
  - Mắt pet tự liếc theo con trỏ chuột toàn màn hình.
  - Phản ứng nảy nhẹ + bọt phím + âm thanh tổng hợp nhẹ nhàng (*Soft Pop / Marimba / Cat Chirp*) khi bạn gõ phím ở bất kỳ ứng dụng nào. Trong Cài đặt, gõ phím, hiệu ứng và cảnh báo có âm lượng và nút tắt tiếng riêng.
- **System Tray Icon**: Chuột phải biểu tượng mèo ở khay hệ thống (góc dưới phải Windows) để bật/tắt tiếng, đổi skin, chỉnh số lượng pet, ẩn/hiện hoặc thoát.

---

## 🚀 Cách chạy & đóng gói `.exe` trên Windows

### 1. Chạy trực tiếp để code & debug
Cài [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (hoặc mở trong Visual Studio 2026 / VS Code / Rider):

```powershell
cd XiaoheiDesktopPet
dotnet run
```

### 2. Đóng gói thành 1 file `.exe` duy nhất (chạy máy Windows nào cũng được)

```powershell
dotnet publish XiaoheiDesktopPet.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

File `.exe` sẽ nằm tại:
`bin/Release/net10.0-windows/win-x64/publish/XiaoheiDesktopPet.exe`

Để mở được XiaoheiPetStudio từ menu của pet, đóng gói thêm Studio vào cùng thư mục đó:

```powershell
dotnet publish XiaoheiPetStudio/XiaoheiPetStudio.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o bin/Release/net10.0-windows/win-x64/publish
```

---

## Theo dõi trợ lý AI (Claude Code)

Pet có thể hiện huy hiệu trạng thái cho các phiên Claude Code dùng file cấu hình này, tối đa bốn huy hiệu cùng lúc: đang nghĩ, đang viết mã, chờ duyệt, xong, lỗi.

### Kết nối

1. Mở **Cài đặt** của pet, tới mục **Claude Code**. Ở đó ghi sẵn file sẽ được sửa: `%USERPROFILE%\.claude\settings.json`, hoặc `settings.json` trong thư mục `CLAUDE_CONFIG_DIR` nếu biến này được đặt.
2. Bấm **Kết nối**. Pet thêm hook của mình vào file đó và bật việc nhận trạng thái ở mục **Trợ lý AI**. Phiên đang mở thường tự nhận thay đổi; nếu chưa thấy huy hiệu, mở phiên mới.

Muốn tự dán thì bấm **Sao chép đoạn cấu hình**, gộp đoạn đó vào file, rồi tự bật **Nhận trạng thái từ trợ lý AI trên máy này** ở mục **Trợ lý AI**.

Cần Claude Code **2.1.139** trở lên. Phím Esc (ngắt giữa chừng) chỉ được báo từ **2.1.335**; với bản cũ hơn, huy hiệu tự mất sau 3 phút, hoặc 30 phút nếu đang chờ duyệt. Pet đọc phiên bản từ bản cài tìm thấy trong `PATH` mà không chạy nó; bản đi kèm ứng dụng desktop hay tiện ích của IDE không được xét.

### Những gì được gửi

Claude Code khởi động chính file `XiaoheiDesktopPet.exe` với tham số `--hook --source claude-code`. Tiến trình đó chỉ chuyển tiếp bốn thứ tới pet qua `127.0.0.1`: nguồn, mã phiên, tên sự kiện và tên thư mục dự án. Câu hỏi, câu trả lời, lệnh và nội dung file bị bỏ ngay, không gửi đi đâu và không ghi ra đĩa. Hook không bao giờ duyệt hay từ chối thay bạn. Lệnh được cài không chứa token.

### File cấu hình của bạn

- Trước mỗi lần đổi, bản cũ được giữ ngay cạnh file dưới tên `settings.json.<ngày>-<giờ>.bak`. Pet không tự xoá các bản này; chúng có thể chứa khoá API giống như file gốc, hãy xoá khi không cần nữa.
- Chỉ các mục của pet được thêm hoặc bớt, phần còn lại giữ nguyên từng byte. Một mục rỗng như `"Stop": []` hay `"hooks": {}` được nhận lại nhờ bản sao, nên nếu đã xoá các bản sao thì ngắt kết nối có thể bỏ luôn mục rỗng đó.
- File không phải JSON hợp lệ, có cấu trúc lạ, đang để chỉ đọc hoặc vừa bị chương trình khác sửa thì được giữ nguyên, và Cài đặt nói rõ lý do.

### Ngắt kết nối

Bấm **Ngắt kết nối** trước khi xoá hoặc chuyển thư mục chứa pet, nếu không Claude Code sẽ báo lỗi hook ở mỗi sự kiện. Nếu đã chuyển thư mục rồi, mở Cài đặt của pet ở chỗ mới và bấm **Sửa đường dẫn**.

---

## 🛠️ Cấu trúc dự án (để bạn dễ chỉnh sửa)

| Thư mục / File | Vai trò |
| --- | --- |
| `Models/PetSkin.cs` | Danh sách 7 skin màu lông. Thêm skin mới chỉ cần thêm 1 object vào `BuiltInSkins`. |
| `Models/PetEntity.cs` | Trạng thái, tọa độ, lò xo co giãn (squash & stretch), hit-test từng pet. |
| `Engine/PetWorld.cs` | Vật lý 60fps: trọng lực, súng cao su, va chạm bowling, lò xo xếp tháp, AI đi dạo/ngủ/ló đầu. |
| `Engine/PetRenderer.cs` | Vẽ vector HiDPI sắc nét mèo chính, đàn bé nhỏ, dây ná cao su, hiệu ứng hạt. |
| `Controls/PetStageCanvas.cs` | Canvas WPF với `HitTestCore` thông minh giúp vùng trống click xuyên qua 100%. |
| `UI/BubbleMenuPanel.cs` | Menu bong bóng pastel nổi giống ảnh mẫu. |
| `Services/GlobalKeyboardHook.cs` | Hook bàn phím `WH_KEYBOARD_LL` để pet nhảy theo nhịp gõ phím (không lưu phím). |
| `Services/SoundSynthesizer.cs` | Chọn âm thanh và kênh (gõ phím, hiệu ứng, cảnh báo); `SoundWaves.cs` tự tổng hợp mẫu âm trong bộ nhớ, `AudioPlayer.cs` trộn và phát qua `waveOut`. |
| `Services/TrayIconService.cs` | Biểu tượng & menu chuột phải ở Windows System Tray. |
| `Services/ClaudeCodeConnector.cs` | Cài và gỡ hook trong cấu hình Claude Code; `ConfigFile.cs` lo bản sao và ghi an toàn, `JsonText.cs` sửa JSON tại chỗ. |
| `Services/SkinLoader.cs` | Tự nạp thêm skin từ file `custom_skins.json` đặt cạnh `.exe` nếu có. |

---

## 🎨 Tự thêm Skin nhanh không cần sửa code

Tạo file `custom_skins.json` đặt cùng thư mục với `XiaoheiDesktopPet.exe`:

```json
[
  {
    "id": "sky_blue",
    "name": "Mèo Mây Xanh",
    "bodyColor": "#7EC8E3",
    "bodyHighlightColor": "#B5E5F7",
    "outlineColor": "#2A5B72",
    "innerEarColor": "#FFE0EC",
    "eyeScleraColor": "#FFFFFF",
    "pupilColor": "#17313E",
    "blushColor": "#FF9EB5",
    "miniBlobColor": "#73C0DC",
    "miniBlobHighlightColor": "#ADE0F2"
  }
]
```
