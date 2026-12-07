# 20 – Bài tập, Nộp bài, Chấm điểm, Báo cáo, Học liệu (THẮNG)

Module của THẮNG trên nhánh `feat/thang-assignment`. Bám màn hình trong `prototype/index.html`
(teacher-assignments, teacher-grading, student-assignments, student-quiz-take, student-grades, admin-analytics, materials).

## 1. Màn hình và quyền

| Đường dẫn | Ai dùng | Việc |
|---|---|---|
| `/Assignment` | GV (Admin chỉ xem) | Danh sách bài, lọc theo tên/lớp/loại; tạo, sửa, xem chi tiết, xóa bài chưa có ai nộp |
| `/Assignment/Create`, `/Assignment/Edit/{id}` | GV | Bài **tự luận** (file đề tùy chọn) hoặc **quiz** (ngân hàng câu hỏi `mcq` / `code_reading` / `fill_blank`) |
| `/Grading/Index/{assignmentId}` | GV phụ trách lớp | Sĩ số, đã nộp/chưa nộp/chờ chấm, lọc + tìm, công bố điểm |
| `/Grading/Submission/{submissionId}` | GV phụ trách lớp | Xem bài PDF ngay trên trang và **vẽ chấm** lên bài, nhập điểm + nhận xét, SV trước/tiếp |
| `/Submission` , `/Submission/Details/{id}` | SV | Danh sách bài của lớp đang học; nộp PDF tự luận, xem kết quả |
| `/Submission/Quiz/{id}` | SV | Làm quiz, nộp 1 lần, chấm ngay |
| `/Submission/Grades` | SV | Bảng điểm theo lớp, điểm TB quy về thang 10, tín chỉ đang học |
| `/Report` | Admin (toàn trường), GV (lớp mình) | Tab Điểm số / Chuyên cần (+ Khóa học / Người dùng cho Admin), thẻ thống kê, biểu đồ, bảng, xuất CSV/PDF |
| `/Material` | GV đăng/xóa của mình; SV tải môn đang học | Học liệu theo môn |

Link menu cũ `/Modules/Assignments|Grades|Reports|Materials` vẫn chạy: `ModulesController` chuyển hướng theo vai trò.

## 2. Quy tắc nghiệp vụ chính

- **Giao bài:** chỉ lớp GV đang phụ trách; tiêu đề ≤ 200; thang điểm 0 < x ≤ 1000 (số thực); hạn nộp phải ở tương lai khi tạo.
  Quiz cần ≥ 1 câu; câu A–D cần ≥ 2 phương án và đáp án đúng nằm trong phương án đã nhập; câu điền khuyết nhận nhiều đáp án cách nhau bởi `|`.
- **Sửa khi đã có bài nộp:** không đổi được lớp, loại bài và câu hỏi (tránh lệch điểm đã chấm); vẫn đổi được tiêu đề, mô tả, hạn nộp.
- **Thông báo:** sau khi bài tập đã commit mới gọi `IAssignmentNotificationService.PublishCreatedAsync` của NGỌC
  ([tài liệu 13](13_TICH_HOP_THONG_BAO_SAU_KHI_LUU_BAI_TAP.md)). Gửi lỗi thì bài vẫn được lưu, GV thấy banner cảnh báo và log ghi mã lỗi.
- **Ai là sinh viên của lớp:** `Role` đúng `STUDENT` và `Enrollment.Status` đúng `Active` (so sánh nhị phân, giống module điểm danh).
- **Nộp tự luận:** PDF ≤ 5MB (kiểm tra cả đuôi và 5 byte đầu `%PDF-`) + ghi chú ≤ 2000; nộp lại được trước hạn khi chưa được chấm, file cũ bị xóa.
- **Quiz:** nộp 1 lần trước hạn; câu bỏ trống tính sai; chấm ngay, lưu `SubmissionDetails` + điểm + thời điểm chấm.
  Đáp án/giải thích chỉ hiện cho SV khi bài bật “Cho xem đáp án”.
- **Hiện điểm cho SV:** quiz hiện ngay; tự luận chỉ hiện sau khi GV bấm **Công bố điểm** (`GradesPublishedAt`).
- **Xóa bài tập:** chỉ GV phụ trách lớp, và chỉ khi chưa có bài nộp (để không mất điểm của SV); nút Xóa chỉ hiện trong trường hợp đó.
  Xóa trong một transaction: câu hỏi, dữ liệu thông báo/nhắc hạn của bài (`student_notifications`, `assignment_deadline_reminders`,
  `assignment_notification_recipients`, `assignment_notification_events`, đều là khóa ngoại Restrict), rồi bài tập; xong mới xóa file đề.
- **Vẽ chấm bài tự luận:** trang chấm dùng pdf.js (CDN) hiển thị từng trang PDF, phía trên là lớp canvas với công cụ Vẽ, Thẳng, Ô vuông,
  Mũi tên, Đánh dấu, Viết chữ, chọn màu/độ dày, Hoàn tác, Xóa hết (`wwwroot/js/grading-canvas.js`). Khi bấm **Lưu điểm** mà có nét vẽ,
  mỗi trang (bài + nét chấm) được gửi lên dạng ảnh JPEG; server kiểm tra (≤ 60 trang, mỗi trang ≤ 4MB, đúng chữ ký JPEG/PNG),
  ghép thành PDF bằng QuestPDF (`AnnotatedPdfBuilder`), lưu ở `uploads/graded/` vào `Submission.GradedCanvasPath` và xóa bản cũ.
  Có bản đã chấm thì trang mở bản đó để vẽ tiếp; nút "Bản gốc" quay về file của SV, ô "Gỡ bản đã vẽ chấm" để bỏ bản đã chấm.
  SV chỉ thấy và tải được "bài đã chấm" khi điểm đã được hiện (sau **Công bố điểm**). Không vẽ gì thì lưu điểm như cũ.
- **Tải file:** đi qua controller có kiểm tra quyền; file lưu trong `SIMS/App_Data/uploads/` (đã `.gitignore`), đường dẫn thoát khỏi thư mục này bị chặn.

## 3. Design pattern

**Strategy – chấm bài theo loại** (`SIMS/Patterns/Strategy/`):
`IAssignmentGrader` có `EssayGrader` (điểm GV nhập, kiểm tra 0..MaxScore) và `QuizGrader` (điểm = số câu đúng × thang / số câu, làm tròn 2 chữ số).
`GradingService.Grade(type, input)` chọn grader có `AssignmentType` trùng loại bài; loại không có grader → `NotSupportedException`.
Thêm loại bài mới = thêm 1 class grader + 1 dòng DI, không sửa service (OCP).

**Factory – xuất báo cáo** (`SIMS/Patterns/Factory/`):
`ReportExporterFactory.Create("csv" | "pdf")` trả `CsvReportExporter` (UTF-8 BOM, RFC 4180, chống công thức Excel) hoặc `PdfReportExporter` (QuestPDF, A4 ngang).
Định dạng khác → `NotSupportedException`, controller trả 400.

## 4. Thay đổi schema và file chung

- Migration `ChangeScoresToDouble`: `assignments.MaxScore` và `submissions.Score` từ `int` sang `float` (nới kiểu, không mất dữ liệu khi nâng cấp). App tự chạy migration khi khởi động.
- Gói mới: `QuestPDF` (giấy phép Community).
- File chung có đụng: `Program.cs` (khối DI `// THẮNG`), `_Layout.cshtml` (link menu + trạng thái active), `ModulesController` (chuyển hướng),
  `.gitignore` (`SIMS/App_Data/`), `SIMS.Tests/Fakes/NotificationsHttpTestHost.cs` (thêm tham số tùy chọn `configure`, không đổi hành vi cũ).

## 5. Dữ liệu demo (`ThangSeeder`, Order 200)

Gắn vào lớp `CLS01` (teacher@sims.edu dạy, an@sims.edu học, mật khẩu `123456`): `T-BT01` tự luận, `T-QZ01` quiz 4 câu đủ 3 loại,
`T-QZ00` quiz đã đóng kèm bài của an@sims.edu được chấm bằng `QuizGrader` (7.5/10). Chạy lại không tạo trùng.

## 6. Kiểm thử

```bash
dotnet test SIMS.Tests -c Release --filter "FullyQualifiedName~Coursework"
```

- Unit (`SIMS.Tests/Unit/Coursework/`, fake ở `Fakes/Coursework/`): grader, chọn grader, factory/CSV/PDF, quy tắc Assignment/Submission/Grading service (gồm xóa bài, vẽ chấm: ghép PDF, từ chối file không phải ảnh, gỡ bản chấm, SV chỉ tải sau công bố), seeder chạy 2 lần, chặn path traversal.
- SQL Server (`Integration/CourseworkSqlServerTests.cs`): truy vấn thật (Active nhị phân, chống nộp trùng, báo cáo theo GV/ngày, xóa bài dọn hết bảng thông báo).
- HTTP (`Integration/CourseworkHttpTests.cs`): đăng nhập 3 vai trò, render mọi trang, tạo quiz qua form (thang 7.5), chấm 8.5, SV làm quiz, xuất CSV/PDF, định dạng lạ 400.
