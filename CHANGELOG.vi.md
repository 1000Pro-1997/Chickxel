# Các thay đổi

Tệp này là bản dịch của CHANGELOG.md (bản gốc tiếng Anh) và dùng cùng các tiêu đề phiên bản.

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
