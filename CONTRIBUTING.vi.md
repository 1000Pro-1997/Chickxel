# Đóng góp cho Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Tài liệu này là bản dịch của CONTRIBUTING.md (bản gốc tiếng Anh).

Chúng tôi hoan nghênh các pull request sửa lỗi, dịch thuật, sửa tài liệu và thêm tính năng mới.

## Trước khi bắt đầu

| Bạn có gì | Gửi về đâu |
|---|---|
| Lỗi, điều bất tiện hoặc ý tưởng | [Discord](https://discord.gg/Avw7aUVxqr) hoặc [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (ghi phiên bản trong **Trợ giúp > Giới thiệu về Chickxel…** và hệ điều hành của bạn) |
| Thay đổi nhỏ: lỗi chính tả, bản dịch, sửa lỗi rõ ràng | Gửi pull request luôn |
| Tính năng mới hoặc thay đổi giao diện | Mở issue hoặc nhắn trên Discord trước để thống nhất hướng làm trước khi bạn bỏ thời gian |
| Tài nguyên (hiệu ứng, bảng màu, cọ, v.v.) | Không gửi bằng pull request: tải lên từ ứng dụng bằng **Xuất bản trực tuyến** |

## Cách xử lý một pull request

1. Fork kho mã, tạo nhánh và mở pull request vào `main`.
2. CI build ứng dụng và chạy kiểm thử trên Windows, macOS và Linux. Với người đóng góp lần đầu, CI chạy sau khi người bảo trì phê duyệt.
3. Người bảo trì xem xét mọi thay đổi. Chỉ người bảo trì mới có thể hợp nhất và có thể yêu cầu bạn sửa trước.
4. Pull request được hợp nhất bằng squash merge thành một commit.
5. Người bảo trì viết nhật ký thay đổi và ghi chú phát hành. Đừng sửa các tệp `CHANGELOG*.md`.

## Build và kiểm thử

- Cần .NET 10 SDK.
- Trước khi gửi, cả hai lệnh sau phải chạy thành công:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Trang web được tạo từ `docs/i18n/`. Nếu bạn sửa tệp ở đó, hãy chạy `python tools/build-docs.py` và commit cả các tệp được tạo ra. Đừng sửa tay HTML đã tạo trong `docs/`; CI sẽ thất bại nếu nó khác với nguồn.
- Thêm về cấu trúc dự án: [DEVELOPMENT.md](DEVELOPMENT.md) (tiếng Hàn).

## Quy tắc khi thay đổi

- **Không dùng emoji hay ký tự ký hiệu làm biểu tượng.** Nút, menu, thẻ và danh sách dùng biểu tượng vector. Thêm biểu tượng nét 24×24 (kiểu Lucide) vào `src/Chickxel.App/VectorIcons.cs` và hiển thị bằng `Ui.Icon`, `Ui.IconButton` hoặc `MenuItem.Icon`. Biểu tượng Lucide mới cũng phải ghi vào `THIRD-PARTY-NOTICES.md`.
- **Cũng không dùng emoji trong tài liệu hay thông điệp commit.**
- **Gom các thiết lập vào khung nhóm.** Khi cửa sổ hoặc bảng có nhiều thiết lập, đặt các mục liên quan vào `Ui.Group(tiêu đề, nội dung)` thay vì một cột dài.
- **Ô nhập rộng × cao dùng `SizeField`** (`src/Chickxel.App/SizeField.cs`), không dùng hai ô số riêng.
- **Enter không xác nhận cửa sổ mới.** Trong hộp thoại và cửa sổ cài đặt, thao tác chỉ xảy ra khi bấm nút, còn Esc là hủy.
- **Không viết cứng chữ giao diện trong mã.** Đưa chữ mới vào `src/Chickxel.App/Localization/UiStrings.resx` (tiếng Hàn) và `UiStrings.en.resx` (tiếng Anh). Các ngôn ngữ khác là tùy chọn; bản dịch trống sẽ hiển thị tiếng Anh.
- **Đường dẫn đa nền tảng.** Tạo đường dẫn bằng `Path.Combine` và không thêm tên tệp chỉ khác nhau ở chữ hoa/chữ thường.
- **Đừng tự đổi ký tự xuống dòng**; `.gitattributes` sẽ lo việc đó.
- **Nội dung hướng dẫn sử dụng** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): đừng viết lại trong pull request. Hãy mô tả trong pull request những gì hướng dẫn nên nói, người bảo trì sẽ cập nhật. Sửa bản dịch thì được.

Toàn bộ quy tắc, viết cho cả con người và tác tử AI, nằm trong [AGENTS.md](AGENTS.md) (tiếng Hàn).

## Dịch thuật

- Chữ của ứng dụng cho các ngôn ngữ ngoài tiếng Hàn và tiếng Anh nằm trong `src/Chickxel.App/Localization/Languages/<mã>.csv`. Mỗi dòng là `khóa, bản dịch, bản gốc tiếng Anh`. Chỉ sửa cột bản dịch.
- Giữ nguyên các chỗ giữ chỗ như `{0}` và `{name}`; có thể đổi vị trí `{0}` và `{1}` cho hợp trật tự từ. Kiểm thử sẽ xác nhận mỗi bản dịch có cùng các chỗ giữ chỗ.
- Chữ của trang web và hướng dẫn nằm trong `docs/i18n/**/*.csv`, mỗi ngôn ngữ một cột. Chạy `python tools/build-docs.py` sau khi sửa.
- Muốn thêm ngôn ngữ mới? Hãy hỏi trước trong issue hoặc trên Discord.

## Giấy phép

Mã nguồn của Chickxel được công khai để xem (source-available) nhưng không phải mã nguồn mở. Xem [LICENSE](LICENSE).

Khi gửi pull request, bản vá hoặc bản dịch, bạn đồng ý với mục 5 của giấy phép: bạn xác nhận mình có quyền đóng góp nội dung đó và cấp cho chủ sở hữu bản quyền giấy phép vĩnh viễn, toàn cầu, không độc quyền, miễn phí bản quyền và không thể hủy ngang để sử dụng, sửa đổi, phân phối, cấp phép lại và đổi giấy phép cho nội dung đó như một phần của Chickxel hoặc theo cách khác. Tài nguyên tải lên bằng **Xuất bản trực tuyến** không thuộc phạm vi này; mỗi gói tài nguyên giữ giấy phép riêng của nó.

Nếu bản dịch này khác với bản gốc tiếng Anh, bản gốc tiếng Anh được áp dụng.
