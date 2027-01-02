# Các thay đổi

Tệp này là bản dịch của CHANGELOG.md (bản gốc tiếng Anh) và dùng cùng các tiêu đề phiên bản.

## v1.14.182 (2027-01-02)

### Gợi ý kích thước canvas và biến đổi ngay trên canvas
- Khi bạn đổi kích thước canvas hoặc biến đổi, gợi ý hiện ở góc dưới bên trái canvas: kéo tay cầm thì hình vẽ giãn theo, kéo bằng chuột phải thì chỉ đổi kích thước.
- Khi đang chọn điểm ảnh, phím tắt đổi kích thước và xoay hiện ở cùng chỗ: Ctrl+T cho vùng chọn và Alt+Shift+C cho vùng chọn ở mọi khung hình. Phím tắt bạn đã đổi được hiện đúng như đã đặt.

### Thêm cách mở kích thước canvas
- Có thêm nút **Kích thước canvas** và **Biến đổi toàn bộ lớp** ở cuối thanh công cụ bên trái. Chúng chỉ hiện khi cửa sổ đủ cao.
- Bạn cũng có thể chọn **Kích thước canvas…** từ menu chuột phải của hình xem trước và thẻ tài liệu.

### Công cụ Vùng nay có tên Hitbox
- Công cụ, cửa sổ và menu đều đổi tên thành **Hitbox**. Cách dùng, phím tắt và các tệp đã lưu vẫn như cũ.
- Hướng dẫn sử dụng cũng dùng tên mới và có thêm hình một khung hình tấn công.

## v1.14.181 (2027-01-02)

### Gắn xương và cho chuyển động bằng cách nhờ AI
- Hãy nhờ trong khung trò chuyện AI, ví dụ "Gắn xương cho nhân vật này rồi tạo hoạt ảnh đi bộ và chạy", AI sẽ gắn xương vào một hình nhìn ngang và tạo hoạt ảnh đứng yên, đi bộ và chạy trong một tài liệu mới. Hình gốc không thay đổi.
- Trước khi tạo hoạt ảnh, AI có thể xem xương và các khung hình dưới dạng ảnh, rồi sửa các phần bị chia sai và khớp bị lệch.
- Tính năng này vẫn đang được hoàn thiện nên tên của nó nay có nhãn beta: **Chỉnh sửa > Gắn xương và cho chuyển động (beta)…**

## v1.14.180 (2027-01-02)

### Gắn xương cho một hình nhìn nghiêng và cho đi bộ, chạy
- **Chỉnh sửa > Gắn xương và cho chuyển động…** tìm thân, đuôi, tay, chân và xương trong một hình nhìn nghiêng rồi tạo chuyển động bạn chọn (Đứng yên, Đi bộ hoặc Chạy) thành tài liệu mới. Khi bật **Tạo cả ba**, cả ba được tạo nối tiếp trong một tài liệu với thẻ `idle`, `walk` và `run`, thử ngay được trong Thử chuyển động.
- Tự nhận ra nhân vật bốn chân hay hai chân và đang nhìn về phía nào; nếu chân phía xa chưa vẽ, nó chép chân phía gần và làm tối đi. Kéo khớp hoặc tô bộ phận để sửa kết quả.
- Di chuyển đúng các pixel gốc mà không tạo màu mới, và chân đang chạm đất không bị trượt. Kết quả kiểm tra cho thấy trượt, lơ lửng, đứt đoạn và tốc độ di chuyển nhân vật trong game (px mỗi giây).

![Đi bộ và chạy làm từ chú gà con nhìn nghiêng](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Chuyển động có sẵn và sheet theo hướng khi nhập mô hình 3D
- Nút **Chuyển động** trong cửa sổ nhập gắn các chuyển động có sẵn như đi bộ, chạy, tấn công vào mô hình có bộ xương hình người, kể cả khi tên xương khác. Nếu chưa có mô hình thì bắt đầu bằng ma-nơ-canh.
- **Số hướng** (1–16) kết xuất cùng một chuyển động từ nhiều hướng, mỗi hướng một thẻ (`walk_down`, `walk_left` …), và sheet được xuất mỗi hướng một hàng. Thêm thiết lập sẵn **Sheet đi bộ 8 hướng, 64 px**.
- **Tại chỗ** giữ các chuyển động tiến về phía trước ở yên một chỗ, và **Số khung cố định** chia đều một chu kỳ thành số khung đó, không lặp lại khung đầu ở cuối.

![Ma-nơ-canh đi bộ 8 hướng](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### Hướng dẫn có phần tính năng mới và danh sách hiệu ứng, cọ chính thức của cửa hàng
- Hướng dẫn (trang web và F1) nay giải thích Gắn xương và cho chuyển động, chuyển động 3D có sẵn và sheet theo hướng, đồng thời liệt kê hiệu ứng và cọ chính thức trong cửa hàng, kèm hình và ảnh động mới.
- Chữ trong hướng dẫn hiện cùng biểu tượng với nút của ứng dụng, cùng màu, nên dễ tìm các nút không có chữ.

### Các sửa lỗi và cải tiến khác
- Tên nút và menu được chỉnh lại ở nhiều ngôn ngữ.
- Đầu khung AI trong Xưởng chế tạo, Mô hình 3D và VFX nay có hai dòng, nên tiêu đề không còn đè lên ô chọn AI và mô hình.
- Chú thích trong mã khởi đầu của script mới nay theo ngôn ngữ giao diện.
- Cửa sổ trạng thái AI không còn che mất các hàng dưới khi có bốn thẻ CLI; giờ chỉ danh sách thẻ cuộn.
- Lời nhắc cài Antigravity không còn lặp lại từ đứng trước tên tài khoản (ở một số ngôn ngữ).

## v1.14.179 (2027-01-02)

### Google Antigravity trong danh sách AI (beta)
- Chọn **Antigravity (beta)** trong danh sách AI để vẽ và chỉnh sửa bằng tài khoản Google của bạn (miễn phí hoặc gói như Google AI Pro, Ultra). Không cần khóa API.
- Tính năng này dùng Antigravity CLI (`agy`) được cài trên máy tính của bạn. Nếu chưa có, cửa sổ trò chuyện sẽ giúp bạn cài đặt và đăng nhập.
- Chọn mô hình (Gemini, Claude và các mô hình khác mà tài khoản có) cùng mức suy nghĩ. Vòng tròn ở trên cho biết bạn đã dùng bao nhiêu hạn mức của gói.
- AI này chỉ dùng được công cụ của Chickxel và tìm kiếm web khi bạn yêu cầu. Nó không thể đụng đến tệp của bạn hay chạy lệnh, và cài đặt cùng lịch sử Antigravity của riêng bạn vẫn tách biệt.

### 20 hiệu ứng chính thức mới trong cửa hàng
- Cửa hàng trực tuyến có 20 hiệu ứng script chính thức mới: Sao choáng váng, Ngủ khò Zzz, Biểu cảm bật lên, Hào quang hồi máu, Tia lửa va chạm, Khói bụp hoạt hình, Bụi tiếp đất, Vệt tốc độ, Bong bóng khiên, Vòng phép thuật, Hồn lìa khỏi xác, Biển hiệu neon, Sắp xếp điểm ảnh, Làm mờ chuyển động, Bảng màu cổ điển, Chu kỳ ngày đêm, Viền nét đứt chạy, Đồng hồ hồi chiêu, Dây leo mọc và Lội nước.
- Mỗi hiệu ứng có thiết lập riêng (vị trí, kích thước, tốc độ và màu có thể đổi thành dải chuyển màu), cùng tên, mô tả và tên thiết lập bằng mọi ngôn ngữ của ứng dụng.
- Có thể cài và dùng cả ở phiên bản trước.

![Những chú gà con mang hiệu ứng chính thức của cửa hàng](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Hiệu ứng script dùng bảng số chạy nhanh hơn
- Hiệu ứng script lưu số trong literal mảng, như bảng màu ở đầu (`const PALETTE = [0x1d2b53, …]`) hay `[x, y, -1]` trong `render`, giờ chạy trên đường nhanh thay cho trình thông dịch chậm hơn, kết quả vẫn như cũ.
- Các hiệu ứng như Bảng màu cổ điển, Biểu cảm bật lên và Sao choáng váng vẽ nhanh hơn 30 đến 300 lần.

## v1.14.178 (2027-01-01)

### Kéo lớp lồng nhau ra khỏi nhóm
- Kéo một lớp xuống quá cuối nhóm của nó, hoặc lên trên nhóm, giờ sẽ đưa lớp ra khỏi nhóm; kéo tiếp sẽ ra thêm nhiều cấp.
- Kéo sang trái vẫn đưa ra một cấp, và giờ tiếp tục khi con trỏ còn ở ngoài khối của từng lớp cha.

![Kéo một lớp ra khỏi nhóm](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### Nút **Sửa hình ảnh** dưới ảnh chụp trong trò chuyện AI
- Ảnh chụp canvas và hình đã xong trong trò chuyện AI giờ có nút **Sửa hình ảnh** bên cạnh Chèn hình ảnh.
- Nút này mở hình để đánh dấu: vẽ lên hoặc thêm bình luận, rồi nhờ AI sửa những phần đó (giống như bấm vào hình).

![Sửa hình đã xong trong trò chuyện AI](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### Hướng dẫn F1 bằng tiếng Indonesia, tiếng Việt và tiếng Thái, nội dung được cập nhật
- Hướng dẫn F1 và hướng dẫn trên trang web giờ có cả tiếng Indonesia, tiếng Việt và tiếng Thái.
- Trang mới và được cập nhật: chương VFX, vùng, chế độ hòa trộn và cắt lớp, khôi phục, tệp Aseprite và PSD, timelapse, màu chỉ mục, xuất hàng loạt, terminal và CLI, bộ cọ và bút hình.
- Nhấn F1 ở công cụ vùng và Trình quản lý tài nguyên sẽ mở đúng trang.

### Cọ đã nhận hiện trong danh sách cọ
- Cọ nhận từ cửa hàng không còn để danh sách cọ trống khi tải xong sau lúc mở bảng.

## v1.14.177 (2026-12-30)

### Dùng Chickxel trong terminal bằng lệnh `chickxel`
- Sau khi mở Chickxel một lần, lệnh `chickxel` dùng được trong terminal mới (PowerShell, cmd, terminal macOS và Linux), kể cả với ứng dụng tải về dạng ZIP.
- Chỉ gõ `chickxel` sẽ mở màn hình terminal: chú gà con và logo, các lệnh bắt đầu, liên kết tới trang web, Discord, GitHub và cửa hàng tài nguyên, cùng ô nhập ở dưới.
- `/export` và `/pixelate` hỏi tệp và định dạng từng bước. `/help` hiện mọi lệnh theo nhóm, còn `/help call` hiện cách dùng đầy đủ của một lệnh.
- Chữ hiển thị theo ngôn ngữ đã chọn trong Chickxel.

![Màn hình bắt đầu của Chickxel trong terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### Xem và sửa dự án và VFX mà không cần cửa sổ
- `chickxel call <tệp> <công cụ>` chạy bất kỳ công cụ nào trong 87 công cụ chỉnh sửa của trò chuyện AI và MCP mà không cần cửa sổ: vẽ và tô, lớp và khung hình, hiệu ứng, tilemap, preset và bộ phát VFX. Thay đổi được lưu.
- `chickxel batch` chạy nhiều công cụ theo thứ tự và lưu một lần; nếu một công cụ lỗi thì không lưu gì. `chickxel view` vẽ hình, các khung hình hoặc bản xem trước VFX trong terminal bằng khối.
- Các tác nhân AI như Claude Code hay Codex có thể xem trạng thái hiện tại và sửa mà không cần mở Chickxel. `chickxel tools` liệt kê công cụ và tham số, còn `--json` trả kết quả dạng JSON.
- Đích có thể là dự án .chickxel, ảnh như PNG (lưu bên cạnh thành .chickxel), tệp JSON VFX và VFX của bạn (`vfx:<tên>`, liệt kê bằng `chickxel vfx-list`). `chickxel new` tạo dự án trống.

## v1.14.176 (2026-12-28)

### VFX: tạo hiệu ứng hạt cho game engine
- Trang **VFX** mới của thẻ Xưởng chế tạo (ngay sau Hiệu ứng) tạo hiệu ứng game (nổ, trúng đòn, chém, lửa, hồi máu, hào quang, thời tiết …) từ các bộ phát, giống hệ thống hạt của Unity và Godot, và phát trực tiếp trong khi bạn đổi giá trị.
- Mỗi bộ phát có phần phát (tốc độ phát, phát loạt, độ trễ), thời gian sống, hình dạng sinh, hướng và tốc độ, trọng lực và các lực khác, lực cản, nhiễu, xoay, kích thước và màu theo thời gian sống, hình của hạt (hình có sẵn, lớp hiện tại, khung hình của tài liệu hoặc PNG, có hoạt ảnh khung hình), phát sáng kiểu cộng, vệt và bộ phát phụ.
- **Xuất** ghi tài nguyên gốc của engine: prefab Unity với một Particle System cho mỗi bộ phát, cảnh Godot 4 với các nút GPUParticles2D, hoặc sprite sheet đã nướng. Xuất lại vẫn giữ các tham chiếu của tệp.
- 30 hiệu ứng mặc định (nổ, tia lửa trúng đòn, lửa, hồi máu, mưa, tuyết …) có sẵn dưới dạng VFX đã nhận trong danh sách VFX, ô VFX của thẻ Hoạt ảnh và Trình quản lý tài nguyên. Sửa một hiệu ứng sẽ lưu bản sao của riêng bạn; **Khôi phục VFX mặc định** trong Trình quản lý tài nguyên đưa lại những cái đã xóa. Ngoài ra còn có ô AI tạo và chỉnh hiệu ứng trong khi xem bản xem trước.
- VFX là tài nguyên: chúng hiện trong Trình quản lý tài nguyên và có thể chia sẻ dưới dạng tệp hoặc đăng lên cửa hàng trực tuyến.
- Mở một VFX từ Trình quản lý tài nguyên hoặc thẻ Hoạt ảnh sẽ đưa bạn tới trang đó. Tách thẻ Xưởng chế tạo ra cửa sổ riêng sẽ mang theo trang VFX, kèm nút AI riêng.

![Trang VFX của thẻ Xưởng chế tạo](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Vệt, hiệu ứng chuyển động và bóng mờ
- Bộ phát **Dải** mới vẽ đường đi của hiệu ứng (đường vung kiếm, vệt lướt); **Phát theo quãng đường** phát khi hiệu ứng di chuyển (bụi khi chạy, tia lửa bước chân); họa tiết **Đối tượng (bóng mờ)** tạo bóng mờ của đối tượng mà hiệu ứng được gắn vào.
- Bản xem trước VFX có thể di chuyển hiệu ứng theo đường vung, lướt, vòng tròn hoặc đi bộ để thấy các hiệu ứng này mà không cần kéo; các VFX mặc định Vệt kiếm, Bóng mờ khi lướt, Bụi chạy, Vệt phép thuật và Tia lửa bước chân mở ra kèm đường đi của chúng.
- Nhân vật xem trước giờ là chú gà con mặc định của Làng Chickxel: nó bước đi với đôi chân chuyển động và quay mặt theo hướng đi, còn khi vung thì cầm vũ khí ở tay (kiếm ngắn, kiếm dài, katana, rìu, giáo hoặc gậy phép) với vệt ở mũi lưỡi. Bóng mờ sao chép chú gà con. Nút chỉnh tốc độ (0.25–3×) làm đi bộ, vung, lướt và vòng tròn chậm hoặc nhanh hơn; cả hai được lưu cùng hiệu ứng.

### Thẻ Hoạt ảnh: thêm VFX vào đối tượng
- Ô hiệu ứng của thẻ Hoạt ảnh liệt kê các VFX của bạn: thả một VFX lên đối tượng để thêm nó làm hiệu ứng đi theo đối tượng (có điểm gắn, khoảng khung hình và trước/sau), hoặc giữ Alt hay thả lên một hàng trong cây phân cấp để thêm đối tượng VFX con có khóa riêng.
- Ô này giờ chỉ liệt kê VFX; hiệu ứng Vệt chém đã bị bỏ. Hãy dùng VFX Vệt kiếm thay thế (mặc định nó gắn vào mũi vũ khí). Vệt chém trong các tệp hoạt ảnh có sẵn sẽ bị bỏ khi bạn mở chúng.
- VFX trong hoạt ảnh được xuất cùng với nó: được vẽ vào GIF, APNG, PNG từng khung hình và MP4, và được gửi sang Unity và Godot như hai mục tiếp theo mô tả.

![Hoạt ảnh tấn công có VFX đang phát trong thẻ Hoạt ảnh](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity: VFX chạy trong game giống hệt trong Chickxel
- Xuất hoạt ảnh sang Unity có chế độ VFX mặc định mới, Runtime Chickxel: bộ mô phỏng hạt của chính Chickxel chạy bên trong Unity và vẽ VFX theo chuyển động thật của đối tượng, nên VFX khi di chuyển trong Unity trông giống như khi di chuyển trong Chickxel. VFX dạng vệt và dải vẫn là vệt, với cùng các pixel.
- Chickxel đặt runtime (ChickxelVfxRuntime.dll và script ChickxelVfx) vào dự án Unity một lần, trong Assets/Chickxel/VfxRuntime, và ghi một tệp hiệu ứng (.bytes) cho mỗi VFX. Trong prefab, mỗi VFX là một nút ChickxelVfx nằm dưới đối tượng của nó; các clip hoạt ảnh khởi động nó và bật tắt việc phát.
- Vì đi theo chuyển động thực tế, VFX cũng phản ứng khi game của bạn di chuyển, xoay hoặc đổi tỷ lệ đối tượng, không chỉ trong clip đã xuất.
- Bộ phát bóng mờ cũng hoạt động; chúng đọc sprite của đối tượng chủ, nên Chickxel bật Read/Write cho atlas mà nó ghi.
- Khung hình pixel và Hạt của engine vẫn có trong danh sách VFX của hàng xuất. Godot chưa có runtime và nhận khung hình pixel.

![Cùng hoạt ảnh đó chạy trong Unity bằng Runtime Chickxel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![Cùng hoạt ảnh đó trong Unity khi mã trò chơi di chuyển nhân vật](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot và Unity: VFX dạng khung hình pixel, và bản xuất gần với thẻ Hoạt ảnh hơn
- VFX có thể sang Unity và Godot dưới dạng khung hình pixel: mọi VFX được nướng đúng như thẻ Hoạt ảnh vẽ, một sprite cho mỗi khung hình của cảnh, nên vệt pixel vẫn giữ dạng pixel và các hiệu ứng như gai băng cũng hiện khi bạn tua trong cửa sổ Animation của Unity hoặc trình chỉnh sửa Godot. Godot mặc định dùng cách này; trong Unity, hãy chọn "Khung hình pixel" ở ô VFX của cửa sổ xuất thay cho Runtime Chickxel mặc định. "Hạt của engine" giữ kiểu xuất hệ thống hạt trước đây (sửa được trong engine, nhưng trông khác).
- Đối tượng được đẩy về phía camera (Vị trí Z) cũng được vẽ ở phía trước trong Unity và Godot, giống trong thẻ Hoạt ảnh, nên thanh kiếm và vệt của nó không còn bị khuất sau thân. Trong Godot, thứ tự cũng theo Z khi nó thay đổi trong một hoạt ảnh.
- Tag hình, vị trí hoặc giá trị khác giữ nguyên suốt một hoạt ảnh nhưng khác ở hoạt ảnh khác giờ được giữ trong hoạt ảnh đó, nên engine không còn hiện khung kiếm của hoạt ảnh đầu tiên hay giá trị sót lại từ hoạt ảnh trước.
- Vệt dải không còn để lại chấm tròn ở mũi khi vũ khí chậm lại. Trong Godot, chúng cũng mảnh dần và mờ dần theo tuổi như trong Chickxel và không còn trễ một khung hình.
- Thời điểm khóa của clip Unity được ghi chính xác, nên tua cửa sổ Animation tới một khung hình sẽ hiện sprite của khung hình đó thay vì đôi khi là khung trước.

![Cùng hoạt ảnh đó chạy trong Godot 4 với VFX dạng khung hình pixel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### Xem VFX theo cách Unity hoặc Godot hiển thị
- Nút chuyển Chickxel / Unity / Godot mới ở đầu bản xem trước VFX và thẻ Hoạt ảnh hiện hiệu ứng theo cách hiệu ứng đã xuất trông trong engine đó. Hai thẻ dùng chung cài đặt này; bản xuất và sprite sheet không bị ảnh hưởng.
- Giao diện Unity: vệt dải mảnh dần theo chiều dài thay vì theo tuổi, hòa trộn được tính trong màu tuyến tính như dự án URP (phần bán trong suốt trông sáng hơn), hình dạng rộng hướng về một phía tỏa ra như hệ thống hạt đã xuất, và thẻ Hoạt ảnh giữ thứ tự vẽ của khung hình đầu tiên.
- Giao diện Godot: phát theo quãng đường bị bỏ trong bản xuất VFX (hoặc chuyển thành tốc độ phát đều trong bản xuất hoạt ảnh), vệt hạt thay cho hình của hạt, còn lực cản và tốc độ hướng ra ngoài hoạt động như cảnh đã xuất.
- Cả hai giao diện engine đều ẩn bộ phát bóng mờ (engine không có tính năng này) và hiện loạt phát đúng ở khung hình của nó, kể cả thời điểm 0. Hạt vẫn dùng số ngẫu nhiên khác nhau ở mỗi engine, nên chỉ có kiểu dáng, thời điểm và hình dạng là khớp.

### Xem trước engine mượt trong Xuất hoạt ảnh
- Với bản xuất Unity và Godot, bản xem trước trong cửa sổ Xuất hoạt ảnh giờ phát theo cách của engine: sprite di chuyển, xoay và đổi tỷ lệ giữa các ô pixel ở 50 khung hình mỗi giây thay vì nhảy cả một pixel mỗi lần.
- Bản xuất GIF, PNG và sprite sheet vẫn xem trước đúng các khung hình được ghi vào tệp.

### Xuất VFX cũng ghi phiên bản pixel và dùng được ngay
- Xuất VFX sang Unity hoặc Godot giờ mặc định ghi thêm **phiên bản pixel**: hiệu ứng được nướng thành các khung hình pixel giống bản xem trước, dưới dạng sprite sheet đã cắt kèm một hoạt ảnh và một đối tượng sẵn sàng để đặt (prefab Unity có SpriteRenderer và Animator, hoặc cảnh AnimatedSprite2D của Godot). Tên các tệp của nó kết thúc bằng `_pixelart`.
- Tắt nó bằng **Xuất cả phiên bản pixel** trong cửa sổ xuất, nơi bạn cũng đặt tốc độ khung hình của nó. Các tệp hạt vẫn được ghi như trước.
- Ở lần dùng đầu tiên, thư mục xuất được điền sẵn: Assets/VFX của dự án Unity gần đây nhất, thư mục vfx của dự án Godot gần đây nhất, hoặc Documents/Chickxel/VFX. Thư mục không tồn tại giờ được hiện dưới dạng cảnh báo.
- Chuyển đích xuất không còn đôi khi giữ danh sách tệp của đích trước.

### Mốc sự kiện và âm thanh trong thẻ Hoạt ảnh
- Dòng thời gian có một hàng sự kiện ở trên cùng. Nhấp đúp vào chỗ trống, dùng menu chuột phải hoặc nút lá cờ trên thanh phát để thêm mốc; kéo mốc như kéo khóa, và chọn nhiều mốc để sao chép, dán hoặc xóa (hoàn tác được).
- Bảng thuộc tính đặt tên, giá trị (văn bản, số nguyên hoặc số thập phân), loại (sự kiện hoặc âm thanh) và tệp âm thanh (WAV, OGG hoặc MP3) của mốc đang chọn.
- Khi phát, mốc sáng lên lúc đầu phát đi qua và mốc âm thanh phát âm thanh của nó. Nút loa trên thanh phát tắt âm thanh (định dạng nghe được: WAV trên Windows, WAV và MP3 trên macOS, WAV và OGG trên Linux).
- Xuất sang Unity ghi các Animation Event của clip và một script nhận `{name}Events.cs` trên prefab (nó báo từng tên và giá trị qua EventFired và onEvent, và phát mốc âm thanh qua một AudioSource). Tệp âm thanh được sao chép vào thư mục xuất.
- Xuất sang Godot làm nút gốc của cảnh phát tín hiệu `anim_event(event_name, value)`, và mốc âm thanh phát qua một track âm thanh AudioStreamPlayer. Bản xuất GIF, APNG, PNG và MP4 không chứa mốc lẫn âm thanh.

![Mốc sự kiện và âm thanh trên dòng thời gian của thẻ Hoạt ảnh](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Hoạt ảnh: mở lại hoạt ảnh Unity và Godot
- **Mở tệp engine** trong thẻ Hoạt ảnh mở hoạt ảnh của một prefab, clip hoặc controller Unity, hoặc một cảnh Godot 4 (.tscn), thành hoạt ảnh mới. Nhấp đúp tệp trong trình duyệt tệp hoặc thả tệp vào cũng được.
- Đưa vào cây đối tượng, các khóa vị trí, xoay, tỷ lệ, bật/tắt và độ mờ đục, việc đổi sprite và nhiều hoạt ảnh. Hình dạng giữa các khóa trở thành kiểu chuyển động tương ứng, hoặc đường cong chỉnh tay khi không có kiểu nào khớp.
- Animation Event trong clip cùng track method và track âm thanh của Godot được đưa vào thành mốc sự kiện và mốc âm thanh. Tệp xuất từ Chickxel lấy lại được tên mốc, giá trị và tệp âm thanh; sự kiện tạo trong engine mang theo tên hàm và một đối số.
- Dùng được với tệp xuất từ Chickxel và với prefab, cảnh 2D tạo trong engine. Tệp gốc không bị thay đổi; khi lưu sẽ tạo một tệp hoạt ảnh Chickxel.
- Những thứ không thể chuyển sang, như hạt, skinning bằng xương, màu nhuộm sprite và giá trị script, bị bỏ qua và được liệt kê một lần. VFX xuất dưới dạng khung hình pixel trở lại thành một đối tượng thường đổi hình.

### Hoạt ảnh: nút ghi
- Thanh phát có nút **Ghi** màu đỏ, được bật khi mở thẻ. Khi nó bật, di chuyển, xoay hoặc đổi tỷ lệ một đối tượng trên sân khấu hoặc trong bảng thuộc tính sẽ tạo khóa ở khung hình hiện tại, như trước đây.
- Tắt nó để đặt tư thế ban đầu mà không tạo khóa: giá trị chưa có khóa sẽ đổi giá trị ban đầu, còn giá trị đã có khóa sẽ dời cả hoạt ảnh của nó một lượng như vậy.

### Ô nhập của thẻ Hoạt ảnh: thẻ Gần đây và các thẻ biểu tượng
- Các nút phía trên ô nhập giờ là các thẻ chỉ có biểu tượng: Tệp, Hoạt ảnh, Tài liệu đang mở và thẻ Gần đây mới. Rê chuột lên một thẻ để xem tên và công dụng của nó.
- Gần đây liệt kê các hình và tài liệu bạn đã thêm trong thẻ Hoạt ảnh và các tệp hoạt ảnh bạn đã mở hoặc lưu ở đó, tiếp theo là các tệp mở gần đây trong màn hình Vẽ.
- Trong Gần đây, nhấp đúp một tệp để mở, hoặc kéo nó vào sân khấu hay nhấn Thêm để thêm làm đối tượng.

![Thẻ Gần đây trong ô nhập của thẻ Hoạt ảnh](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Tải lên Thư viện từ thẻ Hoạt ảnh: GIF mượt và tệp hoạt ảnh
- Tải lên Thư viện từ thẻ Hoạt ảnh giờ bắt đầu bằng một GIF của tất cả khung hình, được vẽ mượt giữa các khóa ở tối đa 50 khung hình mỗi giây. Hoạt ảnh dài dùng ít khung hình mỗi giây hơn để mọi khung hình vừa giới hạn khung hình của Thư viện.
- **Chia sẻ kèm tệp hoạt ảnh có thể chỉnh sửa (.chickxel-anim)** tải lên tệp hoạt ảnh, cùng tất cả hoạt ảnh trong đó, thay cho tệp bản vẽ. Đường dẫn thư mục trên máy tính này được gỡ bỏ.
- Trang của hình trên chickxel.com cung cấp hình (PNG/GIF) và tệp hoạt ảnh dưới dạng hai lượt tải riêng. Tệp hoạt ảnh có biểu tượng riêng và ghi chú rằng nó mở trong thẻ Hoạt ảnh của Chickxel.

### VFX trong cửa hàng: bản xem trước động, đăng bằng nút cửa hàng
- Đăng một VFX giờ tạo bản xem trước động: hiệu ứng phát một lần (hoặc một vòng lặp), kèm chú gà con xem trước khi hiệu ứng có chuyển động xem trước hoặc bóng mờ (như trên trang VFX), được căn khung để vừa toàn bộ hiệu ứng. Các VFX có sẵn được cập nhật lên phiên bản 1.0.3 với những bản xem trước này.
- Trong thẻ Xưởng chế tạo (kể cả trang VFX của nó), nút cửa hàng cạnh tài khoản của bạn đăng thứ bạn đang làm (VFX, hiệu ứng, hình đầu cọ hoặc cọ), giống nút đăng riêng của màn hình đó. Chú thích của nút cho biết nó sẽ tải lên gì.
- Trong các thẻ công cụ không có gì để đăng (Pixel sang 3D, Mô hình 3D, Pixel hóa), và khi mục hiện tại không thể đăng, nút này bị tắt.

### Mở tệp Aseprite (.aseprite, .ase)
- Nhập Aseprite (.aseprite, .ase): mở một tài liệu Aseprite từ Mở, kéo thả hoặc trình duyệt tệp sẽ tạo tài liệu mới giữ nguyên lớp và nhóm, thời lượng khung hình, cel liên kết, tag (tên, khoảng, hướng, màu), trạng thái hiển thị, khóa, độ mờ đục và các cel vượt ra ngoài khung vẽ. Tệp gốc được giữ nguyên; khi lưu sẽ ghi một tệp .chickxel mới.
- Cả 19 chế độ hòa trộn của lớp đều được giữ, cùng chế độ hòa trộn và độ mờ đục của nhóm.
- Tài liệu màu chỉ mục mở thành tài liệu màu chỉ mục, với bảng màu tài liệu khớp bảng màu của tệp theo từng ô. Bảng màu của tài liệu RGBA trở thành bảng màu tài liệu (một danh sách màu). Tài liệu thang xám được chuyển sang RGBA, và các lớp tilemap được làm phẳng thành pixel.
- Slice trở thành vùng (hitbox): tên, màu, vị trí và kích thước theo từng khung hình, phần giữa 9-slice, điểm xoay và dữ liệu người dùng. Xuất JSON định dạng Aseprite ghi các slice giống bản gốc. Dữ liệu người dùng của lớp và tag cũng được giữ.
- Những gì không thể nhập nguyên dạng (z-index của cel, lớp tham chiếu, pixel bán trong suốt trong tài liệu màu chỉ mục, dữ liệu người dùng gắn với tài liệu hoặc cel, v.v.) được liệt kê một lần ngay sau khi mở.
- Tệp Aseprite hiện trong trình duyệt tệp với ảnh thu nhỏ của khung hình đầu tiên (gồm cả chế độ hòa trộn), và Thông tin tệp hiện kích thước và số khung hình của chúng. Thả một tệp lên khung vẽ sẽ thêm hình đã làm phẳng làm một lớp.

![Tệp Aseprite được mở với nguyên lớp và tag](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Mở tài liệu Photoshop (PSD)
- Tệp > Mở, thả vào cửa sổ và trình duyệt tệp giờ mở tệp .psd và .psb thành tài liệu mới giữ nguyên các lớp. Nhóm trở thành lớp có lớp con, còn tên lớp, trạng thái hiển thị, độ mờ đục và phần hình nằm ngoài khung vẽ được đưa sang nguyên vẹn.
- Chế độ hòa trộn (18 chế độ, như Nhân, Màn hình và Phủ) trở thành chế độ hòa trộn của lớp, mặt nạ cắt trở thành "Cắt theo lớp bên dưới", và mặt nạ lớp trở thành lớp mặt nạ ngay phía trên lớp mà nó che (gồm cả mặt nạ nhóm, mật độ mặt nạ và mặt nạ bị tắt). Chế độ hòa trộn mà Chickxel không có được thay bằng chế độ gần nhất, và các lớp bị ảnh hưởng được liệt kê.
- Lớp văn bản, smart object và lớp tô được nhập dưới dạng pixel lưu trong tệp, còn lớp điều chỉnh bị bỏ qua. Những gì không thể chuyển sang nguyên dạng, như kiểu lớp và độ mềm viền mặt nạ, được liệt kê một lần sau khi mở.
- Tài liệu RGB, thang xám, màu chỉ mục và bitmap được đọc nguyên dạng, kênh 16 và 32 bit được giảm xuống 8 bit, còn CMYK và Lab được chuyển sang màu tương tự mà không dùng hồ sơ màu.
- Tài liệu lớn hiện tiến độ khi mở và có thể hủy. Mỗi cạnh khung vẽ có thể dài tới 16384 pixel.
- Tệp PSD gốc không bao giờ bị thay đổi. Khi lưu, ứng dụng hỏi nơi đặt tệp .chickxel.
- Trình duyệt tệp hiện ảnh thu nhỏ của PSD, và thả một PSD lên khung vẽ sẽ thêm hình đã làm phẳng làm một lớp.

![Tài liệu Photoshop được mở với nguyên các lớp](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Chế độ hòa trộn của lớp, cắt và lớp mặt nạ
- Chế độ hòa trộn của lớp: Nhân, Màn hình, Phủ, Làm tối, Làm sáng, Làm sáng màu, Làm cháy màu, Ánh sáng mạnh, Ánh sáng dịu, Khác biệt, Loại trừ, Cộng, Trừ, Chia, Sắc độ, Độ bão hòa, Màu và Độ chói. Chọn một chế độ trong cửa sổ "Hòa trộn và độ mờ đục…" (nhấp chuột phải vào tên lớp trên dòng thời gian) và khung vẽ cập nhật ngay khi bạn chọn. Lớp có lớp con sẽ hòa trộn cả cây con của nó cùng lúc.
- Cắt theo lớp bên dưới: chỉ hiện một lớp ở nơi lớp ngay bên dưới nó có hình (nhấp chuột phải vào tên lớp, hoặc Khung hình·Lớp > Hòa trộn, cắt, mặt nạ). Các lớp bị cắt liên tiếp dùng chung một lớp nền.
- Lớp mặt nạ: "Thêm mặt nạ" tạo một lớp mặt nạ phía trên lớp đang chọn; xóa để ẩn, vẽ để hiện. Bất kỳ lớp nào cũng có thể chuyển thành mặt nạ bằng "Dùng làm lớp mặt nạ", và độ mờ đục của mặt nạ là độ mạnh của nó.
- Hàng lớp hiện dấu hòa trộn, cắt và mặt nạ cùng tên chế độ hòa trộn.
- Công cụ AI có thể đọc và đổi chế độ hòa trộn, trạng thái cắt và vai trò mặt nạ của lớp (`get_document`, `set_layer`).
- Cửa sổ "Độ mờ đục…" của lớp giờ là "Hòa trộn và độ mờ đục…" và xem trước thay đổi trên khung vẽ trong khi bạn chỉnh (Hủy sẽ hoàn lại).
- Tài liệu dùng chế độ hòa trộn, cắt hoặc mặt nạ được lưu với phiên bản tệp mới hơn và không mở được trong các phiên bản Chickxel cũ hơn (tài liệu không dùng chúng không bị ảnh hưởng).

![Cửa sổ Hòa trộn và độ mờ đục với danh sách chế độ hòa trộn](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Chế độ màu chỉ mục: sửa một màu trong bảng màu và hình vẽ đổi theo
- Chỉnh sửa > Chế độ màu có thể chuyển tài liệu sang màu chỉ mục. Hình vẽ chỉ được lưu bằng bảng màu tài liệu (tối đa 256 màu), và vẽ bằng bất kỳ màu nào khác sẽ bắt về màu gần nhất trong bảng màu.
- Nhấp đúp một ô trong bảng màu tài liệu ở đầu bảng màu sắc để đổi màu của nó; mọi thứ vẽ bằng màu đó thay đổi trên tất cả lớp và khung hình trong một bước hoàn tác. Kéo các ô để sắp xếp lại.
- Khi chuyển đổi, chọn bảng màu từ chính các màu của hình vẽ, từ số màu đã giảm, hoặc từ một bảng màu ứng dụng của bạn, kèm dithering tùy chọn.
- Bảng màu tài liệu được lưu trong tệp và có thể sao chép sang hoặc từ các bảng màu ứng dụng.

![Bảng màu tài liệu của một tài liệu màu chỉ mục](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Làm sạch bảng màu
- Xem mỗi màu được bao nhiêu pixel dùng, rồi xóa màu không dùng, gộp các màu tương tự hoặc sắp xếp theo sắc độ (Chỉnh sửa > Chế độ màu > Làm sạch bảng màu…).

### Xuất PNG chỉ mục và nhập PNG bảng màu
- Tài liệu màu chỉ mục xuất sheet và PNG từng khung hình dưới dạng PNG chỉ mục (bảng màu) ở 1, 2, 4 hoặc 8 bit, với số ô khớp bảng màu tài liệu. Bạn có thể tắt việc này trong cửa sổ xuất.
- Xuất GIF dùng bảng màu tài liệu làm bảng màu chung.
- Mở một PNG bảng màu sẽ tạo tài liệu màu chỉ mục với bảng màu đó.

### Hitbox và điểm hành động (vùng)
- Tài liệu vẽ giờ có thể chứa các vùng có tên: hộp dùng làm hitbox, và điểm dùng làm điểm hành động như đầu nòng súng hoặc vị trí tay. Với công cụ Vùng mới, kéo trên chỗ trống của khung vẽ để tạo vùng, kéo vùng để di chuyển, và kéo một góc để đổi kích thước (bắt theo pixel; vùng có thể nằm ngoài khung vẽ).
- Hình dạng của vùng được đặt theo từng khung hình bằng khóa. Một khóa giữ từ khung hình của nó đến khóa kế tiếp, và "Không có từ khung hình này" cho phép hitbox chỉ tồn tại ở các khung hình tấn công. Vùng đi theo khi bạn thêm, di chuyển hoặc nhân bản khung hình, và khi bạn đổi kích thước, lật hoặc xoay khung vẽ.
- Khung hình·Lớp > Vùng (hitbox, điểm hành động)… mở cửa sổ để sửa tên, loại, màu, dữ liệu người dùng và tọa độ, cùng phần giữa 9-slice và điểm xoay tùy chọn. Dòng thời gian đánh dấu các khung hình có khóa của vùng đang chọn. Xem > Hiện vùng bật tắt lớp phủ.
- Vùng, tag và lớp có thể mang dữ liệu người dùng (văn bản tự do để mã game của bạn đọc).
- Xuất: `meta.slices` và `data` của tag/lớp trong JSON định dạng Aseprite, các đối tượng BoxCollider2D dạng trigger (được clip di chuyển và bật tắt theo từng khung hình) và đối tượng điểm trong prefab Unity, cùng các nút Area2D, CollisionShape2D và Marker2D đi theo khung hình đang hiện trong cảnh Godot.

![Hitbox và điểm hành động trên khung vẽ cùng cửa sổ Vùng](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Xuất tilemap sang Tiled, Unity và Godot
- Tệp > Xuất có lựa chọn engine mới, Tiled. Các lớp tilemap được ghi thành bản đồ JSON của Tiled (.tmj) kèm tileset (.tsj + PNG sheet ô).
- Khi chọn Unity hoặc Godot, bạn có thể bật "Xuất cả tilemap". Unity nhận sprite của sheet ô, tài nguyên tile và một prefab có Grid và các Tilemap; Godot (4.3 trở lên) nhận một tài nguyên TileSet và một cảnh có các nút TileMapLayer.
- Lật và xoay, ô lớn, ô động, tầng tự do, nhiều tileset, và tầng ẩn hoặc bán trong suốt đều được chuyển sang, nên bản đồ trong engine trông giống trong Chickxel.
- Lề trong của ô và kéo dài mép cho sheet ô giúp không lộ đường nối giữa các ô trong engine.
- "Xuất tileset…" trong trình quản lý tileset chỉ xuất một tileset mà không kèm bản đồ.
- Xuất lại vẫn giữ guid và tham chiếu của Unity.
- Quy tắc ô tự động và hình va chạm không được xuất (bản đồ chứa các ô kết quả).

![Tùy chọn xuất tilemap trong cửa sổ Xuất](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Xuất và chuyển đổi bằng dòng lệnh
- Xuất mà không cần mở cửa sổ, từ terminal, tệp batch hoặc CI: `Chickxel export <file|folder>…`. Không chỉ định định dạng thì nó tạo danh sách xuất đã lưu trong từng dự án (cùng kết quả như xuất trong ứng dụng, gồm cả tệp tilemap Tiled, Unity và Godot cho các hàng đã bật xuất tilemap); với `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4) thì nó ghi riêng định dạng đó vào thư mục `--out`. Có sẵn `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json` và `--log`, và tài liệu hoạt ảnh (.chickxel-anim) cũng được chấp nhận.
- `Chickxel pixelate <image|folder>… --preset <name|file>` chuyển đổi cả thư mục ảnh bằng một thiết lập sẵn Pixel hóa (PNG hoặc .chickxel). `--list-presets` hiện các tên và `--export-preset` ghi một thiết lập sẵn ra tệp để dùng trên máy tính khác. Thiết lập sẵn tự tối ưu có giới hạn thời gian có thể cho kết quả hơi khác nhau giữa các lần chạy (`--list-presets` đánh dấu chúng); hãy đặt `"Seconds"` thành 0 trong tệp thiết lập sẵn khi bạn cần kết quả giống nhau mọi lần.
- Mã thoát là 0 (thành công), 1 (có thứ thất bại hoặc bị bỏ qua) và 2 (dùng sai). Các hàng có vị trí xuất đã lưu trỏ ra ngoài thư mục dự án chỉ được ghi khi có `--allow-outside`. `Chickxel --help` giải thích cách chạy từ từng shell.

### Xuất hàng loạt thư mục
- Tệp > Xuất hàng loạt thư mục…: tìm các dự án trong một thư mục (tùy chọn cả thư mục con) và tạo các danh sách xuất đã lưu của chúng trong một lần. Mỗi tệp hiện số hàng xuất của nó; chọn những tệp bạn muốn rồi chạy, có thanh tiến độ, nút hủy, tóm tắt kết quả và danh sách lỗi.

![Cửa sổ Xuất hàng loạt thư mục](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Timelapse quá trình vẽ
- Ghi lại quá trình vẽ và xuất thành GIF, APNG hoặc MP4 (**Tệp > Xuất timelapse…**). Khi đang ghi, mỗi lần tài liệu thay đổi sẽ giữ lại một ảnh chụp của khung hình đang sửa, và các thao tác đã hoàn tác không có trong video.
- Trong cửa sổ xuất, đặt tổng thời lượng (giây) hoặc thời gian mỗi khung hình (ms), tỷ lệ, thời gian giữ khung hình cuối và nền (trong suốt hoặc một màu), rồi kiểm tra kết quả ở bản xem trước. MP4 cần ffmpeg.
- Bản ghi được lưu bên trong tệp dự án (.chickxel) — tối đa 4,000 ảnh chụp và 16 MB; vượt mức đó thì được tỉa thưa đều. Nó không nằm trong tệp có thể chỉnh sửa tải lên Thư viện.
- Việc ghi mặc định tắt vì làm tệp dự án lớn hơn. Bật cho một tài liệu trong cửa sổ xuất (nơi bạn cũng có thể xóa bản ghi của nó), hoặc cho mọi tài liệu mới trong **Tùy chọn > Chung > Timelapse**.

![Cửa sổ Xuất timelapse](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Tài liệu chưa từng lưu được giữ làm bản sao khôi phục
- Tài liệu mới bạn chưa lưu, và ảnh đã nhập chưa lưu thành .chickxel, giờ được lưu riêng vào thư mục cài đặt của ứng dụng mỗi khi bạn ngừng sửa. Nếu ứng dụng đóng bất ngờ (sập, buộc thoát, mất điện), lần khởi động sau sẽ đề nghị khôi phục các tài liệu đang mở.
- Tài liệu bạn đóng mà không lưu cũng được giữ, mặc định trong 7 ngày. Khôi phục hoặc xóa chúng trong Tệp > Xem bản sao khôi phục….
- Tài liệu được khôi phục mở ra như tài liệu mới chưa từng lưu, nên không tệp nào bị ghi đè cho đến khi bạn chọn nơi lưu.
- Tắt tính năng hoặc đổi thời gian lưu giữ trong Tùy chọn > Chung > Khôi phục (mặc định bật).
- Khi một lỗi buộc ứng dụng phải thoát, các tài liệu đã sửa mà nó lưu lúc đó giờ hiện trong cùng cửa sổ này ở lần khởi động sau.

![Cửa sổ Bản sao khôi phục](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Bút hình dạng: chọn nhiều hình, rồi ngẫu nhiên hoặc theo thứ tự
- Các ô hình bắt đầu bằng ô xáo trộn cho tất cả hình, được chọn mặc định. Nhấp một hình để chỉ dùng hình đó, hoặc Ctrl+nhấp (⌘ trên Mac) để chọn nhiều hình, kể cả những hình không nằm cạnh nhau.
- **Thứ tự** (Ngẫu nhiên hoặc Theo thứ tự) giờ chỉ quyết định cách chọn con dấu kế tiếp trong số các hình đã chọn. Đây là một cài đặt chung cho bút hình dạng và cũng dùng được với các bộ đã nhận; thứ tự "Đã chọn" cũ đã bị bỏ.

### Trò chuyện AI: một cuộc trò chuyện xuyên suốt mọi AI, bộ chọn mô hình mới
- AI và mô hình giờ được chọn trong một bộ chọn: tìm kiếm tất cả mô hình, chọn AI ở bên trái và mô hình của nó ở bên phải, rồi đặt **Mức suy nghĩ** (Claude và Codex) bằng thanh trượt ở dưới cùng.
- Nút của bộ chọn hiện AI, mô hình và mức suy nghĩ (ví dụ "Claude Opus 4.8 Trung bình"), và một vòng tròn bên cạnh đầy dần theo lượng ngữ cảnh của cuộc trò chuyện đã dùng. Rê chuột lên nó để xem số token và hạn mức sử dụng 5 giờ và hằng tuần của bạn (Claude và Codex).
- Chuyển AI giữa chừng vẫn giữ nguyên cuộc trò chuyện. AI mới nhận bản tóm tắt những gì nó chưa thấy, và chuyển trở lại sẽ tiếp tục phiên riêng của AI đó.
- Các AI bạn chưa đăng nhập hiện nút **Đăng nhập** (hoặc Cài đặt / Kết nối) trong bộ chọn thay cho các mô hình.
- Các cuộc trò chuyện cũ của mọi AI nằm trong một danh sách cho biết AI và mô hình nào trả lời sau cùng. Các cuộc trò chuyện có sẵn được gộp tự động.
- Các ô AI trong những thẻ công cụ (Xưởng chế tạo, Mô hình 3D, VFX …) dùng cùng bộ chọn này.
- Các ô AI đó giờ mở sẵn. Nếu bạn đóng một ô, nó vẫn đóng ở lần sau bạn mở công cụ đó cho đến khi bạn mở lại.

![Bộ chọn AI và mô hình trong trò chuyện AI](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### AI đặt các biến thể cùng loại vào skin
- Khi AI tạo một bộ những thứ cùng loại dùng chung khung hình, chẳng hạn năm loại cây trồng với bốn giai đoạn lớn mỗi loại, nó vẽ các giai đoạn một lần làm khung hình và đặt mỗi biến thể vào skin riêng, nên dòng thời gian không còn dài thêm theo từng biến thể.
- Yêu cầu mẫu mới trong phần trợ giúp của trò chuyện AI: sprite sinh trưởng cho năm loại cây trồng, với các giai đoạn là khung hình và mỗi loại cây một skin.

### Trình quản lý tài nguyên gộp thành một màn hình, cập nhật được kiểm tra mỗi ngày một lần
- Các thẻ Đã cài đặt, Cửa hàng và Cập nhật của Trình quản lý tài nguyên được gộp thành một màn hình. Duyệt cửa hàng trên trang web bằng Duyệt cửa hàng trên thanh công cụ; Mở trong Chickxel trên trang web mở một cửa sổ chỉ có gói đó, nơi bạn xem bản xem trước, chi tiết và cài đặt nó. Sau khi cài, tài nguyên được chọn trong Trình quản lý tài nguyên.
- Tài nguyên có phiên bản mới hơn hiện điều đó ở hàng của chúng và có nút cập nhật trong phần chi tiết. Thanh phía trên danh sách cài tất cả cùng lúc bằng Cập nhật tất cả (có tiến độ và hủy) và bỏ qua những tài nguyên bạn đã sửa sau khi nhận.
- Bật Tự động cập nhật (mặc định tắt) để cài phiên bản mới của các tài nguyên bạn chưa sửa sau lần kiểm tra hằng ngày; bạn sẽ được báo những gì đã cập nhật.
- Cập nhật được tự kiểm tra tối đa mỗi ngày một lần (khi khởi động, khi mở Trình quản lý tài nguyên, và trong thẻ Xưởng chế tạo cùng Trình tạo hiệu ứng). Nhấn Kiểm tra cập nhật để kiểm tra ngay. Khi không có gì mới, một lần kiểm tra chỉ tốn một yêu cầu.
- Tài nguyên đã cài có trên cửa hàng trực tuyến (đã nhận, có sẵn hoặc do bạn đăng) có nút **Mở trên trang web** mở trang của chúng trên chickxel.com.

### Thêm hiệu ứng vào một số khung hình chỉ tính lại các khung hình đó
- Thêm, đổi hoặc xóa một hiệu ứng chỉ phủ một số khung hình giờ chỉ tính lại những khung hình có kết quả thay đổi, trên khung vẽ, ảnh thu nhỏ của dòng thời gian và bản xem trước trong cửa sổ hiệu ứng. Các khung hình khác giữ hình đã tính xong.
- Hiệu ứng vẽ các khung hình khác, như Bóng lưu ảnh, vẫn tính lại mọi khung hình khi một hiệu ứng mà chúng nhìn thấy thay đổi. Chỉ đổi riêng bóng lưu ảnh thì chỉ tính lại các khung hình của nó.

### Pixel hóa: nút Làm sạch dừng lượt làm sạch đang chạy
- Khi một lượt làm sạch hoặc tối ưu đang chạy, nút Làm sạch màu xanh lá cạnh danh sách thiết lập sẵn chuyển thành nút Dừng màu đỏ; nhấp vào để dừng lượt chạy, kể cả các thiết lập sẵn còn lại.

### Các sửa lỗi và cải tiến khác
- Trò chuyện AI: mở cuộc trò chuyện không còn để lại "Đang kiểm tra…" ở tiêu đề và nút "Cuộc trò chuyện mới" bị tắt sau khi việc kiểm tra đăng nhập đã xong. Tiêu đề hiện tài khoản đã đăng nhập, và "Cuộc trò chuyện mới" mở danh sách các cuộc trò chuyện cũ.
- Mở một hình có tệp .meta của Unity chứa dấu ngoặc không khớp không còn bị treo trong khi bộ nhớ cứ tăng.
- Một GIF khai báo kích thước khung hình bất khả thi giờ được báo là tệp hỏng thay vì gây ra lỗi không mong muốn.

## v1.14.175 (2026-12-26)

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
