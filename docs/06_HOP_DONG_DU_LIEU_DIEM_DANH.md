# Hợp đồng dữ liệu cho điểm danh

Hợp đồng này xác định dữ liệu module điểm danh của Ngọc nhận từ phần tài khoản của Đăng và phần đào tạo của Hiếu theo phân công mới. Cập nhật 2026-12-05: đã ánh xạ Entity từ main và tích hợp SQL Server; xem [triển khai và bằng chứng kiểm thử](11_DIEM_DANH_SQL_SERVER.md).

## 1. Dữ liệu đã có và phần cần xác nhận

| Nguồn | Hiện trạng | Cách dùng cho điểm danh |
|---|---|---|
| `User` của Đăng | Đã có `UserId: int`, `FullName: string`, `StudentCode: string?`, `Role: string` | Dùng `UserId` làm mã định danh cho sinh viên và giảng viên; tên/mã sinh viên chỉ để hiển thị |
| Tài khoản đăng nhập | Đã có claims `NameIdentifier` và `Role` | Lấy người thực hiện từ phía server; vai trò giảng viên là `TEACHER`, sinh viên là `STUDENT` |
| `ClassRoom` | Có `ClassId`, `Code`, `SubjectId`, `TeacherId: int?` | ClassRoomId ánh xạ ClassId; TeacherId null không đủ quyền điểm danh |
| `ClassSession` | Có `SessionId`, `ClassId`, `Date: DateTime`, `Topic`, `SlotNumber`, `StartTime`, `EndTime`, `Room` nullable | Ánh xạ mã/ngày/ca/giờ/phòng; thiếu ca/phòng thì hiển thị rõ, không tự gán dữ liệu |
| `Enrollment` | Có `UserId`, `ClassId`, `Status` mặc định `Active` | Chỉ đúng `Active` và User role `STUDENT` đủ điều kiện trong bản đầu |
| `Attendance` | Có `AttendanceId`, `ClassSessionId`, `UserId`, `Status`, `Note: string?`; đã nối EF | Lưu P/A/L và ghi chú tùy chọn theo cặp buổi/sinh viên, có unique index và check constraint |

Nguồn đối chiếu: [mô hình dữ liệu dự kiến](01_KE_HOACH_VA_CAU_TRUC.md), [phân công module](02_PHAN_CONG_4_NGUOI.md), [User hiện có](../SIMS/SimsDB/Entities/User.cs) và [claims đăng nhập](../SIMS/Controllers/LoginController.cs).

Tên DTO dưới đây giữ ổn định với Service và được Repository ánh xạ sang Entity chung. `StudentId` và `TeacherId` dùng `User.UserId`; khóa lớp/buổi thật đều là `int`. Không tạo lại Entity lớp, buổi hoặc ghi danh. Chính sách Active theo Entity/Seeder hiện có, chưa phải xác nhận trao đổi ngoài cuộc trò chuyện với Hiếu.

## 2. Dữ liệu đọc cho màn hình

Các DTO bên dưới đã có trong `SIMS/Models/` và được Service sử dụng; ViewModel hiển thị được liệt kê ở cuối mục này. Dữ liệu chỉ chứa các trường cần dùng, không đưa toàn bộ Entity `User` hoặc `HashPassword` ra View. Mapping thực tế nằm trong `AttendanceRepository`.

### Danh sách lớp phụ trách

Một phần tử `AttendanceClassDto` gồm:

| Trường | Kiểu đề xuất | Quy định và nguồn |
|---|---|---|
| `ClassRoomId` | `int` | Khóa lớp, bắt buộc; ánh xạ từ khóa thật của `ClassRoom` |
| `ClassCode` | `string` | Mã lớp dùng làm nhãn lựa chọn; nguồn dự kiến `ClassRoom.Code` |
| `TeacherId` | `int` | Giảng viên phụ trách hiện tại, dùng cho Service kiểm tra quyền; không lấy từ form |
| `SubjectName` | `string?` | Join từ `Subject.Name` theo `ClassRoom.SubjectId` |

Server lọc theo giảng viên đăng nhập trước khi trả danh sách. Lớp không được phân công không xuất hiện. Không có lớp trả danh sách rỗng, không tạo lớp mẫu trong luồng sử dụng thật.

### Danh sách buổi học của lớp

Một phần tử `AttendanceSessionDto` gồm:

| Trường | Kiểu đề xuất | Quy định và nguồn |
|---|---|---|
| `ClassSessionId` | `int` | Khóa buổi học, bắt buộc |
| `ClassRoomId` | `int` | Khóa lớp chứa buổi học, bắt buộc |
| `SessionDate` | `DateOnly` | `DateOnly.FromDateTime(ClassSession.Date)`, không chuyển múi giờ |
| `TimeLabel` | `string?` | Nhãn buổi từ `ClassSession.Topic` |
| `SlotNumber` | `int?` | Ca 1–6, ánh xạ từ ClassSession |
| `StartTime` / `EndTime` | `TimeOnly?` | Giờ bắt đầu/kết thúc; ca có giá trị phải có đủ giờ hợp lệ |
| `Room` | `string?` | Phòng tùy chọn, tối đa 50 ký tự |
| `PresentCount` / `AbsentCount` / `LateCount` | `int` | Số Attendance đã lưu P/A/L cho đúng buổi, dùng trên thẻ; không phải tổng sinh viên đủ điều kiện hiện tại |

Chỉ lấy buổi của lớp được phép truy cập, sắp theo ngày rồi mã buổi để thứ tự ổn định. `TimeLabel` phục vụ hiển thị; ca/giờ/phòng đã được map, không dùng để tự tính muộn hoặc khóa quyền lưu. Phần nhập metadata từ module lớp của Hiếu sẽ ghép sau.

### Phiếu điểm danh của một buổi

`AttendanceSheetDto` gồm `Class` kiểu `AttendanceClassDto`, `Session` kiểu `AttendanceSessionDto` và `Students` là danh sách `AttendanceStudentDto`.

| Trường của mỗi sinh viên | Kiểu đề xuất | Quy định và nguồn |
|---|---|---|
| `StudentId` | `int` | Khóa `User.UserId`, bắt buộc; một người chỉ xuất hiện một lần |
| `StudentCode` | `string?` | Giữ khả năng null của User hiện có; giao diện có thể hiển thị “Chưa có mã” |
| `FullName` | `string` | Lấy từ User, không lấy từ nội dung form gửi lên |
| `Status` | `string?` | `P`, `A`, `L` nếu đã lưu; `null` khi chưa có bản ghi |
| `Note` | `string?` | Ghi chú của sinh viên trong buổi đó, tối đa 500 ký tự; null khi không có |

Danh sách sinh viên là kết quả ghép ghi danh hợp lệ với User có role `STUDENT`, rồi ghép trái với Attendance của đúng buổi. Không lấy toàn bộ người dùng có role Student trong hệ thống làm danh sách lớp. Sắp theo họ tên rồi `StudentId` để ổn định; không dựa vào mã sinh viên nullable để định danh.

Không có sinh viên hợp lệ thì `Students` rỗng. Người đã rút lớp có thể không còn xuất hiện theo chính sách danh sách hiện tại của bản đầu, nhưng bản ghi Attendance cũ vẫn được giữ. Mã trạng thái Attendance đã lưu ngoài P/A/L là lỗi dữ liệu cần xử lý; không đổi thành `null`, tự coi là Vắng hoặc cho ghi đè im lặng.

### ViewModel đã tạo cho màn hình

| ViewModel trong `SIMS/Models/` | Vai trò |
|---|---|
| `AttendanceViewModel` | Chứa `ClassRoomId`/`ClassSessionId` đang chọn (nullable khi chưa chọn), các danh sách `Classes`, `Sessions`, `Students`; các danh sách mặc định rỗng |
| `AttendanceClassViewModel` | Dữ liệu hiển thị tương ứng `AttendanceClassDto` |
| `AttendanceSessionViewModel` | Dữ liệu hiển thị tương ứng `AttendanceSessionDto` |
| `AttendanceStudentViewModel` | Dữ liệu hiển thị tương ứng `AttendanceStudentDto`; `Status = null` nghĩa là chưa điểm danh |

Khi tạo màn hình, lấy thông tin lớp/buổi được chọn từ các danh sách theo mã định danh. Controller chỉ nhận form lưu bên dưới cho thao tác POST, không nhận toàn bộ `AttendanceViewModel` làm dữ liệu đáng tin cậy.

## 3. Dữ liệu gửi khi lưu

`SaveAttendanceRequest` dự kiến gồm:

| Trường | Kiểu đề xuất | Quy định |
|---|---|---|
| `ClassRoomId` | `int` | Lớp đang chọn; server đối chiếu lại với lớp thật của buổi |
| `ClassSessionId` | `int` | Buổi đang chọn; server kiểm tra tồn tại và quyền |
| `Students` | Danh sách `SaveAttendanceStudentRequest` | Gửi đầy đủ danh sách đang điểm danh; không rỗng |

Mỗi `SaveAttendanceStudentRequest` có `StudentId: int`, `Status: string?` và `Note: string?` tùy chọn. Chỉ ghi dữ liệu sau khi mọi trạng thái thuộc P/A/L và mỗi ghi chú không quá 500 ký tự. Service kiểm tra độ dài trước khi trim; chuỗi trắng/rỗng thành null, các ghi chú khác được bỏ khoảng trắng đầu/cuối. Gửi Note rỗng/null để xóa ghi chú đã lưu.

Form MVC đã có `AttendanceFormViewModel` tương ứng `SaveAttendanceRequest`, và `AttendanceStudentFormViewModel` tương ứng từng dòng. DataAnnotations kiểm tra khóa dương, danh sách bắt buộc/không rỗng và trạng thái bắt buộc thuộc P/A/L. Khi tích hợp MVC, cần kiểm tra `ModelState.IsValid` để áp dụng validation cả các dòng trong danh sách. Service đã kiểm tra độc lập dữ liệu đầu vào, trùng sinh viên, quyền, tồn tại và ghi danh; ViewModel không truy cập database. Hai record `SaveAttendanceRequest` và `SaveAttendanceStudentRequest` đã được tạo cho Service, tách khỏi form MVC.

Ví dụ dữ liệu logic để dựng form/test, không phải cam kết về một HTTP API JSON mới:

```json
{
  "ClassRoomId": 10,
  "ClassSessionId": 101,
  "Students": [
    { "StudentId": 21, "Status": "P" },
    { "StudentId": 22, "Status": "A", "Note": "Nghỉ có phép" },
    { "StudentId": 23, "Status": "L" }
  ]
}
```

Người thực hiện và role do Controller lấy từ phiên đăng nhập, truyền riêng cho Service. Form không được quyết định `TeacherId`, họ tên, mã sinh viên, tư cách ghi danh hoặc quyền của người dùng. `ClassRoomId`, `ClassSessionId` và `StudentId` gửi lên đều phải được kiểm tra lại, kể cả khi nằm trong trường ẩn. Khi làm form MVC, giữ cơ chế anti-forgery cho thao tác POST như quy ước hiện có.

## 4. Các thao tác Service và dữ liệu cần từ Repository

`IAttendanceService` và `AttendanceService` đã có bốn thao tác dưới đây, nhận `actorUserId` từ tài khoản đã xác thực và hỗ trợ `CancellationToken`. Service đọc lại role hiện tại qua Repository; không tin role hoặc mã giảng viên gửi trong form. Service phụ thuộc `IAttendanceRepository`, không truy cập DbContext trực tiếp.

| Thao tác | Đầu vào | Kết quả thành công |
|---|---|---|
| `GetClassesAsync` | Người thực hiện đã xác thực | Danh sách `AttendanceClassDto` thuộc quyền phụ trách |
| `GetSessionsAsync` | Người thực hiện, `ClassRoomId` | Danh sách `AttendanceSessionDto` của lớp |
| `GetSheetAsync` | Người thực hiện, `ClassRoomId`, `ClassSessionId` | Một `AttendanceSheetDto` với danh sách và trạng thái hiện tại |
| `SaveAsync` | Người thực hiện, `SaveAttendanceRequest` | Kết quả lưu toàn bộ danh sách thành công |

Repository cung cấp lớp và người phụ trách hiện tại, buổi và lớp tương ứng, danh sách ghi danh kèm dữ liệu User tối thiểu, các Attendance hiện có và thao tác thêm/cập nhật cả danh sách. DTO được ánh xạ từ Entity chung; không yêu cầu Hiếu đổi tên cột theo DTO.

Interface Repository có projection `AttendanceEnrollmentDto` với `ClassRoomId`, `StudentId`, `StudentCode`, `FullName`, `Role` hiện tại và `IsEligible`. Repository EF ánh xạ `IsEligible` bằng so sánh ordinal `Enrollment.Status == "Active"`; Service yêu cầu cả `IsEligible = true` và `Role = STUDENT`, đồng thời loại trùng sinh viên. Các bản ghi điểm danh dùng `AttendanceMarkDto(StudentId, Status)`.

Khi lưu, Service kiểm tra lại quyền và dữ liệu hiện tại, so sánh tập `StudentId` gửi lên với tập đủ điều kiện, kiểm tra dòng trùng và trạng thái, rồi mới yêu cầu ghi. Không dùng danh sách đã đọc từ lần mở trang làm bằng chứng quyền hoặc ghi danh lúc lưu. Phần Repository/database phải bảo đảm tính toàn vẹn của cả lần ghi, unique index trên cặp `(ClassSessionId, StudentId)` và không xóa bản ghi ngoài danh sách gửi lên. Tích hợp cần xử lý thay đổi quyền/ghi danh trong lúc ghi bằng phạm vi đọc/ghi nhất quán, không chỉ dựa vào việc vô hiệu hóa nút trên giao diện.

`SaveAsync` mở giao dịch qua `IAttendanceTransaction` trước khi đọc lại dữ liệu, gọi `UpsertAsync` rồi chỉ commit sau khi mọi kiểm tra và ghi đều thành công. Repository EF đã dùng Serializable và rollback khi Dispose mà chưa commit; đã có test trên SQL Server thật. Xem [tài liệu tích hợp](11_DIEM_DANH_SQL_SERVER.md) về xử lý lỗi và schema.

## 5. Hợp đồng kết quả và lỗi

Kết quả Service là DTO/enum, không phải `IActionResult`. Controller chuyển kết quả thành View, thông báo hoặc phản hồi HTTP phù hợp. Các mã dưới đây là tên dự kiến cho kết quả nghiệp vụ, không phải exception tự động được ném ra.

| Kết quả | Ý nghĩa | Cách dùng |
|---|---|---|
| `Success` | Đọc hoặc lưu thành công | Kèm dữ liệu khi đọc; sau khi lưu, tải lại phiếu từ dữ liệu đã lưu |
| `Forbidden` | Sai vai trò hoặc không phụ trách lớp | Không kèm danh sách sinh viên hoặc dữ liệu phiếu |
| `NotFound` | Không tìm thấy lớp/buổi trong phạm vi được phép truy cập | Thông báo không tìm thấy; không trả phiếu |
| `InvalidRequest` | Khóa không hợp lệ, quan hệ lớp/buổi sai, danh sách rỗng/trùng hoặc trạng thái sai | Không ghi dòng nào; có lỗi chung hoặc lỗi dòng để sửa |
| `RosterChanged` | Danh sách gửi lên thiếu/thừa người so với danh sách đủ điều kiện hiện tại | Không ghi; yêu cầu tải lại danh sách |
| `DataConflict` | Vi phạm duy nhất do yêu cầu đồng thời hoặc dữ liệu hiện có không hợp lệ | Không ghi một phần, yêu cầu tải lại; không tự sửa dữ liệu cũ |
| `DataUnavailable` | Repository không thể đọc dữ liệu | Không trả danh sách rỗng như một kết quả thành công; cho phép thử lại |
| `SaveFailed` | Không thể hoàn thành ghi dữ liệu | Không báo thành công hoặc lộ lỗi database; cho thử lại |

Lỗi dòng dự kiến có `RowIndex` (vị trí dòng trong request, bắt đầu từ 0), `Field` (`StudentId` hoặc `Status`) và `Message` bằng tiếng Việt. Lỗi dòng chỉ được trả sau khi đã xác thực quyền với lớp/buổi; không đưa tên hoặc thông tin sinh viên ngoài lớp vào thông báo. Lỗi cả phiếu không cần `RowIndex`. Controller tự xử lý trường hợp chưa đăng nhập trước khi gọi các thao tác này.

Không có lớp/buổi/sinh viên là kết quả đọc thành công với danh sách rỗng, khác lỗi không có quyền. Khi truy cập lớp ngoài quyền, từ chối trước khi tải danh sách hoặc trả chi tiết buổi để tránh lộ dữ liệu. Nếu không lấy được dữ liệu phụ thuộc, không giả thành danh sách rỗng.

Kết quả thực tế là `AttendanceResult<T>` với `Code`, `Succeeded`, `Data` và `Errors`. Chỉ dùng `Data` khi `Succeeded = true`; với lưu thành công, `T` là `int` và biểu diễn số sinh viên đã xử lý, không phải số bản ghi mới. Lỗi được biểu diễn bằng `AttendanceError` theo cấu trúc đã nêu.

## 6. Dữ liệu mẫu cho các bước tiếp theo

| Nhóm mẫu | Dữ liệu | Mục đích |
|---|---|---|
| Lớp và giảng viên | Lớp 10 do giảng viên 5 phụ trách; lớp 11 do giảng viên 6 phụ trách | Kiểm tra chỉ thấy lớp của mình và từ chối truy cập chéo |
| Buổi học | Buổi 101 và 102 thuộc lớp 10; buổi 201 thuộc lớp 11 | Kiểm tra đổi buổi và sai quan hệ lớp/buổi |
| Sinh viên | User 21, 22, 23 hợp lệ trong lớp 10; User 24 ngoài lớp | Kiểm tra đủ danh sách và chặn sinh viên ngoài lớp |
| Kết quả | Buổi 101 chưa có bản ghi; buổi 102 có P/A/L cho 21/22/23 | Kiểm tra trạng thái ban đầu, tải lại và cập nhật |
| Thiếu dữ liệu hiển thị | User 23 có `StudentCode = null` | Kiểm tra vẫn định danh và lưu bằng `StudentId` |
| Trạng thái rỗng/thay đổi | Giảng viên không có lớp, lớp chưa có buổi, lớp chưa có sinh viên; danh sách đổi trước khi lưu | Kiểm tra trạng thái rỗng và `RosterChanged` |

Các mã trên chỉ là dữ liệu giả cho giao diện/test; không thêm User/lớp mẫu vào database ứng dụng ở bước này. Dữ liệu mẫu đặt ở thành phần phục vụ demo/test khi triển khai, không làm phương án dự phòng âm thầm nếu database thật lỗi.

## 7. Các điểm phối hợp và giới hạn còn lại

| Nội dung | Người phối hợp | Hướng xử lý trước khi có xác nhận |
|---|---|---|
| Trạng thái Enrollment nào đủ điều kiện điểm danh | Hiếu | Bản đầu chỉ đúng `Active` theo Entity/Seeder; cần phối hợp nếu module ghi danh thêm trạng thái |
| User đổi role | Đăng | Service đã đọc lại role trong database; chưa thay cơ chế thu hồi cookie chung |
| Ngày, giờ/ca học và nhãn lớp/môn | Hiếu | Schema/DTO/View đã hỗ trợ ca/giờ/phòng nullable; phần quản lý lớp cần nhập metadata khi ghép sau |
| Ghi danh/rút lớp sau ngày buổi học | Hiếu | Theo DD10 dùng danh sách hiện tại, giữ bản ghi cũ; roster lịch sử chưa có |
| Schema toàn nhóm | Đăng | Đã có DI/index/check; database cũ dùng script bổ sung không xóa dữ liệu; quy trình migrations chung chưa triển khai |

Đã có ViewModel, DTO, Service, Controller, Repository/giao dịch EF, Entity Attendance và DI/menu trong ứng dụng chính. Sau đổi UI theo prototype, solution .NET 11 có **144/144 test qua**, gồm 23 test SQL Server; smoke ứng dụng chính 21 kiểm tra qua, Chrome 20 kiểm tra tương tác/responsive qua. Preview vẫn chỉ dùng mẫu. Không tuyên bố đã nhận xác nhận tích hợp từ thành viên khác; xem tài liệu 11 về bằng chứng và giới hạn.
