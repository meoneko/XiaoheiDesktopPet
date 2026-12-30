# Coding Standards

Read before writing C# and before reviewing a diff or authoring a commit or PR. Judgement calls only; anything a build, a test, or a linter can check is checked there.

Adapted from `reco-match/CODING_STANDARDS.md` for `XiaoheiDesktopPet` (.NET 10 / WPF + SkiaSharp Studio).

## Quy chuẩn chung (General Standards)

- **Biểu thức & Độ ưu tiên:** Biểu thức nên có đóng mở ngoặc các cụm toán tử/điều kiện để tránh nhầm lẫn về độ ưu tiên giữa các thành phần (ví dụ: `(a && b) || c`).
- **Code đặc thù & Comment:** Các đoạn code đặc thù, logic nghiệp vụ phức tạp phải được tách thành hàm riêng có tên rõ nghĩa hoặc có comment đánh dấu, giải thích mục đích.
- **Đặt tên biến:** Tên biến cần có ý nghĩa rõ ràng, phản ánh đúng mục đích sử dụng, tránh viết tắt tuỳ tiện.
- **Độ dài dòng lệnh:** Không để 1 dòng lệnh dài quá 130 ký tự (tính cả khoảng thụt đầu dòng / indentation). *Ngoại lệ:* localise string, file bị indent quá sâu, đường dẫn URL/file dài không thể ngắt dòng.
- **Ternary Operator:** Không sử dụng toán tử ba ngôi (ternary operator `? :`) lồng nhau (`nested ternary`).
- **Magic Strings / Magic Numbers:** Khi sử dụng chuỗi hoặc số đặc biệt, phải đặt tên hằng số/biến đại diện hoặc có comment giải thích rõ ý nghĩa.
- **Ngôn ngữ:** Bắt buộc sử dụng tiếng Anh khi đặt tên (class, hàm, biến...) và viết comment code. Chỉ áp dụng cho code mới hoặc code chạm tới; không viết lại hàng loạt code cũ trong feature PR. *Ngoại lệ:* chuỗi hiển thị cho người dùng cuối (UI labels, menu, tooltip, `displayName` nhân vật) trong cả `XiaoheiDesktopPet` và `XiaoheiPetStudio` sử dụng tiếng Việt.
- **Khoảng trắng (Spacing):**
  - Thêm 1 space sau `if`, `while`, `for`, `foreach`, dấu phẩy `,`.
  - Thêm 1 space trước và sau toán tử, toán hạng, toán tử ba ngôi (` ? `, ` : `).

## Quy chuẩn PR & Commit (PR & Commit Standards)

- **Tên PR & Commit Message:** Tuân thủ quy ước đặt tên commit/issue của repository (conventional commits hoặc tham chiếu ticket theo `docs/agents/issue-tracker.md`); tên PR mô tả rõ nội dung thay đổi.
- **Mô tả PR (PR Description):** Phải mô tả chi tiết các nội dung thay đổi, kèm link/đường dẫn ticket hoặc spec tương ứng.
- **Khớp thông tin tác giả:** Tên người tạo commit phải khớp với tên account tạo PR (trừ các trường hợp ngoại lệ như ticket có nhiều người cùng thực hiện).

## C# Standards

- **Naming Conventions:**
  - Dùng `camelCase` cho tên biến local/parameter (trừ hằng số).
  - Dùng `PascalCase` cho tên class, record, struct, interface, property, hàm/method (trừ hằng số).
- **Cấu trúc file:** Mỗi class, record, struct, enum hoặc interface phải được tách thành 1 file riêng biệt — không gom nhiều type hay model/DTO cùng với class chứa hàm xử lý trong cùng 1 file (tránh kiểu file all-in-one, kể cả dưới dạng nested model/record; chỉ cho phép nested type `private` nhỏ là chi tiết cài đặt nội bộ).
- **Style ngoặc nhọn (Allman Style):** Sử dụng Allman style — luôn dùng ngoặc nhọn `{ }` kể cả khi block chỉ có 1 dòng; dấu mở ngoặc `{` nằm ở dòng riêng ngay dưới dòng khai báo tên hàm/class/câu lệnh; dấu đóng ngoặc `}` nằm ở dòng mới.
- **Braces always:** `if (x) return;` trên 1 dòng là một lỗi review; luôn viết block `{ }` đầy đủ. Áp dụng cho code mới và code chạm tới, không bulk-reformat toàn bộ repo trong feature change.
- **File scope:** Dùng file-scoped `namespace X;` và 1 type mỗi file. Tách data models/records/DTOs ra file riêng thay vì gom chung với logic class.
- **Constants & Helpers:** Sử dụng constant hoặc helper có sẵn/tạo mới thay vì hardcode giá trị trực tiếp trong code; nếu ít dùng thì tối thiểu phải có comment giải thích ý nghĩa.
- **Nullable stays on:** Không tắt cảnh báo nullable (`!`, `#pragma`) nếu không có comment giải thích vì sao giá trị chắc chắn không thể null.
- **Static analysis catches the mechanical rules:** `.editorconfig` ở root quản lý Allman style, braces, naming, CRLF, và file-scoped namespaces; reviewer không cần nhắc lại những lỗi mà IDE/build đã báo.

## Size and Boundaries

- **New files stay at or under 500 code lines** (không tính dòng trống và dòng chỉ có comment). Đây là trần tối đa, không phải mục tiêu: tách theo trách nhiệm (feature area, screen, renderer, service), tuyệt đối không tách thành `Part2`, `Helpers` hay `Utils`.
- **Existing oversized files may not grow:** Đặt hành vi mới trong file riêng có trách nhiệm rõ ràng và tách dần code ra khi chạm vào file cũ quá lớn.
  Baseline đo ngày 2026-12-23 (raw lines): `src/XiaoheiDesktopPet/World/PetWorld.cs` (1,706), `src/XiaoheiDesktopPet/Runtime/BubbleMenuPanel.cs` (1,257), `src/XiaoheiDesktopPet/World/PetRenderer.cs` (1,036).
- **UI translates, it does not decide:** WPF windows/controls/views chỉ bind sự kiện và hiển thị; logic xử lý ảnh, bake animation, quản lý pack, và chuyển trạng thái phải nằm trong service/engine có thể test headless không cần UI window.
- **Folders by feature:** Trong `XiaoheiDesktopPet`, đặt file theo tính năng, namespace trùng tên thư mục (ADR 0011).
- **Layers point one way:**
  - Shared character-pack contract library không phụ thuộc vào project nào trong solution và không có dependency ngoài (zero SkiaSharp, zero WPF).
  - `XiaoheiDesktopPet` giữ nguyên 100% pure WPF — tuyệt đối không reference `SkiaSharp` hay project `XiaoheiPetStudio`.
  - `XiaoheiPetStudio` tham chiếu shared contract và `SkiaSharp` / `SkiaSharp.Views.WPF`.
- **Zero-allocation render loop:** Trong vòng lặp render 60fps của `XiaoheiDesktopPet`, không cấp phát `Brush`, `Pen`, hoặc bitmap mới mỗi frame; cache và gọi `.Freeze()` khi khởi tạo hoặc đổi skin/rig.
- **Reuse before you add:** Tìm helper, constant hoặc seam có sẵn trước khi tạo mới; không viết framework tổng quát cho một caller duy nhất.
- **Legacy debt only shrinks:** Không bulk-reformat hoặc bulk-rename bên trong một feature change; dọn nợ kỹ thuật là một commit riêng.

## Tests (C#)

- `XiaoheiDesktopPet.Tests` chia thư mục giống app, đồ giả nằm trong `Fakes/`, nhưng mọi file giữ một namespace `XiaoheiDesktopPet.Tests` (ADR 0011).
- Test hành vi bên ngoài và bất biến (invariants) — ví dụ: file export ra, độ trong suốt, kích thước frame, schema JSON, phát hiện pack, giải phóng RAM khi đổi nhân vật, hot-reload — không test private method nào được gọi.
- Mọi bug fix phải đi kèm test fail trước khi sửa và pass sau khi sửa.
- Mọi automated test phải chạy headless (`dotnet test`) không cần mở cửa sổ desktop overlay hay Studio UI.
- Thời gian, debounce, và tính ngẫu nhiên quyết định kết quả phải được inject, không đọc trực tiếp từ đồng hồ hệ thống bên trong logic nghiệp vụ.
- Đặt tên test bằng một câu mô tả hành vi với các từ nối bằng dấu gạch dưới: ví dụ `Switching_active_character_evicts_previous_pack_from_cache`.
