# Service và kiểm thử nghiệp vụ điểm danh

`AttendanceService` đã triển khai luồng đọc/lưu điểm danh theo [nghiệp vụ](05_NGHIEP_VU_DIEM_DANH.md) và [hợp đồng dữ liệu](06_HOP_DONG_DU_LIEU_DIEM_DANH.md). Service chạy độc lập với MVC và EF Core, phụ thuộc `IAttendanceRepository`.

Cập nhật 2026-12-05: đã có Repository EF và kiểm thử SQL Server thật; xem [tài liệu 11](11_DIEM_DANH_SQL_SERVER.md). Các kết quả .NET 10/repository giả và yêu cầu tích hợp bên dưới ghi nhận giai đoạn Service ngày 2026-12-04.

## 1. Thành phần đã tạo

| Thành phần | Vai trò |
|---|---|
| [IAttendanceService](../SIMS/Interfaces/IAttendanceService.cs) | Bốn thao tác đọc lớp, đọc buổi, đọc phiếu và lưu |
| [IAttendanceRepository](../SIMS/Interfaces/IAttendanceRepository.cs) | Đọc dữ liệu tối thiểu và thêm/cập nhật trong giao dịch |
| [IAttendanceTransaction](../SIMS/Interfaces/IAttendanceTransaction.cs) | Commit; hủy giao dịch khi giải phóng mà chưa commit |
| [AttendanceService](../SIMS/Services/AttendanceService.cs) | Phân quyền, kiểm tra danh sách/trạng thái và điều phối giao dịch |
| DTO trong `SIMS/Models/` | Lớp, buổi, ghi danh, sinh viên, phiếu, trạng thái, request lưu và kết quả/lỗi |
| [AttendanceRepositoryException](../SIMS/Exceptions/AttendanceRepositoryException.cs) | Lỗi lưu trữ dự kiến; phân biệt xung đột dữ liệu với không thể đọc/ghi |

Các DTO dùng record, tách khỏi ViewModel hiển thị/form MVC. `AttendanceResult<T>` không chứa `IActionResult`; [AttendanceController](09_CONTROLLER_DIEM_DANH_DUNG_SERVICE.md) chuyển kết quả thành HTTP/View và ánh xạ `AttendanceError.RowIndex/Field` vào ModelState.

## 2. Quy tắc Service đã thực hiện

- Nhận `actorUserId` từ phía server và đọc lại role hiện tại qua Repository, chỉ cho `TEACHER` truy cập; Admin không tự có quyền điểm danh.
- Kiểm tra người phụ trách lớp trước khi đọc danh sách sinh viên. Buổi phải tồn tại và thuộc đúng lớp được chọn.
- Chỉ đưa vào phiếu sinh viên có ghi danh hợp lệ (`IsEligible`), role hiện tại là `STUDENT` và đúng lớp; mỗi sinh viên một dòng.
- Không có bản ghi thì trạng thái là `null`; giữ nguyên P/A/L đã lưu, giữ khả năng mã sinh viên null. Sắp buổi theo ngày/mã và sinh viên theo tên/mã định danh.
- Khi lưu, kiểm tra độc lập với DataAnnotations: request/danh sách không null hoặc rỗng, mã dương, không có dòng null/trùng, trạng thái chính xác là P/A/L. Không tự trim hoặc sửa mã trạng thái sai.
- So sánh toàn bộ tập sinh viên gửi lên với tập đủ điều kiện hiện tại; thiếu/thừa/ngoài lớp hoặc role/ghi danh đổi thì trả `RosterChanged`, không ghi dòng nào.
- Đọc lại quyền, phân công và ghi danh trong giao dịch, không dùng dữ liệu của lần mở phiếu trước đó làm căn cứ lưu.
- Ghi theo mã sinh viên, không theo vị trí dòng. Chỉ cập nhật/thêm các cặp buổi/sinh viên trong danh sách, giữ điểm danh cũ ngoài danh sách và các buổi khác.
- Không tự sửa dữ liệu điểm danh đã lưu bị trùng hoặc sai trạng thái; trả `DataConflict` trước khi ghi.
- Chỉ trả thành công sau khi commit. Lỗi lưu trữ được chuyển thành thông báo chung; hủy thao tác bằng `CancellationToken` tiếp tục được truyền ra ngoài và giao dịch phải rollback.

Khi lưu thành công, `Data` là số sinh viên đã xử lý, không phải số dòng được thêm mới. Khi có lỗi phải kiểm tra `Code`/`Succeeded`; không dùng `Data` làm kết quả lưu. Lỗi đọc dự kiến trả `DataUnavailable`, khác với đọc thành công nhưng không có dữ liệu.

## 3. Trách nhiệm của Repository EF khi tích hợp

Repository thực chỉ thao tác dữ liệu và giao dịch; các quy tắc của Service không được chuyển thành điều kiện riêng trong Controller.

1. DTO đã map sang Entity của nhóm. Role lấy từ User hiện tại; `IsEligible` dùng đúng Enrollment.Status `Active`, phối hợp Hiếu nếu chính sách thay đổi về sau. Không coi `ACTIVE`, `APPROVED` hoặc chuỗi có khoảng trắng là tương đương.
2. `BeginTransactionAsync` phải bao phủ các lệnh đọc và ghi trên cùng Repository/DbContext, dùng isolation/khóa phù hợp để quyền và ghi danh không đổi giữa lúc kiểm tra và commit. Một transaction chỉ bảo đảm rollback ghi nhưng không bảo vệ các dữ liệu đã kiểm tra là chưa đủ hợp đồng này.
3. `UpsertAsync` chỉ thêm/cập nhật và chưa commit; không xóa lịch sử. Database cần khóa ngoại và unique index `(ClassSessionId, StudentId)`.
4. `CommitAsync` hoàn tất toàn bộ lần lưu. `DisposeAsync` phải rollback nếu chưa commit thành công, kể cả khi lỗi ghi, lỗi commit hoặc hủy thao tác; không để lại các Entity đang chờ lưu làm ảnh hưởng yêu cầu sau.
5. Ánh xạ các lỗi database dự kiến sang `AttendanceRepositoryException`, dùng `IsConflict = true` cho xung đột phù hợp; lưu thông tin chẩn đoán trong log/inner exception. Không bọc lỗi lập trình hoặc `OperationCanceledException` thành lỗi lưu trữ chung.

Entity Attendance, Repository EF, DI và script bổ sung schema đã có trong ứng dụng chính, cùng kiểm thử SQL Server cho unique/FK/check, isolation và rollback. Preview và host demo bộ nhớ vẫn là công cụ riêng; test bộ nhớ không thay thế bằng chứng SQL.

## 4. Kiểm thử đã chạy

[AttendanceServiceTests](../SIMS.Tests/Unit/AttendanceServiceTests.cs) dùng [FakeAttendanceRepository](../SIMS.Tests/Fakes/FakeAttendanceRepository.cs) và [FakeAttendanceTransaction](../SIMS.Tests/Fakes/FakeAttendanceTransaction.cs) nằm trong project test. Bản giả tạo vùng ghi tạm rồi commit/rollback, không được đăng ký làm Repository cho ứng dụng.

Đã chạy **47 ca, 47 qua, 0 lỗi** trong project kiểm tra tạm .NET 10, biên dịch liên kết trực tiếp mã Service/DTO/interface và test trong repo, không sửa target của solution. Các nhóm kiểm tra gồm:

| Nhóm | Tình huống |
|---|---|
| Đọc | Lọc lớp/buổi, thứ tự ngày, dữ liệu rỗng, chưa điểm danh, đọc lại P/A/L, mã sinh viên null, ghi danh trùng |
| Quyền | Không có User, sai role, Admin, giảng viên khác; không trả danh sách hoặc lỗi dòng trước khi xác thực quyền |
| Dữ liệu gửi | Request/dòng null, danh sách rỗng, mã không hợp lệ, trạng thái thiếu/sai, dòng trùng, thiếu/thừa sinh viên |
| Dữ liệu hiện tại | Ghi danh/giảng viên/role thay đổi sau khi mở phiếu, sinh viên ngoài lớp hoặc không tồn tại, dữ liệu điểm danh cũ sai/trùng |
| Ghi | Đọc lại đúng, cập nhật/lưu lặp không thêm cặp khóa trong bản giả, đổi thứ tự dòng vẫn đúng người, giữ lịch sử và buổi khác |
| Lỗi | Giả lập lỗi sau dòng đầu, lỗi commit/xung đột, không đọc được dữ liệu, hủy trước khi bắt đầu hoặc trong lúc ghi |

Solution hiện dùng .NET 10 (thống nhất ngày 2026-12-06, xem `global.json`). Chạy nhóm Service trong solution:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~AttendanceServiceTests
```

## 5. Hướng dẫn hiện hành và phần phối hợp sau

- Khóa int, Entity, Repository SQL, DI và schema đã nối; database cũ dùng script bổ sung, không xóa dữ liệu. Các kiểm tra SQL nằm trong `Integration/AttendanceSqlServerTests.cs` và `DatabaseFlowAcceptanceTests.cs`.
- Helper InMemory và hướng dẫn cho cả nhóm ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md); InMemory chỉ dùng cho trường hợp phù hợp, không thay SQL Server bằng SQLite cho test cú pháp/khóa hiện tại.
- Ghép module của Hiếu/Thắng và nghiệm thu tích hợp toàn nhóm được để sau theo yêu cầu người dùng. Báo cáo P6/M4/D2 là công việc riêng, không được coi là hoàn thành cùng hướng dẫn này.
