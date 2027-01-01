# 🐾 Xiaohei Desktop Pet (C# / .NET 10 WPF)

Thú cưng màn hình Windows lấy cảm hứng từ **Mèo Tiểu Hắc & đàn Hắc Hưu**, viết bằng **C# (.NET 10 WPF)**; mèo 2D không cần thư viện ngoài, mèo 3D (tuỳ chọn) dùng WebView2 và three.js — trong suốt click-through trên nền desktop & thanh Taskbar, dễ đọc và dễ tùy chỉnh codebase.

---

## ✨ Tính năng đã có

- **Nền trong suốt click-through & đứng trên Taskbar**: Không chặn thao tác chuột trên Excel, Chrome, VS Code; tự đứng đúng mép Taskbar của từng màn hình, chọn được ngồi trên thanh hay đứng ở mép trên.
- **Kéo và ném**: Kéo pet rồi thả khi đang di chuyển thì pet bay tiếp theo hướng kéo.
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
- **Mèo 3D bên bàn phím (tuỳ chọn)**: Chọn *Chỉ mèo 2D*, *Chỉ mèo 3D* hoặc *Cả hai* trong Cài đặt hay ở khay hệ thống. Mèo 3D mặc cùng skin với mèo 2D, gõ theo bạn trên bàn phím 65%, 98 phím, 108 phím hoặc MacBook, và có tủ đồ riêng cho từng mèo. Kéo bàn phím để dời chỗ, bấm vào mèo để vuốt ve, `Ctrl+Alt+Shift+K` để khóa cho cú bấm đi xuyên qua. Bật "Đan len khi rảnh" trong Cài đặt thì mèo 3D ngồi đan lúc bạn nghỉ tay và được mũ len, khăn len. Mục "Hoạt động" trong menu chuột phải và khay hệ thống mở "Câu cá": cứ 500 lần nhấn phím hoặc bấm chuột được một lượt câu, cá câu được thả vào bể cá 3D. "Quán cà phê" trong cùng mục để mèo pha đồ uống, bạn gõ phím thì pha nhanh hơn và tự vẽ bọt lên ly. "Cần câu mèo" treo một cần câu lông vũ vào con trỏ để mèo rình, vồ và đuổi theo khắp màn hình; con trỏ và cú bấm của bạn vẫn như thường. "Đàn piano" có 18 bài cổ điển và ba cách chơi: gõ ở app nào cũng ra nhạc, tự đánh bằng bàn phím, hoặc nghe mèo đàn. Vì "Câu cá" tính lượt theo số lần bấm nên số lần bấm nút chuột được đếm cả khi mèo 3D đang tắt; pet chỉ giữ con số, và không đếm khi Lá chắn riêng tư đang bật.
- **Riêng tư khi gõ**: Pet không hiện chữ bạn gõ và chỉ lưu số lần gõ; riêng mèo 3D nhấn đúng phím tương ứng khi gõ bình thường. Pet che mắt và ngừng phản ứng ở ô mật khẩu (nhận diện trong khả năng có thể, không bảo đảm) và ứng dụng được bảo vệ, gõ ẩn danh trong terminal (mọi phím trông như nhau).
- **Khi chơi game**: *Game Guard* giảm còn 30 FPS khi có ứng dụng toàn màn hình. *Chế độ an toàn Anti-Cheat* do bạn tự bật sẽ ẩn mèo và ngừng đọc bàn phím, chuột; không bảo đảm tương thích với phần mềm anti-cheat nào.
- **Theo dõi trợ lý AI**: Huy hiệu trạng thái cho Claude Code và Antigravity, xem mục bên dưới.
- **System Tray Icon**: Chuột phải biểu tượng mèo ở khay hệ thống (góc dưới phải Windows) để ẩn/hiện, gọi về, biến trò, đổi skin, đổi chế độ hiển thị, bật lá chắn riêng tư hoặc Chế độ an toàn, tắt tiếng, mở Studio, mở Cài đặt hoặc thoát.

---

## 🚀 Cách chạy & đóng gói trên Windows

### 1. Chạy trực tiếp để code & debug
Cài [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (hoặc mở trong Visual Studio 2026 / VS Code / Rider):

```powershell
cd XiaoheiDesktopPet
dotnet run --project src/XiaoheiDesktopPet
```

Mèo 3D (chế độ hiển thị "Chỉ mèo 3D" hoặc "Cả mèo 2D và mèo 3D") cần build trang của nó bằng Node.js trước, và máy chạy cần Microsoft Edge WebView2 Runtime:

```powershell
cd src/DeskStage.Web
npm ci
npm run build
```

### 2. Đóng gói thành thư mục chạy ngay (portable, Windows x64)

Máy đóng gói cần .NET 10 SDK và Node.js. Chạy lần lượt ở thư mục gốc của repo, đúng thứ tự này (trang của mèo 3D phải build trước khi publish):

```powershell
npm --prefix src/DeskStage.Web ci
```

```powershell
npm --prefix src/DeskStage.Web run build
```

```powershell
dotnet publish src/XiaoheiPetStudio/XiaoheiPetStudio.csproj -c Release -r win-x64 --self-contained true -o bin/Portable/XiaoheiDesktopPet
```

```powershell
dotnet publish src/XiaoheiDesktopPet/XiaoheiDesktopPet.csproj -c Release -r win-x64 --self-contained true -o bin/Portable/XiaoheiDesktopPet
```

Cả thư mục `bin/Portable/XiaoheiDesktopPet` là bản portable: chép nguyên thư mục sang máy khác rồi chạy `XiaoheiDesktopPet.exe`. XiaoheiPetStudio nằm cùng thư mục nên mở được từ menu của pet.

- **Máy kia cần gì:** Windows 64-bit, không cần cài .NET hay Node.js. Riêng mèo 3D cần thêm [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/); thiếu nó thì pet báo và chỉ hiện mèo 2D.
- **Dữ liệu:** cài đặt và tiến độ nằm trong thư mục con `Data`, nên chuyển cả thư mục thì giữ nguyên. Nếu pet không ghi được vào thư mục của nó, dữ liệu nằm ở `%LocalAppData%\XiaoheiDesktopPet`.
- **Không chia sẻ khi có hình nhân vật:** thư mục đóng gói trên máy có Character Pack (PNG trong `Assets/Characters`) chứa luôn các hình đó, chỉ để dùng cho mình.
- **Trước khi đưa cho người khác:** nếu đã chạy pet từ thư mục đó, xoá thư mục `Data` (cài đặt, tiến độ và token của bạn).

---

## Theo dõi trợ lý AI (Claude Code, Antigravity)

Pet có thể hiện huy hiệu trạng thái cho các phiên Claude Code và Antigravity dùng file cấu hình đã kết nối, tối đa bốn huy hiệu cùng lúc: đang nghĩ, đang viết mã, chờ duyệt (chỉ Claude Code), xong, lỗi.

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

### Antigravity

Mục **Antigravity** trong Cài đặt dùng cùng các nút và cùng quy tắc giữ file như trên. File được sửa là `%USERPROFILE%\.gemini\config\hooks.json`; theo [tài liệu hook của Antigravity](https://antigravity.google/docs/hooks/), ứng dụng Antigravity, Antigravity IDE và lệnh `agy` cùng đọc file này. Pet thêm một nhóm riêng tên `xiaohei-desktop-pet`, hoặc `xiaohei-desktop-pet-2` nếu tên đó đã có người dùng.

- **Báo được:** đang nghĩ, đang viết mã, xong, lỗi. Huy hiệu tự mất khi Antigravity đưa ra một lý do dừng pet chưa biết mà không kèm lỗi.
- **Không báo được lúc bạn huỷ lượt:** khi bạn bấm Esc, Antigravity (đã thử với `agy` 1.6.4) không chạy hook nào, nên huy hiệu còn đó tới khi hết hạn. Vì vậy huy hiệu của Antigravity tự mất sau **1 phút** không có tin mới; lượt nào suy nghĩ hay chạy lệnh lâu hơn thế thì huy hiệu tạm mất rồi hiện lại khi có việc mới, và vẫn báo xong như thường.
- **Không báo được lúc chờ duyệt:** Antigravity không có sự kiện nào cho việc đó, nên không có huy hiệu chờ duyệt và không có chuông. Trong lúc chờ, huy hiệu vẫn ghi đang nghĩ hoặc đang viết mã rồi tự mất sau 1 phút.
- **Hook chỉ nằm ở `PreInvocation`, `PostToolUse` và `Stop`.** Không có gì ở `PreToolUse`, nơi câu trả lời của hook quyết định việc cho chạy công cụ. Với ba sự kiện kia pet trả về đúng một đối tượng rỗng `{}`: không duyệt, không từ chối, không chèn gì vào cuộc trò chuyện. `Stop` cho phép hook yêu cầu chạy tiếp; pet không bao giờ yêu cầu.
- **Lệnh nền còn chạy:** khi lượt dừng mà lệnh nền chưa xong, Antigravity coi là chưa xong, nên huy hiệu vẫn ghi đang viết mã và mèo còn gõ theo. Nếu lệnh đó chạy mãi (ví dụ máy chủ phát triển), lượt đó và các lượt sau trong cuộc trò chuyện đều không có chuông xong khi lệnh còn chạy; huy hiệu tự mất sau 1 phút.
- **Dữ liệu:** pet chỉ chuyển tiếp nguồn, mã phiên, tên sự kiện và tên thư mục đầu tiên của workspace (không có workspace thì tên thư mục đang làm việc). Câu bạn gõ, lệnh, kết quả công cụ và nội dung lỗi bị bỏ ngay.
- **Đường dẫn của pet:** Antigravity chạy hook qua `cmd.exe`. Đường dẫn có khoảng trắng hoặc ký tự đặc biệt cần `agy` 1.5.8 trở lên (ứng dụng và IDE chưa rõ), nên tốt nhất đặt pet ở thư mục không có chúng. Đường dẫn có dấu `%` hoặc `!` thì pet không cài.

---

### Trợ lý AI điều khiển pet (MCP)

Khi mục **Trợ lý AI** đang bật, cùng máy chủ đó có thêm địa chỉ MCP (Streamable HTTP) `http://127.0.0.1:<cổng>/mcp`, cổng mặc định `27420`. MCP là cách một công cụ AI gọi thêm chức năng từ chương trình khác; ở đây chỉ có hai chức năng bên dưới.

Trong Cài đặt, mỗi công cụ (Claude Code, Antigravity) có hai phần độc lập: **hook** (pet thấy trợ lý đang làm gì) và **MCP** (trợ lý làm mèo vui, để lại ghi chú). Thêm hay gỡ phần này không đụng tới phần kia.

- **Thêm MCP** ghi một mục tên `xiaohei-desktop-pet` vào `mcpServers` và bật máy chủ. Claude Code: `%USERPROFILE%\.claude.json` (hoặc `.claude.json` trong `CLAUDE_CONFIG_DIR`). Antigravity: `%USERPROFILE%\.gemini\config\mcp_config.json`.
- **Sao chép mục MCP** để tự dán; pet xin Windows không lưu đoạn chép vào lịch sử hay đồng bộ clipboard (chương trình khác vẫn có thể đọc clipboard).
- **Cập nhật MCP** hiện ra khi bạn đổi cổng, hoặc khi mục đang giữ token khác; chỉ địa chỉ và token được thay.
- **Gỡ MCP** bỏ đúng mục của pet. Một mục trùng tên mà không phải của pet thì pet không sửa và không gỡ.

**Token nằm ở dạng chữ thường** trong file cấu hình đó và trong các bản cũ `.claude.json.<ngày>-<giờ>.bak` / `mcp_config.json.<ngày>-<giờ>.bak` cạnh nó. Token cho phép gửi trạng thái và ghi chú lên pet, nên đừng chia sẻ hay đưa các file này lên git. Claude Code còn tự giữ bản sao của `.claude.json` trong `%USERPROFILE%\.claude\backups`; bản được lưu lúc đang có mục MCP cũng chứa token. Bản cũ của `.claude.json` còn chứa thông tin tài khoản và trạng thái các dự án của Claude Code; pet không tự xoá bản nào, hãy xoá khi không cần. Muốn token cũ hết hiệu lực thì xoá file `companion-token` trong thư mục dữ liệu rồi mở lại pet.

Claude Code cũng ghi vào `.claude.json` khi đang chạy. Pet kiểm tra lại ngay trước và sau khi ghi và bỏ cuộc nếu file vừa đổi, nhưng khoảng hở rất nhỏ vẫn còn; chắc nhất là đóng Claude Code rồi mới bấm.

Trợ lý làm được hai việc:

- **`set_mood`**: mèo vui (`happy`), thả tim (`love`), ăn mừng (`celebrate`), buồn (`sad`, rơi nước mắt), giận (`angry`, dấu #), ngạc nhiên (`surprised`, dấu chấm than) hoặc buồn ngủ (`sleepy`, chữ z) trong 6 giây. Chỉ ba cảm xúc vui đổi nét mặt; tất cả đều thêm hiệu ứng, không làm mèo nhảy, không đánh thức mèo đang ngủ và không ngắt tư thế gõ phím. Đang che mắt (Privacy Shield) thì vẫn che.
- **`show_note`**: hiện một ghi chú ngắn hoặc báo một cột mốc (`kind: milestone`) cạnh mèo trong 10 giây. Thẻ luôn có tiêu đề **Trợ lý AI nhắn** hoặc **Trợ lý AI báo cột mốc**, chỉ là chữ thuần, tối đa 140 ký tự, cái mới thay cái cũ. Emoji hiện đơn sắc.

Mỗi loại nhận tối đa một lần trong 2 giây. Trợ lý chỉ nhận lại một câu: đã hiện, pet đang ẩn, gửi quá sớm, pet đang bận, hoặc pet đang đóng. Khi pet đang ẩn (bạn ẩn đi, Chế độ an toàn Anti-Cheat, hoặc Game Guard thấy chỗ của mèo bị che) thì không có gì hiện ra, kể cả về sau.

Trợ lý không đọc được gì qua MCP: không số lần gõ phím, không ứng dụng đang mở, không phiên khác, không cài đặt, không đường dẫn. Công cụ không phát âm thanh, không đổi cài đặt, và ghi chú không được lưu ra đĩa.

---

## 🛠️ Cấu trúc dự án (để bạn dễ chỉnh sửa)

| Thư mục | Vai trò |
| --- | --- |
| `src/XiaoheiDesktopPet` | App pet: mèo 2D, menu, cài đặt, khay hệ thống, theo dõi trợ lý AI. |
| `src/XiaoheiDesktopPet.DeskStage` | Cửa sổ (C#) chứa mèo 3D. |
| `src/DeskStage.Web` | Trang web (TypeScript) vẽ mèo 3D. |
| `src/XiaoheiDesktopPet.Contracts` | Định dạng Character Pack, dùng chung giữa pet và Studio. |
| `src/XiaoheiPetStudio`, `.Core`, `.Host` | Studio tạo nhân vật: giao diện, phần xử lý, CLI/MCP. |
| `tests` | Test của pet và của Studio. |
| `Assets/Characters` | Character Pack của các nhân vật. |

Trong `src/XiaoheiDesktopPet`, code chia theo tính năng, namespace trùng tên thư mục:

| Thư mục | Vai trò |
| --- | --- |
| `Runtime` | Khởi động, cửa sổ chính, menu bong bóng, Game Guard và phần điều phối các cửa sổ. |
| `World` | Mèo 2D và đàn bé nhỏ: vật lý, tư thế, vẽ. |
| `Characters` | Nạp Character Pack và skin, mở Studio. |
| `Companion` | Huy hiệu, ghi chú và cảm xúc theo phiên trợ lý AI; server nhận hook và MCP. |
| `Connectors` | Cài và gỡ kết nối với Claude Code, Antigravity. |
| `Input` | Bàn phím, chuột, Privacy Shield. |
| `Desk` | Phần của pet nói chuyện với cửa sổ mèo 3D. |
| `Audio`, `Tray` | Âm thanh; biểu tượng và menu ở khay hệ thống. |
| `Settings` | Cài đặt, tiến độ và tủ đồ được lưu lại. |
| `SettingsUi` | Cửa sổ Cài đặt và mọi trang của nó. |
| `Theme`, `Platform` | Giao diện Fluent và icon; phần dùng chung với Windows, file, đồng hồ. |

Các file chính:

| File | Vai trò |
| --- | --- |
| `Characters/PetSkin.cs` | Danh sách 7 skin màu lông. Thêm skin mới chỉ cần thêm 1 object vào `BuiltInSkins`. |
| `World/PetEntity.cs` | Trạng thái, tọa độ, lò xo co giãn (squash & stretch), hit-test từng pet. |
| `World/PetWorld.cs` | Cả đàn mèo và sân khấu ở 60fps, AI đi dạo/ngủ/ló đầu; cửa vào duy nhất của bốn phần dưới đây. |
| `World/PetPhysics.cs` | Trọng lực, nảy, va chạm giữa các bé, đổ tháp, đổ pin bowling. |
| `World/PointerInteraction.cs` | Kéo thả, súng cao su và đường bay dự đoán. |
| `World/PetFormations.cs` | Đội hình (xếp tháp, diễu hành, quỹ đạo…), gọi về, điểm bowling. |
| `World/ParticleField.cs` | Hạt hiệu ứng và chữ bay. |
| `World/PetRenderer.cs` | Vẽ vector HiDPI sắc nét mèo chính, đàn bé nhỏ, dây ná cao su, hiệu ứng hạt. |
| `Runtime/PetStageCanvas.cs` | Canvas WPF với `HitTestCore` thông minh giúp vùng trống click xuyên qua 100%. |
| `Runtime/BubbleMenuPanel.cs` | Menu bong bóng: mở, đóng, đặt cạnh mèo. |
| `Runtime/BubbleCard.cs`, `Runtime/BubbleWheel.cs` | Hai kiểu menu: thẻ kính và vòng tròn. |
| `Runtime/BubbleMenuActions.cs` | Việc mà các nút của cả hai kiểu làm. |
| `Runtime/BubbleMenuParts.cs` | Màu và nút dùng chung của hai kiểu. |
| `Input/GlobalKeyboardHook.cs` | Hook bàn phím `WH_KEYBOARD_LL` để pet nhảy theo nhịp gõ phím (không lưu phím). |
| `Audio/SoundSynthesizer.cs` | Chọn âm thanh và kênh (gõ phím, hiệu ứng, cảnh báo); `SoundWaves.cs` tự tổng hợp mẫu âm trong bộ nhớ, `AudioPlayer.cs` trộn và phát qua `waveOut`. |
| `Tray/TrayIconService.cs` | Biểu tượng & menu chuột phải ở Windows System Tray. |
| `Connectors/ToolConnector.cs` | Phần chung của việc cài và gỡ hook; `ClaudeCodeConnector.cs` và `AntigravityConnector.cs` lo từng công cụ, `McpConnector.cs` lo mục MCP, `ConfigFile.cs` lo bản sao và ghi an toàn, `JsonText.cs` sửa JSON tại chỗ. |
| `Characters/SkinLoader.cs` | Tự nạp thêm skin từ file `custom_skins.json` đặt cạnh `.exe` nếu có. |

---

## Hình vẽ của nhân vật

Repo không kèm hình vẽ nhân vật. Khi thiếu hình, app tự vẽ mèo bằng nét vector. Muốn dùng hình của bạn, đặt Character Pack (các file PNG, `rig.json`, `anim.json`) vào `Assets/Characters/<id>/`; git bỏ qua PNG trong thư mục này. Bản đóng gói từ máy có hình sẽ kèm theo hình đó, nên không dùng để chia sẻ.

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
