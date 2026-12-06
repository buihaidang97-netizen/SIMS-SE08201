# Xem thử giao diện điểm danh

Ngọc đã thêm màn hình điểm danh bằng dữ liệu mẫu để thử luồng chọn lớp, buổi học và trạng thái P/A/L trước khi có database nghiệp vụ. Nút **Kiểm tra điểm danh** chỉ kiểm tra dữ liệu và hiển thị lại lựa chọn trong phản hồi; nạp lại trang khôi phục mẫu ban đầu.

**Trạng thái hiện tại 2026-12-06:** đây là bản preview tùy chọn, không phải màn điểm danh chính. Ứng dụng (.NET 10 từ 2026-12-06) đã có SQL/DI, bảy màn thật và dữ liệu mẫu tháng 12/2026; xem tài liệu11,15. Hướng dẫn test hiện hành ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md); các kết quả .NET 10 bên dưới là lịch sử giai đoạn preview.

## 1. Đường dẫn và điều kiện truy cập

- Môi trường ứng dụng: `Development`.
- Vai trò đăng nhập: `TEACHER`.
- Truy cập trực tiếp `/AttendancePreview`. Từ 2026-12-05, menu **Điểm danh** mở luồng SQL Server thật tại `/Attendance`; xem [tài liệu 11](11_DIEM_DANH_SQL_SERVER.md).
- Student dùng `/Student/Attendance`; `/Modules/Attendance` chuyển hướng Student/Teacher tới màn thật. Student/Admin không được vào preview của giảng viên; Admin không có màn điểm danh riêng trong prototype.
- Ngoài Development, cả GET và POST của `AttendancePreviewController` trả 404. Menu Teacher vẫn dùng `/Attendance`, độc lập với preview.

Preview dùng dữ liệu giả chung, không đại diện cho lớp của giảng viên thật. Luồng `/Attendance` đã kiểm tra quyền theo database qua Service và không dùng preview làm dữ liệu dự phòng.

## 2. Những tình huống có thể thử

| Lựa chọn | Hiển thị |
|---|---|
| Chưa chọn lớp | Hướng dẫn bắt đầu từ lớp học |
| APDP-SE08201, chưa chọn buổi | Hai buổi học mẫu để lựa chọn |
| APDP, buổi 04/12/2026 (101) | Ba sinh viên chưa chọn trạng thái |
| APDP, buổi 02/12/2026 (102) | Ba sinh viên có sẵn P/A/L để thử chỉnh sửa |
| SDLC-SE08201, buổi 04/12/2026 (201) | Danh sách sinh viên rỗng, không có form gửi điểm danh |
| UIUX-SE08201 | Chưa có buổi học |

1. Chọn lớp rồi bấm **Xem danh sách** để nạp các buổi học.
2. Chọn buổi và bấm **Xem danh sách** lần nữa để mở phiếu.
3. Chọn P, A hoặc L cho từng người; tổng số theo trạng thái cập nhật ngay bằng JavaScript.
4. Bấm **Kiểm tra điểm danh**. Form hợp lệ hiển thị thông báo rõ chưa lưu database. Lỗi hiển thị ở đầu form và tại dòng sinh viên khi phù hợp.
5. Bấm **Nạp lại mẫu** để quay về dữ liệu ban đầu. Nếu đã thay đổi trạng thái, có cảnh báo trước khi bỏ lựa chọn.

Giao diện vẫn hoạt động theo các lần gửi form khi tắt JavaScript; bộ đếm tức thời và cảnh báo thay đổi cần JavaScript. POST có anti-forgery, validation P/A/L và kiểm tra tập sinh viên của mẫu; không chấp nhận danh sách trùng, thiếu/thừa hoặc sinh viên ngoài mẫu.

## 3. Các file triển khai

| File | Vai trò |
|---|---|
| `SIMS/Preview/AttendancePreviewData.cs` | Tạo dữ liệu mẫu mới cho mỗi lần đọc, đối chiếu danh sách và giữ thứ tự/lựa chọn trong lần xem thử |
| `SIMS/Controllers/Teacher/AttendancePreviewController.cs` | Luồng GET/POST xem thử, role Teacher và điều kiện Development |
| `SIMS/Views/AttendancePreview/Index.cshtml` và `SIMS/Views/Attendance/_Sheet.cshtml` | View xem thử dùng chung phần phiếu với Controller Service; `IsPreview = true` giữ hành vi chỉ kiểm tra form |
| `SIMS/wwwroot/css/attendance.css` | Bố cục riêng kế thừa phong cách xanh lá hiện có, hỗ trợ màn hình nhỏ và focus bàn phím |
| `SIMS/wwwroot/js/attendance.js` | Bộ đếm, cảnh báo bỏ lựa chọn và trạng thái đang gửi form |
| `SIMS.Tests/Unit/AttendancePreviewTests.cs` | Test dữ liệu độc lập, danh sách sai/trùng, thứ tự dòng và chặn ngoài Development |

Trong giai đoạn preview ban đầu chỉ thay điều hướng/view, không nối dữ liệu thật. Các thay đổi DI/DbContext/Seeder về sau thuộc luồng SQL được mô tả ở tài liệu11–15.

## 4. Kết quả kiểm tra

Ở giai đoạn đầu máy chỉ có SDK10 nên preview được kiểm tra bằng host MVC .NET10 tạm, không nạp EF/Seeder. Từ 2026-12-06 toàn solution thống nhất .NET 10; host/authentication giả chỉ dùng trong kiểm thử, không đưa vào DI của SIMS.

- Biên dịch phần xem thử/Razor: thành công, 0 cảnh báo và 0 lỗi.
- Chạy riêng `AttendancePreviewTests` trong project kiểm tra .NET 10 với các package có sẵn: 9 ca qua, 0 lỗi.
- HTTP: kiểm tra render, POST hợp lệ, validation dòng lồng nhau, sai/trùng sinh viên, anti-forgery, nạp lại không lưu, quan hệ lớp/buổi, trạng thái rỗng, phân quyền và điều hướng.
- Chrome: thử bộ đếm P/A/L, required phía trình duyệt, hủy chuyển ngữ cảnh, gửi form, ẩn thông báo hợp lệ khi sửa tiếp và nạp lại mẫu.
- Kiểm tra viewport iframe 320, 375, 414 và 768 px: không tràn ngang, ô chọn trạng thái cao ít nhất 44 px; đã xem ảnh desktop và khung mobile 375 px. Đây là kiểm tra trình duyệt desktop mô phỏng kích thước, chưa phải kiểm tra trên điện thoại thật.

Chạy nhóm preview hiện tại bằng `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~AttendancePreviewTests`. Startup ứng dụng đầy đủ gọi Seeder, còn các host HTTP test không chạy startup đó.

## 5. Quan hệ với luồng chính

Service/Repository EF/Controller/DI và schema SQL đã triển khai, không còn là việc chờ làm của preview. Preview cố ý chỉ kiểm tra form. Phần nhập lịch của Hiếu và ghép nguồn bài tập của Thắng sẽ phối hợp sau theo yêu cầu người dùng.
