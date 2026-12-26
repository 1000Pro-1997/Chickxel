# Các thay đổi

Tệp này là bản dịch của CHANGELOG.md (bản gốc tiếng Anh) và dùng cùng các tiêu đề phiên bản.

## v1.14.175-beta.1 (2026-12-26)

### VFX (beta)
- Tạo hiệu ứng hạt trong trình chỉnh sửa và xem trước theo thời gian thực.
- Thêm VFX vào hoạt ảnh và xuất sang Unity hoặc Godot dưới dạng khung hình pixel hoặc hạt của bộ máy.

### Lỗi đã biết
- Có thể xảy ra lỗi khi xuất VFX.

## v1.14.174 (2026-12-24)

### Hiệu ứng nặng không còn làm treo ứng dụng
- Thêm một hiệu ứng chậm (như hiệu ứng script) hoặc đổi giá trị của nó không còn làm ứng dụng không phản hồi; ảnh thu nhỏ trong danh sách tệp của tài liệu chưa lưu được tạo trên luồng làm việc.
- Khi một khung hình đang được tính, phần của nó trên thanh hiệu ứng ở dòng thời gian tối lại và sáng dần từ trái theo tiến độ.
- Màn hình lưu và xuất có nút **Hủy** (hoặc Esc). Hủy lưu sẽ giữ nguyên tệp cũ và tài liệu vẫn được đánh dấu là đã sửa.
- Khi lưu, khung hình đầu tiên mà trình chỉnh sửa đã tính được dùng làm ảnh thu nhỏ của tệp, nên hiệu ứng nặng không phải tính lại lần nữa.
- Hiệu ứng script nặng nhưng vẫn chạy xong (như Đường xoáy trên khung vẽ lớn được tô kín) không còn bị dừng giữa chừng vì chạy quá nhiều câu lệnh: các phép tính của khung vẽ, lưu và xuất, vốn hiện tiến độ và có thể hủy, cho phép gấp 10 lần số câu lệnh.

### Cài đặt hiệu năng: bộ nhớ, tính song song và bộ nhớ đệm trên đĩa
- Tùy chọn có thẻ mới **Hiệu năng**. Không tùy chọn nào làm thay đổi hình ảnh kết quả.
- **Dùng lại mảng lớn và trả lại bộ nhớ không dùng**: hiệu ứng script dùng lại các mảng số lớn thay vì tạo mới ở mỗi khung hình, và sau 2 giây không tính toán, ứng dụng trả lại bộ nhớ không dùng cho hệ thống.
- **Tính song song** đặt số khung hình và ảnh thu nhỏ được tính cùng lúc. Tự động giờ cũng xét bộ nhớ (một tác vụ cho mỗi 2 GB), nên máy ít bộ nhớ sẽ tính ít hơn mỗi lần thay vì hết bộ nhớ.
- **Bộ nhớ đệm trên đĩa** giữ trong thư mục tạm các khung hình không còn vừa ngân sách bộ nhớ và đọc lại chúng thay vì tính lại. Nó có giới hạn dung lượng và nút xóa, và bị xóa khi đóng ứng dụng.

### Các sửa lỗi và cải tiến khác
- Trên bản cài Windows từ thời Gpixel, trình duyệt hỏi có mở "Gpixel" cho liên kết Chickxel không; giờ đã hiện Chickxel.

## v1.14.173 (2026-12-24)

### Bộ máy cọ, tích tụ, chế độ hòa trộn và đường cong đầu vào
- Cọ có **Bộ máy**: Con dấu, Lông cọ (lông bị khô dần), Dải băng (ngòi dẹt liền mạch), Phác thảo (thêm nét tới các điểm gần) và Hạt (tia lửa bay rồi rơi).
- **Tích tụ** làm chỗ chồng lên đậm hơn theo lưu lượng, còn **Airbrush** vẫn phun khi bạn giữ yên bút. Mỗi cọ có thể dùng một chế độ hòa trộn (Nhân, Màn hình, Phủ, Cộng, Tối hơn, Sáng hơn, Phía sau, Màu) và **Trộn sơn** kéo theo màu bên dưới.
- Họa tiết có thể đổi tỷ lệ, xoay và đảo (đường kẻ xoay thành nét gạch) hoặc lấy từ ảnh. Cọ có thể đóng nhiều hình theo thứ tự hoặc ngẫu nhiên, và **Cọ kép** chỉ vẽ ở nơi con dấu thứ hai chồng lên, hoặc khoét bỏ nơi đó.
- **Liên kết đầu vào** nối lực nhấn, tốc độ, quãng đường, mờ dần, hướng nét, ngẫu nhiên, độ nghiêng hoặc xoay bút với kích thước, độ mờ đục, lưu lượng, góc, độ tròn, độ rải, sắc độ, độ bão hòa, độ sáng hoặc màu phụ qua một đường cong. Bấm vào đường cong nhỏ để sửa ở cỡ lớn.
- Gói cọ dùng các thiết lập này cần ứng dụng 1.14.173 trở lên.

### AI cọ và cọ mặc định được xem như nhận từ trang web
- Xưởng chế tạo › **Cọ** có ô **AI**: mô tả cọ bạn muốn, AI sẽ đặt giá trị và tinh chỉnh khi xem các nét mẫu.
- Bảy cọ mặc định giờ là cọ chính thức đã nhận (biểu tượng quả địa cầu) giống cọ tải từ trang web, nên có thể cập nhật. Các cọ mặc định chưa sửa từ phiên bản cũ được thay bằng chúng; **Khôi phục cọ mặc định** trong trình quản lý tài nguyên đưa lại cọ đã xóa.
- Trang web có 21 cọ chính thức mới dùng các bộ máy mới: lông khô, dải mực, bút chì phác thảo, tia lửa, loang màu nước, lá rơi, đồng cỏ, nét gạch, lưới truyện tranh và nhiều cọ khác.

### Menu chuột phải trong danh sách Xưởng chế tạo
- Danh sách cọ, hình đầu cọ, bộ bút hình và dải màu trong Xưởng chế tạo, cùng danh sách bộ bên cạnh khung vẽ khi sửa một bộ, có menu chuột phải.
- Dùng trong công cụ, đổi tên, nhân bản, xuất, đăng, sao chép vào tài nguyên của bạn, **Cập nhật lên bản mới nhất** cho tài nguyên từ trang web, hiện trong trình quản lý tài nguyên và xóa.
- Chuyển dải màu, hình đầu cọ hoặc bộ trong Xưởng chế tạo không còn hỏi lưu những thay đổi bạn không làm.

## v1.14.172 (2026-12-22)

### Xưởng chế tạo: cọ, bộ bút hình và dải màu
- Thẻ **Tạo bằng AI** nay là **Xưởng chế tạo**, gồm các trang **Hiệu ứng**, **Hình đầu cọ**, **Cọ**, **Bút hình** và **Dải màu**.
- **Cọ**: chọn và sửa cọ rồi thử trên ô thử (tính cả lực nhấn và tốc độ). Đổi tên, xuất và đăng cũng làm ở đây; thay đổi được lưu ngay.
- **Bút hình**: tạo bộ từ khung vẽ, vùng chọn, ô hoặc PNG, đổi thứ tự hay xóa hình, xem trước nét, dùng trong công cụ hoặc đăng.
- **Dải màu**: sửa điểm dừng màu và độ mờ đục, nội suy, không gian màu và hòa sắc trong khi xem dải và mẫu điểm ảnh, rồi lưu, dùng trong công cụ Dải màu hoặc đăng.
- Khi lưu lần đầu một thứ mới, nút đăng của trang đó sáng lên một lần để gợi ý đăng. Công cụ Cọ có nút **Tạo cọ…** và hàng hình tùy chỉnh có **Tạo hình đầu cọ…** để mở Xưởng chế tạo.

### Các sửa lỗi và cải tiến khác
- Khi hệ thống không mở được hộp chọn tệp, giờ sẽ báo lý do thay vì không có gì xảy ra (trên Linux kèm gợi ý về cổng desktop).

## v1.14.171 (2026-12-22)

### Có thể tắt thon đầu và cuối nét
- Nhóm Biến thiên của công cụ Cọ có ô **Thon đầu và cuối nét**. Khi tắt, độ dày chỉ theo lực nhấn và tốc độ, nên nhấc bút khi đang ấn mạnh thì cuối nét vẫn dày.
- Bật lại sẽ trả về độ dài thon lần cuối.

### Tài nguyên nhận được không thể xuất nguyên dạng
- Hiệu ứng, dải màu, bộ bút đóng dấu và cọ nhận từ trang web hoặc tệp gói không thể xuất khi chưa sửa, bản sao chỉ đổi tên cũng vậy. Sau khi sửa, bạn có thể xuất như của mình.
- Khi xuất nhiều tài nguyên, các tài nguyên nhận được chưa sửa sẽ bị bỏ ra và có thông báo số lượng.

### Trò chuyện AI tìm và dùng hiệu ứng, cọ trên trang web
- Khi bật **Tìm tài nguyên trên trang web** (công cụ dùng được trong cài đặt vẽ bằng AI, mặc định bật), AI tìm hiệu ứng hoặc cọ trên trang web hợp với yêu cầu và hiện thẻ phía trên ô nhập: xem trước, lý do phù hợp, **Tải về** / **Không, cảm ơn** và **Xem trên trang web**.
- Nếu tải về, AI vẽ bằng nó (thêm hiệu ứng hoặc tô nét bằng cọ). Lượt tải kiểu này cũng được tính vào lượt tải và lượt xem của tài nguyên.
- Vẽ xong sẽ hiện thẻ **Bạn có thích tài nguyên này không?**; **Thích** sẽ thích tài nguyên đó trên trang web (cần đăng nhập).
- AI giờ cũng có thể tô bằng cọ của bạn (cùng bộ máy với công cụ Cọ).

### Công cụ Dải màu có hình dạng, dải, khối và dải màu bẩn
- Công cụ Dải màu có các nhóm mới: **Hình dạng** (tuyến tính, phản chiếu, tỏa tròn, hình thoi, vuông, góc; lặp, lặp đối xứng, đảo thứ tự màu), **Dải và khối** (bậc màu rõ; mỗi khối vuông một màu), **Bẩn** (độ mạnh, kích thước vết, kiểu hạt/mây/vết xước, hạt giống với nút mẫu mới) và **Nơi tô**.
- **Nơi tô** cho phép chỉ tô trong hình chữ nhật vừa kéo, giữ chỗ trong suốt (chỉ tô lên hình có sẵn và giữ độ mờ đục) và trộn lên trên hình thay vì thay thế.
- **Tắt mọi hiệu ứng** trở về dải màu tuyến tính đơn giản.

### Hình đầu cọ tùy chỉnh
- Nhóm Cọ của Bút chì (bút chì dải màu, làm sáng/làm tối, hòa sắc, cọ thay màu và viền hình cũng dùng chung; trừ Tẩy) và nhóm Đầu cọ của công cụ Cọ có hình thứ tư, **Tùy chỉnh**: chọn một hình ảnh bên dưới, cọ sẽ đóng dấu hình đó theo kích thước cọ. **Dùng độ trong suốt** quyết định phần bán trong suốt được tô nhạt hơn hay tô đầy.
- **Tạo hình** biến vùng chọn, ô hiện tại hoặc tệp PNG thành hình của bạn (tối đa 64 px mỗi cạnh); đăng từ **Quản lý hình…** (Quản lý tài nguyên › Cọ) như các tài nguyên khác.
- Trang web có thẻ hình đầu cọ mới với 12 hình chính thức. Cọ dùng hình tùy chỉnh sẽ mang theo hình khi chia sẻ.
- Có sẵn 12 hình mặc định: ngôi sao, trái tim, lá, khóm cỏ, vết bắn, cụm mây, lấp lánh, lông cọ, hạt phấn, vòng, giọt mưa và bông tuyết. Bản xem trước hiện hình đó cạnh các nét liền ngang, gợn sóng và dọc vẽ bằng nó.

### Tạo bằng AI: hình đầu cọ
- Thẻ **Trình tạo hiệu ứng** nay là **Tạo bằng AI**, gồm các trang **Hiệu ứng** và **Hình đầu cọ**.
- Ở **Hình đầu cọ**, vẽ hình tùy chỉnh từng điểm ảnh (nút trái tô, nút phải xóa, Độ đậm cho điểm ảnh bán trong suốt, tối đa 64 px mỗi cạnh). Có thể bắt đầu từ ô của hình đang mở hoặc chọn hình đã nhận hay đã lưu để sửa.
- Nhờ bảng AI kiểu "chiếc lá phong nhỏ", AI sẽ vẽ hình và chỉnh khi xem nét mẫu. Hoàn tác trả lại hình trước.
- **Lưu** thêm hình vào danh sách hình tùy chỉnh của Bút chì và Cọ; **Dùng cho Bút chì** áp dụng ngay và **Đăng…** tải lên trang web.

## v1.14.170 (2026-12-22)

### Công cụ Cọ với cọ tự tạo
- Công cụ **Cọ** mới (ở ô Bút chì) vẽ bằng cọ bạn thiết lập: hình đầu cọ, kích thước, khoảng cách và vân (chấm xịt ngẫu nhiên hoặc mẫu Bayer cố định), độ mờ đục và viền mềm.
- Cọ có thể thon ở đầu và cuối nét, đổi kích thước và độ mờ đục theo lực nhấn bút, đổi kích thước theo tốc độ, và làm rung vị trí, kích thước, sắc độ, độ bão hòa, độ sáng. Màu có thể là màu chính, màu phụ, ngẫu nhiên một trong hai hoặc đổi dọc theo nét.
- Có sẵn sáu cọ khởi đầu. **Quản lý cọ…** mở bộ lọc Cọ mới trong Trình quản lý tài nguyên, nơi bạn tạo, nhân bản, đổi tên, nhập và xuất cọ (`.chickxel-brush`) và chia sẻ bằng **Xuất bản trực tuyến**.
- Cửa hàng tài nguyên trên trang web có thẻ Cọ với 26 cọ chính thức (sáu cọ khởi đầu cùng bút kim, bút dạ, phấn, than chì, cọ phun, dither, cọ rải và nhiều nữa), mỗi cọ có ảnh xem trước nét và mô tả ngắn.

![Vẽ nét bằng sáu cọ khởi đầu](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Chống rung, Tô bằng lasso và Làm nhòe
- **Chống rung** (0–10) làm mượt nét của Bút chì, Cọ, Tẩy và các công cụ kéo khác; khi dừng, nét đuổi theo và kết thúc ở chỗ bạn thả tay.
- **Tô bằng lasso** (ở ô Tô màu) tô kín bên trong hình bạn kéo.
- **Làm nhòe** (ở ô Làm sáng/tối) hoạt động như trong Photoshop: lấy màu và kéo theo, càng xa khi cường độ và kích thước lớn, lực nhấn bút làm giảm cường độ. **Đẩy điểm ảnh** di chuyển điểm ảnh mà không tạo màu mới, như liquify.

![Làm nhòe ngang qua bốn sọc màu](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Tô bằng lasso với nút trái và nút phải](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Điểm hình dạng và tay cầm trong đồ thị hoạt ảnh
- Ở chế độ đồ thị, các vòng tròn rỗng nhỏ (điểm hình dạng) nằm trên đường cong giữa các khóa. Kéo một điểm để chỉnh trực tiếp hình dạng đoạn đó; giữ Shift để chỉ di chuyển theo một hướng.
- Bấm vào khóa hoặc điểm hình dạng để hiện tay cầm, rồi kéo đầu tay cầm để đổi độ dốc và độ dài, giống trình chỉnh đường cong của Unity hay Blender. Shift giữ nguyên độ dài, Alt chỉ di chuyển phía đó.
- Tay cầm có thể là tự do, thẳng hàng, đối xứng hoặc (với điểm hình dạng) tự động. Menu con **Tay cầm** của khóa cũng làm mượt, làm phẳng hoặc làm thẳng chúng.
- Bấm chuột phải vào đường cong để chọn **Thêm điểm hình dạng tại đây**, bấm chuột phải vào điểm hình dạng để xóa hoặc khôi phục đoạn đã chỉnh. Xuất sang Unity giữ nguyên hình dạng, xuất sang Godot trải thành một khóa mỗi khung hình.

### Thêm hình dạng đường cong và cuộn dòng thời gian
- Các hình dạng trong menu khóa được chuyển vào menu con **Đường cong**, thêm sáu loại mới: vào, ra và vào-ra bậc ba, lùi rồi vượt, khởi đầu đàn hồi và khởi đầu nảy.
- Con lăn chuột trên vùng khóa giờ cuộn ngang; Shift+con lăn cuộn dọc, Ctrl (Cmd)+con lăn phóng to khung hình, Alt+con lăn phóng to giá trị đồ thị.
- Kéo bằng nút giữa để di chuyển dòng thời gian.

### Không tải lên hình trống
- **Tải lên Thư viện** dừng và báo khi hình trống (mọi điểm ảnh trong suốt hoặc cùng một màu, ở mọi khung hình với GIF), để không vô tình đăng một canvas mới chưa vẽ gì.
- **Xuất bản trực tuyến** báo lỗi khi ảnh xem trước trong danh sách trống. Ảnh xem trước động được chấp nhận nếu có một khung hình hiện nội dung.

### Văn bản tiếng Indonesia, tiếng Việt và tiếng Thái
- Giao diện tiếng Indonesia, tiếng Việt và tiếng Thái giờ hiện đúng bản dịch; trước đây hiện bằng tiếng Anh.

## v1.14.168 (2026-12-07)

### Xuất Unity dùng lại những gì tệp nguồn đã xuất
- Khi xuất hoạt ảnh sang Unity, ứng dụng không còn đóng gói thêm bản sao của hình mà tệp .chickxel nguồn đã xuất: atlas lớp PNG không có engine cũng được dùng (chuyển sang Unity ngay tại chỗ, giữ nguyên guid Unity đã cấp), và PNG thường của tài liệu chỉ có một lớp, một skin cũng vậy.
- Dời pivot trong hoạt ảnh không còn tạo bản sao: đối tượng vẫn dùng sprite nguồn và SpriteRenderer được gắn vào đối tượng con Sprite, dời đúng bằng phần chênh lệch.
- Khi thiếu hình, một cửa sổ cho biết sẽ làm gì với từng tệp nguồn (xuất lại, chuyển sang Unity, thêm lớp và skin, hoặc chỉ tạo mới khi không có gì để dùng) và đối tượng nào sẽ vào atlas riêng của hoạt ảnh, với nút Export to sources được tô nổi.

### Tên tệp tiếng Hàn trên macOS
- Tệp Chickxel lưu và xuất trên macOS giờ dùng tên tiếng Hàn dạng ghép, nên Unity và các công cụ khác không còn hiển thị chữ bị tách rời.
- Lưu lại một tệp cũ cũng sửa tên và tệp .meta của nó.

### Tên hoạt ảnh và dòng xuất
- Hoạt ảnh mới được đặt theo tên tài liệu nguồn thay vì "Lớp 1", cả trong cửa sổ lưu lẫn tên xuất; các dòng xuất còn giữ tên mặc định sẽ theo tên tệp khi lưu.
- Dòng mới trong danh sách xuất của Vẽ và Hoạt ảnh bắt đầu với "tạo cả khi lưu" được bật.

## v1.14.167 (2026-12-07)

### Xuất Unity dùng sprite của tệp nguồn
- Khi xuất hoạt ảnh sang Unity, ứng dụng không còn đóng gói bản sao hình riêng: prefab và clip trỏ tới các sprite lớp mà tệp .chickxel nguồn xuất ra. Nếu chúng bị thiếu hoặc đã cũ, ứng dụng hỏi có thêm bản xuất Unity vào tệp nguồn không (gồm mọi skin, kèm Sprite Library khi có skin) và lưu nó ở đó. Hình không tìm thấy vẫn được đưa vào atlas riêng của hoạt ảnh.

### Xuất hoạt ảnh mượt
- Xuất GIF, APNG, PNG, MP4 và sang tab mới sẽ vẽ giữa các khóa giống phát Mượt trên sân khấu (khoảng 50 khung hình mỗi giây). Tắt Vẽ giữa các khóa để có một hình cho mỗi khung hình của cảnh. Cửa sổ xuất giờ có các thiết lập hình (tỉ lệ, làm mượt cạnh, vẽ giữa các khóa) và phần xem trước của nó cũng phát theo cùng cách.

### Thu phóng và kéo trong khung xem trước
- Cuộn trên khung xem trước Vẽ hoặc khung xem trước Hoạt ảnh để thu phóng quanh con trỏ chuột, và kéo bằng bất kỳ nút chuột nào để di chuyển. Khi đó nút thu phóng hiện Thủ công; chọn Vừa khung hoặc một bội số sẽ căn giữa lại. Nhấp mà không kéo vẫn mở cửa sổ lớn (trái) hoặc menu (phải).

### Xem trước hoạt ảnh luôn phát
- Khung Xem trước phía trên bộ kiểm tra trong tab Hoạt ảnh luôn phát, tách biệt khỏi thanh phát: nó vẽ giống sân khấu (cùng pixel, hiệu ứng và thiết lập Mượt) và có các nút giống khung xem trước Vẽ: phát/tạm dừng với thiết lập lặp, FPS, thu phóng và nền. Chọn hoạt ảnh mà nó hiển thị; cuộn để thu phóng và kéo để di chuyển (nút thu phóng hiện Thủ công, chọn Vừa khung hoặc một bội số sẽ căn giữa lại). Khi bật Phông nền, khung xem trước hiển thị hình phông nền ở cùng vị trí như trên sân khấu, xung quanh là màu nền đã chọn. Có thể thu gọn nó, hoặc hiển thị cạnh sân khấu bằng nút chia ở đầu phải thanh tab tệp (hoặc trên thanh tiêu đề của nó), chia sân khấu làm đôi.

## v1.14.166 (2026-12-06)

### Ảnh thu nhỏ trong danh sách tệp cập nhật ngay theo chỉnh sửa
- Danh sách tệp hiển thị hình hiện tại của tài liệu đang mở ngay sau mỗi lần chỉnh sửa, kể cả chỉnh sửa do AI thực hiện qua MCP, chứ không chỉ sau khi chuyển thẻ.
- Tệp bị thay đổi trên đĩa không còn giữ ảnh thu nhỏ cũ cho đến khi khởi động lại ứng dụng.

### Thêm hình 3D: lăng trụ, chóp n cạnh, khối đa diện đều, viên nang, ống rỗng và bo tròn
- Hình 3D trong Pixel sang 3D có thêm Lăng trụ, Khối đa diện đều, Viên nang và Ống rỗng. Lăng trụ và hình chóp nhận số cạnh từ 3 đến 12 (tam giác, ngũ giác, lục giác, v.v.).
- Khối đa diện đều tạo khối tứ diện, bát diện, thập nhị diện hoặc nhị thập diện lấp đầy hộp hình.
- Bo tròn làm tròn mọi cạnh của hộp hoặc các cạnh bên của lăng trụ; lăng trụ 4 cạnh quay mặt về phía trước trở thành hình chữ nhật bo góc.
- Ống rỗng là hình trụ rỗng có độ dày thành được đặt bằng Ống.

### Trò chuyện AI với khóa API, Ollama, OpenRouter, Grok và DeepSeek (beta)
- Claude, Codex và Gemini cũng có thể chạy bằng khóa API thay vì đăng nhập: dán khóa vào màn hình đăng nhập; khóa chỉ được lưu trên máy tính này và được chuyển cho CLI.
- Các AI mới trong danh sách trò chuyện nói chuyện trực tiếp với API của chúng mà không cần CLI: OpenRouter, Grok (xAI) và DeepSeek bằng khóa API, và Ollama với các mô hình chạy trên máy tính này.
- Chúng dùng cùng công cụ chỉnh sửa như các AI khác; mô hình xử lý công cụ kém có thể không làm được nhiều. DeepSeek không thể xem hình ảnh.
- Có thể xóa các khóa đã lưu trong Trạng thái AI và Cài đặt.
- Khi được yêu cầu tạo hoặc sắp xếp tệp, AI (trò chuyện và kết nối bên ngoài) giờ hướng tới một dự án Chickxel gọn gàng: chuỗi hình là các khung có thẻ, các biến thể cùng kích thước (ô gạch, vũ khí, quái vật) là skin của một lớp.

### AI có thể làm hoạt ảnh: lớp đối tượng 3D và thẻ Hoạt ảnh
- AI (trò chuyện và Kết nối AI bên ngoài) có thể xoay, di chuyển và co giãn lớp đối tượng 3D theo từng khung, điền chuyển động xoay mượt giữa hai khóa, di chuyển điểm xoay và thêm tệp mô hình 3D làm lớp 3D mới.
- AI có thể làm việc trong thẻ Hoạt ảnh: thêm hình, mở tài liệu (lớp 3D trở thành đối tượng 3D) hoặc đối tượng nhóm trống, thay đổi chúng, đặt và xóa nhiều khung khóa cùng lúc kèm easing, thay đổi cài đặt cảnh, xem các khung đã kết xuất và biến kết quả thành thẻ mới.
- AI có thể gom các tệp hình riêng lẻ vào một tài liệu dưới dạng skin của một lớp (mỗi tệp một skin): hình đơn trở thành một khung, sprite sheet được cắt thành các khung (lưới được tìm tự động, hoặc theo kích thước ô hay số lượng cho trước), tệp động giữ nguyên các khung. Canvas được mở rộng và khung được thêm khi cần.
- Hai nhóm công cụ mới trong cài đặt công cụ AI, Lớp đối tượng 3D và Thẻ Hoạt ảnh, có thể tắt như các nhóm khác. Mỗi thay đổi của AI trong thẻ Hoạt ảnh là một bước hoàn tác ở đó.

### Tiếng Indonesia, tiếng Việt và tiếng Thái
- Ứng dụng giờ có thể hiển thị bằng tiếng Indonesia, tiếng Việt và tiếng Thái, nên có cùng 14 ngôn ngữ như trang web. Chọn trong Tùy chọn > Chung > Ngôn ngữ.
- Hiệu ứng do AI tạo cũng được dịch sang các ngôn ngữ này, và danh sách ngôn ngữ của hiệu ứng hiển thị tiếng Bồ Đào Nha là `pt-BR`, mã mà ứng dụng dùng, nên bản dịch tiếng Bồ Đào Nha được đánh dấu là đã xong.

### Chọn, kéo và xóa nhiều đối tượng hoạt ảnh
- Trong danh sách Đối tượng, Ctrl+nhấp thêm hoặc bỏ một đối tượng và Shift+nhấp chọn một dải; kéo hoặc xóa chúng cùng lúc.
- Xóa đối tượng cha giờ cũng xóa các đối tượng con thay vì đưa chúng lên một cấp.
- Nhấn lại một hàng ngay sau khi chọn sẽ bắt đầu kéo thay vì đổi tên; nhấp đúp rồi thả để đổi tên.

### Nhiều hoạt ảnh như đi bộ và tấn công trong một tệp hoạt ảnh
- Chọn và thêm hoạt ảnh ở đầu thanh phát của thẻ Hoạt ảnh, giống clip hoạt ảnh của Unity. Đối tượng và phân cấp được dùng chung; chỉ các khóa khác nhau theo từng hoạt ảnh.
- Menu của nó nhân bản, đổi tên, sắp xếp lại và xóa hoạt ảnh, và đặt việc mỗi hoạt ảnh có lặp trong game engine hay không. Mọi thứ được lưu trong một tệp `.chickxel-anim`.
- Xuất Unity ghi mỗi hoạt ảnh thành một clip dưới dạng state của Animator Controller; xuất Godot đưa từng hoạt ảnh vào AnimationPlayer. Hoạt ảnh đầu tiên trong danh sách được phát mặc định.
- Kéo một tài liệu đang mở vào sân khấu giờ đặt tâm của nó dưới con trỏ chuột, giống như khi kéo tệp.

### Bật và tắt đối tượng hoạt ảnh bằng hộp kiểm, đặt khóa theo từng khung
- Mỗi hàng trong danh sách Đối tượng giờ bắt đầu bằng một hộp kiểm, giống bật hoặc tắt GameObject trong Unity. Bỏ chọn sẽ ẩn đối tượng và các đối tượng con.
- Thay đổi hộp kiểm đặt một khóa tại khung hiện tại, nên đối tượng có thể xuất hiện và biến mất trong hoạt ảnh. Dòng thời gian hiển thị điều này thành hàng Hiển thị chuyển đổi đúng tại các khóa.
- Xuất Unity ghi nó thành đường cong GameObject active (m_IsActive); xuất Godot thành track visible.

### Xuất hoạt ảnh (GIF, APNG, PNG, MP4), gom nhóm trong danh sách tệp và tải lên thư viện
- Xuất… ở cuối thẻ Hoạt ảnh ghi từng hoạt ảnh thành GIF, APNG, PNG theo từng khung hoặc MP4 (cần ffmpeg). Tệp được đặt tên `{tên tệp}@{hoạt ảnh}` và mặc định nằm cạnh tệp hoạt ảnh.
- Tệp `.chickxel-anim` giờ hiển thị trong danh sách tệp với ảnh thu nhỏ của khung đầu tiên, các tệp đã xuất được gom nhóm bên dưới. Nhấp vào một tệp sẽ mở nó trong thẻ Hoạt ảnh (Tệp > Mở cũng được).
- Tải lên Thư viện khi thẻ Hoạt ảnh đang hiển thị sẽ kết xuất hoạt ảnh đã chọn và tải lên dưới dạng GIF hoặc PNG.

### Chọn skin cho đối tượng hoạt ảnh
- Lớp có skin giờ hiển thị tên skin hiện tại ở bên phải hàng của nó trong danh sách Đối tượng; nhấp vào để chuyển sang skin khác.
- Mọi skin được đưa vào với cùng kích thước và điểm xoay, nên khi chuyển đổi đối tượng vẫn giữ nguyên vị trí, và chúng được lưu trong tệp hoạt ảnh.

### Nhấp đúp trong danh sách tệp của thẻ Hoạt ảnh mở tệp trong Vẽ
- Nhấp đúp vào một hình trong danh sách tệp của thẻ Hoạt ảnh giờ chuyển sang màn hình Vẽ và mở nó. Để thêm làm đối tượng, kéo nó vào sân khấu hoặc dùng Thêm hình ảnh.
- Tệp hoạt ảnh (.chickxel-anim) vẫn mở trong thẻ Hoạt ảnh khi nhấp đúp.

### Thu gọn ngăn tệp của thẻ Hoạt ảnh
- Nút thư mục ở đầu thanh công cụ của thẻ Hoạt ảnh thu gọn và mở rộng ngăn Tệp và Tài liệu đang mở bên trái, giống ngăn tệp của màn hình Vẽ. Lần sau ngăn vẫn được thu gọn.

### Sao chép, cắt và dán đối tượng hoạt ảnh
- Trong danh sách Đối tượng, Ctrl+C, Ctrl+X và Ctrl+V sao chép và dán các đối tượng đã chọn cùng với đối tượng con (cũng có trong menu chuột phải). Có thể dán chúng vào tệp hoạt ảnh khác.
- Nhân bản (Ctrl+D) giờ cũng sao chép đối tượng con và hoạt động trên nhiều đối tượng đã chọn cùng lúc.
- Có thể sao chép (Ctrl+C), cắt (Ctrl+X) khung hình chính đã chọn và dán (Ctrl+V) vào khung hình hiện tại, giữ nguyên khoảng cách, giá trị và kiểu chuyển; khóa của một đối tượng được dán vào đối tượng đang chọn. Cũng có trong menu chuột phải của khóa.

### Sửa trong Vẽ cho đối tượng hoạt ảnh
- Nhấp chuột phải vào đối tượng và chọn Sửa trong Vẽ để chuyển sang màn hình Vẽ, mở tệp hoặc tài liệu đang mở mà nó đến từ đó và chọn lớp cùng tên.
- Nếu không tìm thấy nguồn, hình của nó được mở thành thẻ tài liệu mới.

### Phát hình hoạt ảnh bắt đầu từ thẻ đầu tiên và được giữ sau khi xóa khóa
- Tài liệu có thẻ được thêm vào thẻ Hoạt ảnh giờ ban đầu chỉ phát thẻ đầu tiên. Không có thẻ thì phát tất cả các khung như trước.
- Xóa tất cả khóa phát trong nhóm Hoạt ảnh của trình kiểm tra giờ giữ nguyên những gì đang phát (thẻ, khung, phạm vi, lặp và tốc độ), giống như xóa khóa vị trí vẫn giữ vị trí.

### Một cửa sổ xuất cho hoạt ảnh (Ctrl+E)
- Trong thẻ Hoạt ảnh, Ctrl+E hoặc Xuất… ở cuối chọn GIF, APNG, PNG theo từng khung, MP4, Unity hoặc Godot trong một cửa sổ. Các nút Unity và Godot riêng đã được chuyển vào đó.

### Nút Hoạt ảnh trong ngăn nhập của Hoạt ảnh
- Ngăn nhập bên trái thẻ Hoạt ảnh có nút Hoạt ảnh mới chỉ hiển thị tệp hoạt ảnh (.chickxel-anim). Nhấp đúp vào một tệp để mở.

### Hiệu ứng của lớp cha trong Hoạt ảnh trông giống như trong Vẽ
- Hiệu ứng trên lớp cha được đặt Kết hợp với lớp con (ví dụ đường viền quanh nhân vật) được chia cho các bộ phận khi đưa vào Hoạt ảnh, như thể mỗi bộ phận được vẽ cùng nó: điểm ảnh bị hiệu ứng thay đổi thuộc về bộ phận được vẽ ở đó, và điểm ảnh mới quanh hình (đường viền, bóng đổ) thuộc về bộ phận gần nhất. Nhân vật trông giống như trong Vẽ, và xoay một bộ phận sẽ mang theo phần đường viền của riêng nó.
- Áp dụng vĩnh viễn giờ cũng hoạt động với hiệu ứng Kết hợp với lớp con. Các điểm ảnh thay đổi được chia cho các lớp con theo cùng cách (bộ phận được mở rộng cho vừa).
- Độ mờ đục của lớp được đưa vào thành độ mờ đục của đối tượng thay vì được nung vào hình, nên lớp cha cũng làm mờ các lớp con.

### Hiệu ứng hoạt ảnh: vệt chém
- Nút hiệu ứng mới bên dưới nút tệp trên thanh công cụ Hoạt ảnh mở danh sách Hiệu ứng hoạt ảnh ở cột trái, giống danh sách hiệu ứng của Vẽ: một mình thì chiếm cả cột, cùng với tệp thì chia cột thành trên và dưới. Mỗi hiệu ứng có bản xem trước chuyển động và có ô tìm kiếm. Kéo hiệu ứng vào hàng đối tượng trên dòng thời gian (bắt đầu tại khung đó) hoặc vào đối tượng trên sân khấu; nhấp đúp sẽ thêm nó vào đối tượng đã chọn.
- Vệt chém vẽ một hình lưỡi liềm ở nơi vũ khí quét qua. Mặc định nó được vẽ mượt ở độ phân giải màn hình: viền ngoài sáng và phần trong trong suốt mờ dần. Với Tô theo điểm ảnh của hình, cùng diện mạo đó được chuyển thành pixel art trên lưới điểm ảnh của hình: độ sáng của mỗi điểm ảnh trở thành một trong ba tông (viền, sáng, màu dải) và phần trong trong suốt giữ ba mức độ mờ đục (35, 65, 100%), các điểm ảnh lẻ loi bị loại bỏ. Màu dải có thể là màu đặc hoặc chuyển sắc, giống màu hiệu ứng của Vẽ: chuyển sắc chạy từ đầu vệt đến đuôi, hoặc, như một màu thay đổi theo thời gian, thay đổi khi hiệu ứng phát: mép mới nhất sáng, phần cũ mỏng dần, được dither và mờ đi vài khung sau khi hiệu ứng kết thúc. Điểm ảnh xa điểm xoay của đối tượng nhất được lấy làm đầu mũi, vì vậy hãy đặt điểm xoay ở chuôi.
- AI có thể quản lý các hoạt ảnh của thẻ Hoạt ảnh (mới, chọn, đổi tên, lặp, xóa) và đặt một chuyển động khác vào hoạt ảnh có tên riêng thay vì nối thêm khóa sau hoạt ảnh hiện tại.
- Cửa sổ trò chuyện AI: khi cửa sổ hẹp, các nút Hình ảnh, Đính kèm canvas, Bảng phác thảo và Chỉ tệp hiện tại thu nhỏ lại (biểu tượng vẫn còn, tên được rút gọn; di chuột để xem tên đầy đủ và mô tả), và Gửi luôn hiển thị đầy đủ.
- Thẻ Hoạt ảnh không còn được đánh dấu beta; thay vào đó Hiệu ứng hoạt ảnh được đánh dấu beta.
- Hiệu ứng hiển thị thành thanh trên dòng thời gian: kéo để di chuyển, kéo hai đầu để kéo dài, nhấp chuột phải hoặc Delete để xóa. Cài đặt của hiệu ứng (khung, màu, độ dài vệt, điểm bắt đầu dải, dither, ở phía trước) xuất hiện ở đầu trình kiểm tra. Mỗi hoạt ảnh giữ hiệu ứng riêng, và chúng được vẽ vào bản xuất GIF, video và hình ảnh.

### Dòng thời gian hoạt ảnh: hàng Tất cả và dấu khóa
- Hàng trên cùng của dòng thời gian, Tất cả, gom các khóa của mọi đối tượng theo từng khung. Nhấp vào một khóa ở đó để chọn (và kéo) mọi khóa tại khung đó, hoặc nhấp vào tên để chọn tất cả khóa.
- Các khung có bất kỳ khóa nào sẽ có một dấu nhỏ bên dưới số khung.

### Hoạt ảnh mở lại đúng chỗ bạn đã dừng
- Tệp hoạt ảnh mở trong các thẻ phía trên sân khấu, giống tài liệu trong Vẽ. Mới và Mở thêm một thẻ, và mỗi thẻ giữ lịch sử hoàn tác, vùng chọn và khung riêng.
- Các tệp hoạt ảnh đang mở trong thẻ Hoạt ảnh sẽ mở lại vào lần khởi động Chickxel tiếp theo, với cùng thẻ được chọn.
- Phông nền và các nút bắt dính đã chuyển lên thanh trên cùng, cạnh nút AI (chúng vẫn ở phía trên sân khấu khi Hoạt ảnh ở cửa sổ riêng).
- Mở một tệp hoạt ảnh sẽ đưa vào ngay các thay đổi từ tài liệu liên kết (hiệu ứng mới, v.v.), thay vì chỉ sau khi ghé qua Vẽ.

### Hiệu ứng thêm vào lớp có lớp con cũng bao phủ các lớp con
- Hiệu ứng thêm vào lớp có lớp con (ví dụ một nhân vật) giờ áp dụng ngay từ đầu cho hình kết hợp với các lớp con, nên đường viền trên lớp cha bao quanh toàn bộ nhân vật.
- Cài đặt hiệu ứng trong Cài đặt công cụ giờ có Áp dụng cho (Chỉ lớp này · Kết hợp với lớp con), nên bạn có thể đổi mà không cần mở cửa sổ Hiệu ứng.

### Cài đặt của hiệu ứng được chọn trên dòng thời gian xuất hiện phía trên cài đặt công cụ
- Chọn một hiệu ứng trên dòng thời gian giờ hiển thị cài đặt của nó ở đầu bảng Cài đặt công cụ, nên bạn không phải cuộn xuống để tìm.

### Đối tượng hoạt ảnh vẫn liên kết với tài liệu nguồn
- Thay đổi hình hoặc điểm xoay của một lớp trong Vẽ giờ hiển thị ngay trên các đối tượng hoạt ảnh lấy từ tài liệu đó (không cần kéo vào lại). Điểm xoay bị di chuyển vẫn giữ hình ở nguyên chỗ.
- Thay đổi điểm xoay trong Hoạt ảnh cũng thay đổi điểm xoay của lớp đó (tài liệu chưa mở sẽ được mở trong một thẻ Vẽ; bạn tự lưu nó).

### Xuất hoạt ảnh dùng danh sách xuất, giống Vẽ
- Cửa sổ Xuất hoạt ảnh (Ctrl+E) giờ giống của Vẽ: danh sách xuất bên trái, định dạng, tên, vị trí và các hoạt ảnh ở giữa, và bản xem trước đang phát bên phải.
- Danh sách được lưu trong tệp hoạt ảnh, và các hàng có hộp được đánh dấu sẽ được tạo lại mỗi lần bạn lưu (Ctrl+S).

### Tách dòng thời gian hoạt ảnh ra cửa sổ riêng
- Nút Tách ra ở đầu bên phải thanh phát Hoạt ảnh chuyển thanh phát và dòng thời gian sang cửa sổ riêng để bạn có thể phóng to chúng (sân khấu chiếm toàn bộ bảng giữa). Đóng cửa sổ để đưa chúng về chỗ cũ.

### Xem trước skin cũng có trong thẻ Hoạt ảnh
- Chip skin của đối tượng hoạt ảnh giờ mở cùng menu với chip skin của dòng thời gian. Khi bật Hiển thị dạng xem trước, mỗi skin là một thẻ hình để chọn (hai nơi dùng chung cài đặt này).

### Nút phản hồi ngay cú nhấp đầu tiên khi danh sách thả xuống đang mở
- Khi danh sách thả xuống hoặc danh sách gợi ý tên đang mở, nhấp vào nút khác chỉ đóng danh sách mà không làm gì khác, nên phải nhấp lần hai. Giờ cú nhấp vừa đóng danh sách vừa nhấn nút.
- Bản sửa tương tự áp dụng cho bong bóng thời gian của thẻ Hoạt ảnh, bong bóng hình ảnh của trò chuyện AI và menu ô gạch và ô gạch tự động trong bảng tileset.

### Thêm hình từ trò chuyện AI hoặc Pixel hóa sẽ chuyển sang thẻ Vẽ
- Thêm thành lớp mới trong trò chuyện AI và Áp dụng trong Pixel hóa giờ chuyển sang thẻ Vẽ khi đang hiển thị thẻ khác, nên chế độ biến đổi cho hình được thêm xuất hiện ngay trên màn hình.
- Khi không có gì đang mở, hình được mở thành tài liệu mới trong thẻ Vẽ theo cùng cách.

### Tên thẻ đầy đủ khi di chuột trên dòng thời gian
- Khi tên thẻ không vừa trong ô của nó trên dải thẻ của dòng thời gian, di chuột lên thẻ sẽ hiện tên đầy đủ trong chú giải.
- Tên vừa ô không hiện chú giải, và nhấn vào thẻ sẽ ẩn chú giải cho đến khi chuột di chuyển lại.

### Phát lặp các khung đã chọn
- Khi chọn từ hai tiêu đề khung trở lên trên dòng thời gian (kéo, Shift+nhấp hoặc Ctrl+nhấp), việc phát chỉ lặp các khung đó; các khung không liền nhau được phát theo thứ tự.
- Thẻ đã chọn vẫn được ưu tiên, với hướng phát và cài đặt phát một lần của nó. Chọn cel hoặc lớp, hoặc một khung duy nhất, sẽ phát lại tất cả các khung.
- Thay đổi vùng chọn khi đang phát sẽ cập nhật vòng lặp ngay lập tức.

### Cài đặt phát xem trước: phát một lần, số lần cố định, tạm dừng ở cuối
- Mũi tên cạnh nút phát của bản xem trước mở cài đặt phát. Mặc định vẫn là lặp vô hạn.
- Phát một lần phát một lượt từ khung đầu tiên mỗi lần nhấn rồi dừng; Số lần cố định phát đúng số lượt đó.
- Tạm dừng (ms) dưới Sau khung cuối hiển thị khung cuối lâu thêm khoảng thời gian đó trước khi quay về đầu. Cài đặt được lưu cùng ứng dụng.

## v1.14.165 (2026-12-05)

### Hiệu ứng script có thể xoay và co giãn lớp đối tượng 3D
- Hiệu ứng script có thể khai báo `transform(t, ctx, s)` để thay đổi góc xoay, tỉ lệ và vị trí của lớp đối tượng 3D theo từng khung hình; mô hình được vẽ lại với tư thế đó trước các hiệu ứng khác, nên đối tượng 3D xoay hay co giãn nhịp nhàng không cần khóa.
- Trên các lớp khác, cùng hiệu ứng đó coi hình ảnh như một tấm thẻ phẳng: tỉ lệ X/Y và góc xoay được áp dụng quanh tâm xoay (xoay quanh trục Y sẽ ép dẹt và lật ngược hình), còn vị trí và tỉ lệ Z bị bỏ qua.
- Hiệu ứng có `transform` không cần `render`, và luôn được gắn thẻ `3d` khi xuất bản. Hướng dẫn hiệu ứng AI và tính năng gợi ý mã đã biết hàm mới này.
- Bản xem trước của hiệu ứng có `transform` (trình chỉnh sửa hiệu ứng, hộp hiệu ứng, gói) sẽ xoay một chú gà 3D: gà xem trước không có viền nâu, được làm tròn và có độ sâu bằng chiều rộng, nên bạn thấy được hai bên khi nó xoay.

### Tay cầm co giãn trong chế độ biến đổi
- Biến đổi cel và Biến đổi toàn bộ lớp giờ hiển thị cùng các tay cầm như công cụ co giãn trên sân khấu hoạt ảnh thay cho dấu tâm xoay: các ô vuông ở đầu thanh X màu đỏ và thanh Y màu xanh lá, cùng một ô vuông trắng ở giữa.
- Kéo ô vuông X hoặc Y để chỉ co giãn trục đó (giữ Shift để co giãn cả hai), hoặc kéo ô vuông giữa để co giãn đều.
- Di chuyển tâm xoay bằng cách giữ Alt và kéo ô vuông giữa; nhấp đúp vào ô vuông giữa để đặt lại.

### Đổi kích thước canvas của lớp 3D vẫn giữ kích thước đối tượng
- Khi chọn một lớp đối tượng 3D, việc thay đổi khung của nó bằng Kích thước canvas (Ctrl+Alt+C) giờ hoạt động giống như trên các lớp khác.
- Chỉ nới rộng hoặc thu hẹp lề sẽ giữ nguyên kích thước pixel và vị trí của đối tượng; kéo giãn hoặc thu nhỏ cả hình ảnh sẽ làm đối tượng to hơn hoặc nhỏ hơn theo cùng tỉ lệ.
- Trước đây, phóng to khung khiến mô hình to lên theo.

### Hiệu ứng AI luôn được dịch sang mọi ngôn ngữ của ứng dụng
- Khi AI viết hoặc chỉnh sửa hiệu ứng, giờ nó luôn thêm tên, mô tả và nhãn cài đặt bằng mọi ngôn ngữ của ứng dụng, không chỉ tiếng Anh.
- Các hiệu ứng tích hợp sẵn, bộ bút hình dạng và dải màu, cùng các gói chính thức trong cửa hàng tài nguyên trực tuyến, giờ hiển thị tên, mô tả và tên cài đặt bằng mọi ngôn ngữ của ứng dụng.
- Khi AI viết hoặc kiểm tra hiệu ứng, nó được cho biết những ngôn ngữ nào còn thiếu, và bước kiểm tra sẽ thất bại cho đến khi mọi ngôn ngữ của ứng dụng được điền đầy đủ.

### Hiệu ứng đi theo đường dẫn hoạt động trên lớp 3D và lớp bộ phận
- Trên lớp bộ phận hoặc lớp đối tượng 3D, hiệu ứng đọc một lớp khác (như Đi theo đường dẫn) giờ nhìn thấy và vẽ trên toàn bộ canvas như trên lớp thường, thay vì chỉ trong khung của lớp đó cộng với lề.

### Trình kiểm tra hoạt ảnh hiển thị giá trị cục bộ hoặc toàn cục
- Các nhóm Vị trí, Góc xoay và Tỉ lệ/Độ mờ đục trong Trình kiểm tra hoạt ảnh đều có nút Cục bộ/Toàn cục ở trên cùng. Toàn cục hiển thị và chỉnh sửa giá trị trong không gian cảnh, bao gồm vị trí, góc xoay, tỉ lệ và độ mờ đục của đối tượng cha; Cục bộ hiển thị giá trị tương đối so với đối tượng cha như trước.
- Khóa vẫn lưu giá trị tương đối so với đối tượng cha. Khi đối tượng cha bị xoay, chỉnh sửa một trục toàn cục có thể làm thay đổi cả các trục cục bộ khác.
- Ô nhập lượng cộng thêm và nút cộng bên cạnh mỗi giá trị vị trí và góc xoay đã được gỡ bỏ.

### Hoạt ảnh mới bắt đầu không có phối cảnh
- Cảnh hoạt ảnh mới bắt đầu với Phối cảnh của camera bị tắt, nên Z chỉ quyết định thứ tự vẽ. Bật nó trong nhóm Cảnh.
- Hoạt ảnh đã lưu giữ nguyên cài đặt lúc được lưu.

### Nút xuất sang game engine ở thanh dưới cùng
- Unity… và Godot… giờ nằm ở đầu bên phải thanh dưới cùng của Hoạt ảnh thay vì trong nhóm riêng của trình kiểm tra.
- Di chuột lên một trong hai nút để xem nội dung được xuất.

### Kết xuất thành ảnh giữ pixel tỉ lệ 1:1
- Hoạt ảnh mới kết xuất ở tỉ lệ 1, nên hình ảnh ở tỉ lệ 1 giữ nguyên kích thước pixel gốc. Trước đây mặc định là tỉ lệ 4.
- Hình ảnh không bị xoay sẽ nằm đúng trên pixel nguyên khi kết xuất, nên hình đặt giữa các pixel không còn bị nhòe hay làm ảnh lớn thêm một pixel.
- 'Làm mịn cạnh' giờ tắt với hoạt ảnh mới, nên hình được kết xuất giữ pixel sắc nét, không có cạnh bán trong suốt.
