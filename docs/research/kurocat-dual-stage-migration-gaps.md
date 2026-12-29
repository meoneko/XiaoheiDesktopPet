# Gap của spec KuroCat Dual-Stage

> Cập nhật 2026-12-24: spec và ADR-0007 đến 0010 đã được sửa theo báo cáo này. Nội dung bên dưới mô tả bản spec trước khi sửa.

Ngày: 2026-12-24. Spec được soát: [kurocat-dual-stage-migration.md](../specs/kurocat-dual-stage-migration.md) bản 17:04, cùng ADR-0007 đến ADR-0010.

Nguồn đối chiếu:

- Code của repo này tại `968f1a5`.
- KuroCat tại commit [`b83b31b`](https://github.com/qianyiai/KuroCat/tree/b83b31b5febfc896e3abeb7834d82e9778f7d6a6) (v5.2.7). Chỉ đọc tĩnh, không build. Đường dẫn `src/…` và `src-tauri/…` bên dưới thuộc repo KuroCat.
- Tài liệu chính thức của Microsoft, MCP và từng AI agent.

Nhãn: **[SL]** là suy luận từ nguồn, chưa chạy thử. **[Thử]** là đã chạy trên máy Windows 10 19045, tài khoản thường. Các mục còn lại lấy trực tiếp từ nguồn được dẫn.

## Kết luận

Hướng kiến trúc chính vẫn hợp lý: hai cửa sổ riêng, C# giữ dữ liệu, WebView2 chỉ nạp khi cần. Nhưng spec **chưa sẵn sàng để chia ticket**. Có 7 điểm chặn. Điểm A7 đã có lời giải trên Windows 10 sau bản thử, nhưng vẫn cần ghi vào ADR-0007.

## A. Phải sửa trước khi chia ticket

### A1. "MIT phủ mọi asset" là sai

Ảnh hưởng: Further Notes (Licensing), story 10, 18.

| Tài sản | Tình trạng | Đề xuất |
|---|---|---|
| BigFish | KuroCat ghi MIT, nhưng repo nguồn `dsh-pet` ghi hình tượng nhân vật là CC BY-NC-SA 4.0, cấm thương mại ([README:340](https://github.com/PC2005-cloud/dsh-pet/blob/41adc398/README.md)). Các nguồn mâu thuẫn nhau. | Bỏ, hoặc xin phép |
| Mẫu tiếng piano | CC BY 3.0, Alexander Holm (`src/assets/audio/piano/ATTRIBUTION.txt`) | Ghi công riêng |
| Bản Chopin Op.9/2 và Liebestraum | CC BY 4.0 (`src/piano/pianoMasterpiecesLyricalScores.ts:11-18`) | Ghi công riêng |
| 5 bài hiện đại, gồm River Flows in You và Merry Christmas Mr. Lawrence | Không thấy ghi giấy phép (`src/piano/pianoPieceMeta.ts:216-259`) | Loại hai pack `featured` và `time-machine` |
| Tiếng gõ phím, tiếng mèo | Không tìm thấy nguồn gốc | Hỏi tác giả, hoặc thay bằng âm tự tổng hợp |

Cần thêm: một file `THIRD_PARTY_NOTICES` và một bảng kiểm kê asset.

### A2. BigFish không có bản 3D

Story 10 yêu cầu BigFish hiển thị 3D. Mã nguồn KuroCat ghi rõ "DaFeiYu is 2D-only" (`src/main.ts:9054`). Đưa nó vào nghĩa là phải kéo theo engine 2D 513 KB, trái với phạm vi của spec. Cộng với A1, nên **bỏ BigFish**.

### A3. Không có "payload hook chuẩn", và chỉ Claude Code có hook HTTP

Ảnh hưởng: story 23, 26, 28, ADR-0009.

| Agent | Hook hỗ trợ | Sự kiện chờ duyệt |
|---|---|---|
| [Claude Code](https://code.claude.com/docs/en/hooks) | command, **http**, mcp_tool, prompt, agent | `PermissionRequest` |
| [Codex](https://learn.chatgpt.com/docs/hooks) | command, mcp_tool | `PermissionRequest` |
| [Cursor](https://docs.grok.com/build/agents-window/hooks) (trang hook cũ nay chuyển hướng sang Grok Build) | command, prompt | Không thấy trong tài liệu |
| [Windsurf](https://docs.devin.ai/cli/extensibility/hooks/overview.md) (nay thuộc Devin; nguồn là trang Devin CLI) | command, prompt | `PermissionRequest` |
| [Antigravity](https://antigravity.google/docs/hooks) | chỉ command | Không thấy trong tài liệu |

- Kể cả Claude Code, `SessionStart` chỉ nhận `command` và `mcp_tool`.
- KuroCat cũng dùng hook `command` cho cả năm, chạy `KuroCat.exe --hook --source X` (`src-tauri/src/lib.rs:2149-2290`).
- Story 26 hứa "không bao giờ lỡ yêu cầu duyệt". Với Cursor và Antigravity thì chưa có sự kiện nào trong tài liệu để làm được.
- Claude Code và Codex mặc định chờ hook tới 600 giây. Server treo có thể làm agent đứng theo.

Cần thêm:

1. Chế độ `XiaoheiDesktopPet.exe --hook --source X`: đọc stdin, gửi tới server, luôn thoát nhanh (timeout 1–2 giây).
2. Bảng ánh xạ sự kiện sang trạng thái cho từng agent, kèm ô "không hỗ trợ".
3. Quy tắc ghi config của người dùng: sao lưu, trộn, gỡ cài đặt. Codex còn bắt người dùng duyệt hook trước khi chạy.

### A4. Server cục bộ chưa có lớp bảo vệ nào

Spec chỉ nói bind `127.0.0.1`. Việc đó không chặn được trang web gọi vào localhost. **[Thử]** `HttpListener` vẫn nhận request có `Host: evil.example` và Origin lạ.

[MCP 2026-07-28](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http.md) **bắt buộc** kiểm tra `Origin` và trả 403 nếu sai, đồng thời khuyến nghị xác thực. KuroCat đã làm: kiểm `Host`, từ chối mọi `Origin`, giới hạn kích thước body (`src-tauri/src/mcp.rs:432-461`).

Cần thêm cho **cả** route hook lẫn MCP: danh sách `Host` cho phép, từ chối `Origin`, bắt buộc JSON, giới hạn body, token cục bộ. Nội dung ghi chú từ agent phải hiển thị dạng text, không chèn HTML.

### A5. MCP đã đổi không tương thích

Bản 2026-07-28 bỏ `initialize`, session và luồng GET, và thêm header bắt buộc. Client cũ sẽ lỗi với server chỉ hỗ trợ bản mới ([versioning](https://modelcontextprotocol.io/specification/2026-07-28/basic/versioning.md)). Spec phải ghi rõ phiên bản. Đề xuất: hỗ trợ cả hai đời, hoặc hoãn MCP vì hook đã đủ cho phần hiển thị trạng thái.

### A6. "Chỉ import module thuần" chỉ đúng một phần

Ảnh hưởng: ADR-0008, milestone 3 và 4.

- **Dùng lại được:** `catEngine3d` (481 KB) và `keyboard3d` không dính Tauri.
- **Dính Tauri:** `catPianoDesktop`, `teaserWandController`. Piano còn import cả code co-op online.
- **Dính `localStorage`:** câu cá, café, piano, đan len.
- **Aquarium** là một cửa sổ Tauri riêng, không nằm trong cảnh chính.
- Câu cá, café, piano và wardrobe truy cập field private của engine. Vì vậy việc "cherry-pick từng module" trong ADR-0008 dễ vỡ. Nên ghim cả cụm ở một commit.
- Toàn bộ phần khởi động, dừng, chuyển input và đồng bộ nằm trong `main.ts` nên phải viết lại.

Ba hoạt động cũng khác mô tả trong spec:

- **Câu cá:** mặc định là `casual`, quăng cần không giới hạn. Gõ phím chỉ đổi lấy *lượt quăng* (500 lần nhập một lượt) ở chế độ `focus`; không phải đổi lấy cần câu (`src/fishingTypes.ts:79-86, 225-303`).
- **Đan len:** là hành vi tự chạy khi rảnh 10 giây, không phải hoạt động người dùng mở.
- **Cần trêu mèo:** dùng cửa sổ native, đổi con trỏ toàn hệ thống bằng `SetSystemCursor` (`src-tauri/src/teaser_wand.rs`). Làm giống bản gốc là việc C# mới, gồm cả khôi phục con trỏ khi app crash.

**[Thử] Mèo 3D thật chạy được trong WebView2, không cần Tauri** (2026-12-24, Windows 10, Intel UHD 630, màn hình 100%). Trang thử tự viết khoảng 50 dòng, dùng `catEngine3d`, `wardrobeAccessories`, thẻ tên và bàn phím. Mũ, kính, chuông, tên tiếng Việt, gõ phím và che mắt đều hiển thị. Không có lỗi script, không gọi ra mạng. Phím là giả lập gửi qua bridge.

| Trạng thái | FPS | CPU (một nhân) | GPU 3D | RAM WebView2 |
|---|---|---|---|---|
| Gõ 8 phím/giây, bàn phím 65% | 60 | 44% | 16% | 204 MB |
| Gõ 8 phím/giây, bàn phím 108 phím | 60 | 51% | 16% | 217 MB |
| Gõ phím, chế độ game | 30 | 14–18% | 6% | 206–221 MB |
| Rảnh, **đan len bật (mặc định)** | 54–56 | 26–30% | 12% | 199–202 MB |
| Rảnh trên 40 giây, đan len tắt | 9 | 3% | 2% | 189 MB |

Từ lúc trang nhận phím đến khi vẽ: trung vị 10–11 ms, p95 17 ms (chế độ game: 17–18 ms và 31–32 ms).

Những điều spec cần ghi thêm:

- **Tắt đan len tự động theo mặc định.** Nó giữ mèo thức, nên engine không bao giờ hạ FPS. Tốn gấp khoảng 9 lần CPU và 6 lần GPU so với lúc ngủ.
- **Tauri lọt qua một chỗ:** `glbCharacter3d.ts` (nhập skin GLB) import động `@tauri-apps/api/core`. Cần cắt hoặc thay chỗ này. Bản thử dùng stub và không lần nào bị gọi.
- **CSP cần `'wasm-unsafe-eval'`** cho bộ giải nén mô hình (Meshopt). Với đúng một ngoại lệ đó thì không còn vi phạm nào.
- **Phải lấy cả cụm:** 187 module, gồm `locales/`, handover và Naiwa. Bản build 4,7 MB. Naiwa lọt theo nên phải chủ động cắt vì rủi ro ở mục D.
- **Chỉ có hai giống mèo 3D dựng sẵn:** `black` và `ragdoll` (`src/catSkins.ts:448`). Hai nhân vật còn lại là BigFish và Naiwa.
- **Emoji và chữ phím:** lớp phủ riêng tư có emoji ổ khóa. Mèo 3D cũng hiện chữ vừa gõ như B4; engine có cờ `showKeyBubbles` để tắt.

### A7. Click-through trên WebView2 trong suốt: làm được, nhưng phải dùng cửa sổ native

Ảnh hưởng: story 4, 5, 8, ADR-0007. Tài liệu công khai mâu thuẫn nhau ([#1004](https://github.com/MicrosoftEdge/WebView2Feedback/issues/1004), [#997](https://github.com/MicrosoftEdge/WebView2Feedback/issues/997)), nên đã làm bản thử ngày 2026-12-24.

Máy thử: Windows 10 19045, Intel UHD 630, màn hình 100%, WebView2 159.0.4402.78. Cảnh thử là một hình WebGL đơn giản, không phải mèo KuroCat.

| Cách nhúng | Trong suốt | Khóa click xuyên | Chỉ mèo nhận click | Kéo bằng `app-region` |
|---|---|---|---|---|
| **Cửa sổ native (WinForms hoặc controller trực tiếp)** | Đạt | Đạt | Đạt, cần C# bật tắt cờ | Đạt |
| WPF thường + `WebView2` | Đạt | **Trượt**: WPF tự xóa cờ `WS_EX_LAYERED` | Trượt | Đạt |
| WPF `AllowsTransparency` + `WebView2` | Đạt | Luôn xuyên | **Trượt**: mèo không nhận click | Không thử được |
| WPF `AllowsTransparency` + `WebView2CompositionControl` | Đạt | Đạt | Đạt sẵn | **Trượt** |

Quyết định cần ghi vào ADR-0007: Desk Stage là **cửa sổ native**, không phải cửa sổ WPF. Cách làm đã chạy được:

- Nền trong suốt: `DwmEnableBlurBehindWindow` với vùng rỗng, cộng `DefaultBackgroundColor` trong suốt.
- Click xuyên: bật `WS_EX_TRANSPARENT | WS_EX_LAYERED`. Mèo vẫn hiện bình thường khi khóa.
- Chỉ mèo nhận click: C# đọc vị trí chuột mỗi 30 ms, hỏi trang xem điểm đó có hình không, rồi bật tắt cờ. Anti-Cheat Safe Mode (B3) phải dừng cả vòng đọc này.
- **Mở** cửa sổ sẽ cướp focus khỏi app đang dùng. Trả lại bằng `SetForegroundWindow` thì được. Click vào mèo không cướp focus ở lượt đo sạch.

Một lượt chạy đầu tiên từng trượt phần "chỉ mèo nhận click" và phần kéo. Các lượt sau đều đạt. Nguyên nhân chưa xác định; có thể do chuột thật di chuyển trong lúc đo.

Spec cũng chưa nói cách **mở khóa** khi đã bật click-through. Cần một mục trong tray hoặc phím tắt.

**Thử lại cạnh mèo 2D và ở 150% (ngày 2026-12-29, ticket 22): đạt.** Cùng máy, hai màn hình 1920x1080, màn chính 100%, màn phụ lần lượt 100% và 150%. Pet 2D chạy suốt lúc đo.

| Đo | 100% | 150% |
|---|---|---|
| Trong suốt, khóa, chỉ mèo nhận click, kéo, giữ focus của app khác | Đạt | Đạt |
| Gõ 8 phím/giây | 60 FPS, p95 16–17 ms | 60 FPS, p95 16–17 ms |
| CPU khi gõ | 46–48%, có lượt 65% | 53%, có lượt 63–68% |
| RAM WebView2 | 197–210 MB | 208–210 MB |
| Đóng cửa sổ thử | 0,4–1,2 giây | 0,4–2,3 giây |

- **Thứ tự cửa sổ:** 784 lần đọc trong 15 giây, mèo 2D luôn nằm trên và không đổi chỗ lần nào.
- **Đổi màn hình:** kéo giữa màn 100% và 150% thì cửa sổ tự đổi đúng cỡ (420x440 và 630x660).
- **Pet phải tự khai DPI cho cửa sổ này.** Tiến trình pet chỉ hiểu một tỉ lệ chung (system-aware), nên trang vẽ ở 1x rồi bị phóng to và mờ ở 150%. Gọi `SetThreadDpiAwarenessContext` với PerMonitorV2 trước khi tạo cửa sổ thì đạt mọi phép đo trên, không phải đổi cả tiến trình.
- **CPU vượt mục tiêu 60% ở một số lượt**, khi mèo 2D cũng tốn nhiều. Mèo 2D ngồi tốn khoảng 20% một nhân, đi thì 35–45% khi cửa sổ trải trên hai màn hình.
- **Lần mở đầu tiên** mất 8,8 giây; các lần sau với mèo thật là 3,2–4,8 giây.
- Engine giới hạn độ nét ở 1,25 (`maxDprCap`), nên ở 150% hình được phóng nhẹ. Nhìn vẫn rõ.
- **Có sẵn ở pet 2D:** với hai tỉ lệ khác nhau, cửa sổ 2D rộng 3200 px trên 3840 px, nên không phủ hết màn 150%.
- **Chưa thử:** menu của taskbar khi cả hai cửa sổ cùng mở, Windows 11.

## B. Xung đột với code hiện tại

| # | Vấn đề | Bằng chứng | Cần quyết định |
|---|---|---|---|
| B1 | Thêm NuGet WebView2 sẽ làm test kiến trúc đỏ | `ArchitectureBoundaryTests.cs:31` có `Assert.Empty(packageRefs)`; spec Studio cũng chốt runtime không dùng NuGet | Tách Desk Stage thành project riêng, hoặc nới test chỉ cho WebView2. Ghi vào ADR-0007 |
| B2 | Hai cửa sổ tranh lớp trên cùng | `MainWindow` gọi `EnsureAboveTaskbar` mỗi 150 ms, đẩy mình lên trên mọi cửa sổ | Một nơi duy nhất quản lý thứ tự lớp; dừng việc này khi có game fullscreen |
| B3 | Anti-Cheat Safe Mode chỉ gỡ hook | `MainWindow` vẫn đọc vị trí chuột mỗi frame, và gọi `GetAsyncKeyState` khi menu mở hoặc đang ngắm ná (`Win32Interop.cs:334-338`) | Định nghĩa Safe Mode là dừng **mọi** cách đọc input, kể cả Raw Input `RIDEV_INPUTSINK` |
| B4 | Pet hiện chính ký tự vừa gõ | Phím A–Z và 0–9 thành bong bóng chữ (`GlobalKeyboardHook`, `PetWorld.OnGlobalKeyPressed`) | Xem C1. Nên bỏ chữ, chỉ hiện biểu tượng chung |
| B5 | Chuông duyệt có thể bị cắt | `SoundPlayer` gọi `PlaySound` ([mã nguồn .NET](https://github.com/dotnet/runtime/blob/v8.0.0/src/libraries/System.Windows.Extensions/src/System/Media/SoundPlayer.cs)); mặc định âm mới dừng âm đang phát ([tài liệu](https://learn.microsoft.com/en-us/previous-versions//dd743680(v=vs.85))) | Cần bộ trộn âm, hoặc kênh riêng cho cảnh báo |
| B6 | Mute tắt chung tiếng gõ và hiệu ứng | `SoundSynthesizer` dùng chung `Enabled` và `Theme` | Tách âm lượng: gõ phím, hiệu ứng, cảnh báo (story 15) |
| B7 | `MainWindow` sở hữu hook, tray và vòng lặp | Constructor của `MainWindow` | Desk Only cần tách các phần này ra trước. Nên là ticket đầu tiên |
| B8 | Bubble Menu đã dùng icon vector | `BubbleMenuPanel.cs:1210` trở đi | Thu hẹp story 35: emoji còn ở tray, `MainWindow`, `PetWorld` và ký hiệu phím |
| B9 | README hướng dẫn đóng gói một file `.exe` | `README.md:39`, trái ADR-0007 | Cập nhật README và lệnh publish |
| B10 | Không có chốt chặn chạy hai lần | Không có `Mutex` trong app pet | Hai bản chạy sẽ tranh cổng và ghi đè file save |

## C. Thiếu đặc tả

### C1. Privacy Shield hứa quá mức

- Prompt mật khẩu trong terminal (`sudo`, `ssh`) nhiều khả năng không được báo là `IsPassword` **[SL]**. Cùng với B4, pet có thể **hiện từng ký tự mật khẩu lên màn hình**, kể cả khi đang chia sẻ màn hình.
- Bấm "hiện mật khẩu" có thể làm lá chắn tắt **[SL]**. Phím đầu tiên có thể lọt trước khi UI Automation trả lời **[SL]**.
- KuroCat phải bỏ qua UI Automation với Word, Excel, PowerPoint và phần mềm đồ họa vì gây treo (`src-tauri/src/privacy.rs:573-600`). Họ kiểm tra thêm `ES_PASSWORD` của Win32.

Đề xuất: ghi là "nỗ lực tối đa", giữ lá chắn đến khi đổi focus, thêm nút bật tay và danh sách app luôn che (terminal, trình quản lý mật khẩu).

### C2. Game Guard

- "Không bao giờ xung đột với anti-cheat" là lời hứa không kiểm chứng được. Riot nói [không có danh sách cho phép](https://www.riotgames.com/en/DevRel/vanguard-faq).
- Story 32 vừa là nút bật tay, vừa là "khi game đang chạy". Cần chọn một. KuroCat để bật tay và ẩn luôn pet.
- Chưa định nghĩa fullscreen: video YouTube hoặc PowerPoint có tính là game không?
- Sau khi gắn lại hook cần gửi tín hiệu reset, nếu không phím 3D có thể kẹt ở trạng thái nhấn **[SL]**.
- Windows có thể [âm thầm gỡ hook](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc) nếu xử lý quá chậm. Cần thread riêng cho hook.

### C3. Dữ liệu

- `save_progress` ghi toàn bộ hay từng phần? C# tăng số phím trong khi web trừ lượt câu, nên ghi đè cả file sẽ mất dữ liệu. Cần chia quyền sở hữu từng phần và thêm số revision.
- Chưa có schema, ghi nguyên tử, file `.bak`, migration, hay cách xử lý file hỏng.
- Chưa nói mở khóa phụ kiện thế nào. Ở KuroCat, mũ và khăn Noel cần 5.400 giây đan len mỗi món; vương miện đến từ câu cá.
- Thư mục dữ liệu của WebView2 mặc định nằm [cạnh file exe](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/user-data-folder) và lỗi nếu không ghi được. Phần dự phòng `%LocalAppData%` phải bao gồm cả thư mục này.

### C4. WebView2

- Runtime **không** có sẵn trên mọi máy Windows 10 ([Microsoft](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution)). Cần màn hình hướng dẫn khi thiếu.
- Thu hồi RAM "ngay lập tức" (story 3) không được đảm bảo. Nên test bằng sự kiện `BrowserProcessExited` kèm timeout. **[Thử]** Mất 0,5 đến 2,6 giây, không còn tiến trình sót.
- Âm thanh web [bị chặn đến khi người dùng tương tác](https://developer.chrome.com/blog/autoplay). **[Thử]** Đúng: trang tự gọi `resume()` thì vẫn `suspended`. Gọi `resume()` qua `ExecuteScriptAsync` từ C# thì thành `running`.
- Có báo cáo hoạt ảnh giật khi mất focus ([#1172](https://github.com/MicrosoftEdge/WebView2Feedback/issues/1172)), mà widget này gần như luôn mất focus. **[Thử]** Không gặp lỗi này trong 5 phút mất focus liên tục: 58,4–60 FPS ở cả 12 đoạn 25 giây. Có hai lần khựng ngắn, 117 ms và 95 ms. CPU khoảng 10–14% một nhân sau khi ổn định, với cảnh đơn giản. Số này đếm `requestAnimationFrame`, không phải khung hình thật trên màn hình.
- **[Thử]** RAM của WebView2 khoảng 130–140 MB (6 tiến trình) với cảnh đơn giản. Mở lên mất khoảng 3–4 giây. Gửi tin C# → trang → C#: trung vị 4–10 ms, p95 khoảng 11–17 ms.
- Chưa có hành vi khi tiến trình WebView2 crash, và chưa ghi CSP (xem A6).
- Kích thước 360x320 nhỏ hơn mọi layout gốc: 420x440, 480x450 và 540x456 (`src-tauri/src/lib.rs:65-83`).

### C5. Host Bridge

- Test seam thiếu `load_progress`, dù phần Persistence có nhắc.
- Thiếu lăn chuột, chế độ gõ khi riêng tư, reset input, phiên bản giao thức và thông báo lỗi.
- Di chuyển chuột cần tọa độ tuyệt đối. Spec ghi delta, còn KuroCat gửi `x, y` và giá trị chuẩn hóa.
- Piano chơi bằng bàn phím: chưa nói cửa sổ có nhận focus không. Nếu dùng hook toàn cục, nốt nhạc sẽ gõ luôn vào app đang mở.

### C6. Companion Session

- Mặc định bật hay tắt trong Desktop Only? Cổng bận thì sao? KuroCat dùng **cùng cổng 27420**, nên chạy song song sẽ đụng nhau.
- Phiên thứ 5 đẩy phiên nào ra? Phiên chờ duyệt không nên bị đẩy.
- Chưa có thời gian hết hạn. KuroCat dùng 180 giây khi hoạt động, 6,5 giây khi xong, 8,5 giây khi lỗi.
- Seam test dùng `127.0.0.1:0`. **[Thử]** `HttpListener` không hỗ trợ cổng 0. Kestrel hỗ trợ, nhưng kéo theo ASP.NET Core. Cách nhẹ hơn: test tự tìm cổng trống.

### C7. Nền tảng và quy trình

- **.NET 8 đã hết hỗ trợ ngày 10/11/2026** ([Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)). Nên chuyển lên .NET 10 LTS trước khi mở server cục bộ.
- "Không emoji" áp dụng cả cho code lấy về. KuroCat có emoji và chuỗi tiếng Trung viết cứng trong engine, câu cá, café và piano, và không có bản tiếng Việt. Spec chưa nói ngôn ngữ giao diện.
- Không có ngưỡng đo được cho "độ trễ thấp", "RAM thấp", "khởi động nhanh".
- Trạng thái chỉ phân biệt bằng màu chấm là khó cho người mù màu. Nên kèm icon hoặc chữ.
- Quy ước repo đặt spec ở `.scratch/<feature>/spec.md` (`docs/agents/issue-tracker.md`), trong khi spec này ở `docs/specs/`.

## D. Tính năng KuroCat chưa được xếp vào "có" hay "không"

Bong bóng duyệt trực tiếp `/ask`, skin GLB tự nhập, tay cầm và bảng vẽ, nhập MIDI, chế độ nhịp điệu, poster kết quả piano, đèn ngủ, ló cạnh màn hình, hiển thị token và chi phí, nhân vật Naiwa. Nên thêm tất cả vào Out of Scope. Riêng Naiwa còn có rủi ro bản quyền hình tượng.

## Đề xuất thứ tự làm

Spec hiện gộp ít nhất ba sản phẩm. Nên tách:

1. **Bản thử WebView2** (A7): phần cửa sổ đã đạt trên Windows 10. FPS giữ ổn định sau 5 phút mất focus. Mèo KuroCat thật đạt 60 FPS (A6). Còn lại: Windows 11 và màn hình trên 100%.
2. **Spec 1, lõi chung:** .NET 10, tách khỏi `MainWindow`, lưu dữ liệu, Privacy Shield, Game Guard, dọn emoji.
3. **Spec 2, theo dõi AI:** bộ chuyển hook, server có bảo vệ, hiển thị trên Desktop Stage. Có giá trị ngay mà không cần 3D.
4. **Spec 3, Desk Stage:** mèo 3D, bàn phím, phụ kiện. Chỉ làm khi phần còn lại của bước 1 đạt.
5. **Hoạt động:** bắt đầu với café hoặc câu cá. Hoãn piano và cần trêu mèo.

## Chưa kiểm chứng

- WebView2 trên Windows 11, nhiều mức DPI, FPS khi mất focus lâu hơn 5 phút.
- Độ trễ UI Automation, Firefox.
- Mèo 3D chạy nhiều giờ, chạy cùng game thật, hoặc cùng Desktop Stage (Dual Stage). Kích thước bản đóng gói.
- Phản ứng của anti-cheat với loại ứng dụng này.
- Bốn Desk Activity có build độc lập được không. Mới thử mèo, bàn phím và phụ kiện.
- Tình trạng pháp lý của các bài hát và nhân vật. Phần A1 là đọc giấy phép, không phải tư vấn pháp lý.
