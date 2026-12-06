# Controller điểm danh dùng Service

[AttendanceController](../SIMS/Controllers/Teacher/AttendanceController.cs) đã có luồng GET/POST gọi `IAttendanceService`, tách khỏi Controller xem thử. Controller lấy mã người thực hiện từ tài khoản đăng nhập, ánh xạ dữ liệu Service sang ViewModel và trả lỗi đúng form; không truy cập DbContext hay tự quyết định điều kiện ghi danh.

Cập nhật 2026-12-05: Controller đã được nối DI/menu và Repository SQL Server trong ứng dụng chính; xem [tài liệu 11](11_DIEM_DANH_SQL_SERVER.md). Kết quả HTTP với repository giả và trạng thái chưa tích hợp bên dưới thuộc giai đoạn ngày 2026-12-04. Các mã 10/101 là mẫu test, không mặc định là ID của database thật.

## 1. Đường dẫn và hành vi

| Đường dẫn | Hành vi |
|---|---|
| `GET /Attendance` | Gọi Service để tải lớp phụ trách, chưa tự chọn lớp/buổi |
| `GET /Attendance?classRoomId=10` | Tải các buổi thuộc lớp qua Service |
| `GET /Attendance?classRoomId=10&classSessionId=101` | Tải phiếu và trạng thái hiện tại qua Service |
| `POST /Attendance/Save` | Nhận `AttendanceFormViewModel`, tạo `SaveAttendanceRequest`, gọi Service để lưu |

Các mã trong URL là ví dụ, không phải dữ liệu mặc định của ứng dụng. Cả Controller yêu cầu role `TEACHER`; mã User lấy từ `ClaimTypes.NameIdentifier` của danh tính đã xác thực, phải là số nguyên dương. `TeacherId`, `actorUserId`, tên hay mã sinh viên gửi thêm trong form không được dùng để quyết định người thực hiện hoặc dữ liệu hiển thị.

Controller kiểm tra `ModelState` trước khi gọi Service lưu. Service vẫn kiểm tra độc lập các quy tắc nghiệp vụ khi được gọi, theo [tài liệu Service](08_SERVICE_VA_TEST_DIEM_DANH.md).

## 2. Thành công và lỗi khi lưu

Thành công: đặt thông báo tạm trong TempData rồi chuyển hướng về GET của đúng lớp/buổi. GET tải lại dữ liệu từ Service và hiển thị “Đã lưu điểm danh.” một lần. Tải lại GET không gửi lại lệnh lưu.

| Kết quả | Phản hồi Controller |
|---|---|
| Danh tính thiếu/sai hoặc Service trả `Forbidden` | `Forbid()`; không nạp/hiển thị lại sinh viên ngoài quyền |
| Không tìm thấy lớp/buổi | 404 |
| Query/form hoặc Service trả `InvalidRequest` | 400; với form có ngữ cảnh lớp/buổi hợp lệ, hiển thị lỗi trên phiếu |
| `RosterChanged` / `DataConflict` | 409; nạp lại dữ liệu hiện tại, bỏ attempted values cũ |
| `DataUnavailable` / `SaveFailed` | 503; không hiển thị thành công |

`Forbid()` và yêu cầu đăng nhập đi qua authentication scheme đã cấu hình: ứng dụng chính dùng cookie có thể chuyển hướng tới trang đăng nhập/từ chối; host test dùng scheme riêng và kiểm tra trực tiếp mã 401/403.

Khi cần hiển thị lại form lỗi, Controller đọc lại quyền và dữ liệu qua Service. Chỉ khôi phục lựa chọn nếu tập mã sinh viên gửi lên khớp danh sách hiện tại và không bị trùng. Thứ tự hiển thị khi đó theo thứ tự request để lỗi `Students[i].Status`/`StudentId` luôn gắn đúng người; họ tên và mã sinh viên vẫn lấy từ Service.

Nếu danh sách không còn khớp hoặc có xung đột, Controller xóa attempted values cũ khỏi ModelState và đưa lỗi về phần tổng hợp thay vì gắn nhầm người. Nếu việc tải lại bị từ chối hoặc không thể tải dữ liệu, trả lỗi HTTP phù hợp và không dùng danh sách cũ làm phương án thay thế.

## 3. Razor dùng chung với bản xem thử

- [Views/Attendance/Index.cshtml](../SIMS/Views/Attendance/Index.cshtml) là View cho Controller dùng Service.
- [Views/Attendance/_Sheet.cshtml](../SIMS/Views/Attendance/_Sheet.cshtml) chứa bộ chọn lớp/buổi, bảng sinh viên, lỗi và nút thao tác dùng chung.
- `AttendanceViewModel.IsPreview` do server đặt, không nhận từ form lưu. Ở Controller dùng Service, giá trị mặc định false, nút là **Lưu điểm danh**, POST tới `Save`.
- `AttendancePreviewData` đặt `IsPreview = true`. [View xem thử](../SIMS/Views/AttendancePreview/Index.cshtml) vẫn chỉ POST tới `AttendancePreview/Check`, có nhãn dữ liệu mẫu và không lưu.
- JavaScript dùng nhãn gửi/đang gửi tương ứng từng luồng. Menu Điểm danh nhận biết cả hai Controller để đánh dấu mục đang chọn.

## 4. Kết quả kiểm thử

[AttendanceControllerHttpTests](../SIMS.Tests/Integration/AttendanceControllerHttpTests.cs) chạy qua Kestrel tại địa chỉ loopback và cổng tạm, dùng Controller, Service, model binding, validation, authorization, anti-forgery, TempData và Razor thật. Repository/giao dịch giả và authentication handler nằm trong `SIMS.Tests/Fakes/`, chỉ được đăng ký bởi [host test](../SIMS.Tests/Fakes/AttendanceHttpTestHost.cs), không đưa vào ứng dụng chính.

Đã chạy **21 ca HTTP**, gồm render form Service, lưu/chuyển hướng/đọc lại, thông báo một lần, dữ liệu định danh gửi thêm, role/claim không hợp lệ, thiếu anti-forgery, validation dòng lồng nhau, lỗi Service sau khi đổi thứ tự sinh viên, ghi danh/phụ trách thay đổi, lỗi ghi/đọc và kiểm tra bản xem thử vẫn chỉ kiểm tra form.

Mốc lịch sử khi hoàn thành Controller: cùng 47 test Service và 9 test preview, **77 ca qua** trong host .NET10 tạm. Hiện solution chạy .NET 10; lệnh test Controller hiện hành:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~AttendanceControllerHttpTests
```

Host test tự tìm thư mục `SIMS` từ cây repo. Với project kiểm tra tách ngoài repo, có thể đặt `SIMS_TEST_CONTENT_ROOT` trỏ tới thư mục `SIMS`. Các ca HTTP dùng repository giả không chứng minh ràng buộc SQL; các ca SQL/HTTP riêng đã kiểm tra qua fixture và cookie thật, xem tài liệu11,15–17.

## 5. Tình trạng ứng dụng chính

`AttendanceController` đã dùng DI Service/Repository SQL trong Program; menu Teacher mở `/Attendance`. DbContext có Attendance/Note, check/unique/FK và schema bổ sung. Không có fallback tự động sang dữ liệu giả nếu SQL không sẵn sàng.

Host demo .NET10 chỉ là công cụ tùy chọn với repository RAM, không thay DI/menu của ứng dụng chính. SDK chính là .NET 10 (thống nhất ngày 2026-12-06). Helper/hướng dẫn test dùng chung đã có; ghép module Hiếu/Thắng và nghiệm thu toàn nhóm được để sau theo yêu cầu người dùng.
