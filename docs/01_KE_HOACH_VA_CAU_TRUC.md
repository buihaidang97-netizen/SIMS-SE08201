# 01 – Kế hoạch & Cấu trúc project

**Trạng thái 2026-12-06:** solution thực tế là `SIMS.slnx`, web/test dùng **.NET 10** (SDK ghim trong `global.json`) và **EF Core 10** với SQL Server; schema quản lý bằng **EF Migrations**. Bảy màn của Ngọc, Observer SQL và nhắc hạn hai mốc đã triển khai; xem [tài liệu15](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md). Cây thư mục dưới đây là khung thiết kế toàn nhóm, không khẳng định tất cả module của Hiếu/Thắng đã có. Hướng dẫn và helper test chung ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md).

## 1. Phạm vi (Scope) – bản Core SIMS

Làm **đúng đủ** để ăn trọn tiêu chí ASM2, không ôm cả LMS khổng lồ. Các module trong phạm vi:

| Nhóm chức năng | Nội dung |
|---|---|
| Xác thực & phân quyền | Đăng nhập, đăng xuất, 3 vai trò **Admin / Teacher / Student** |
| Quản lý tổ chức đào tạo | User, Major (ngành), Subject (môn), ClassRoom (lớp), ClassSession (buổi học) |
| Ghi danh | Enrollment – sinh viên đăng ký lớp, áp các **quy tắc nghiệp vụ** (ngành khớp, còn chỗ, không trùng, giới hạn tín chỉ) |
| Bài tập & nộp bài | Assignment, Submission, chấm điểm (Grading) |
| Điểm danh | Attendance theo buổi học |
| Báo cáo | Xuất danh sách lớp/điểm ra CSV / PDF |

**Ngoài phạm vi (không làm ở ASM2):** AI tutor, dự đoán nguy cơ bỏ học (ML), RAG, chatbot hỗ trợ BTEC, discussion/forum, ticket. (Đây là phần nâng cao của bản LMS, không thuộc yêu cầu ASM2.)

## 2. Công nghệ & kiến trúc

- **ASP.NET Core MVC (.NET 10)** – Razor Views.
- **Entity Framework Core 10** – truy cập dữ liệu, schema bằng **EF Migrations** (`SIMS/SimsDB/Migrations/`).
- **xUnit** – automatic testing (unit + integration).
- **Dependency Injection** sẵn có của ASP.NET Core, cấu hình trong `Program.cs`.

Kiến trúc **3 tầng + DI**, đúng như repo của thầy:

```
Request → Controller → Service (Interface) → Repository (Interface) → DbContext → Database
                 ↑ nhận HTTP        ↑ logic nghiệp vụ     ↑ truy vấn EF       ↑ bảng
```

- **Controller**: chỉ nhận request, gọi Service, trả View/JSON. Không chứa logic nghiệp vụ, không truy cập DB trực tiếp.
- **Service**: chứa quy tắc nghiệp vụ (vd: quy tắc ghi danh). Phụ thuộc vào **Interface của Repository**, không phụ thuộc EF.
- **Repository**: chỉ truy vấn/ghi dữ liệu qua `DbContext`.
- **Entities**: lớp map tới bảng DB. **ViewModel/DTO** (trong `Models/`) mới là thứ đẩy ra View.

> Lý do chia tầng = để đạt **SOLID (SRP, DIP)** và dễ **test** – xem [`03_QUY_UOC_CODE.md`](03_QUY_UOC_CODE.md).

## 3. Cấu trúc thư mục đầy đủ

```
SIMS.slnx
├─ SIMS/                              ← Web project (ASP.NET Core MVC)
│  ├─ Program.cs                      ← cấu hình DI + pipeline (ĐĂNG)
│  ├─ appsettings.json                ← connection string
│  ├─ Controllers/
│  │  ├─ HomeController.cs            (ĐĂNG)
│  │  ├─ LoginController.cs           (ĐĂNG)
│  │  ├─ Admin/
│  │  │  ├─ UserController.cs         (ĐĂNG)
│  │  │  ├─ MajorController.cs        (HIẾU)
│  │  │  ├─ SubjectController.cs      (HIẾU)
│  │  │  ├─ ClassController.cs        (HIẾU)
│  │  │  └─ ReportController.cs       (THẮNG)
│  │  ├─ Teacher/
│  │  │  ├─ AssignmentController.cs   (THẮNG)
│  │  │  ├─ GradingController.cs      (THẮNG)
│  │  │  └─ AttendanceController.cs   (NGỌC)
│  │  └─ Student/
│  │     ├─ DashboardController.cs    (ĐĂNG)
│  │     ├─ EnrollmentController.cs   (HIẾU)
│  │     └─ SubmissionController.cs   (THẮNG)
│  ├─ Interfaces/                     ← 1 interface cho mỗi Service & Repository
│  │  ├─ IUserService.cs / IUserRepository.cs            (ĐĂNG)
│  │  ├─ IEnrollmentService.cs / IEnrollmentRepository.cs (HIẾU)
│  │  ├─ IClassService.cs / IClassRepository.cs           (HIẾU)
│  │  ├─ IAssignmentService.cs / IAssignmentRepository.cs (THẮNG)
│  │  ├─ IGradingService.cs                                (THẮNG)
│  │  ├─ IReportService.cs                                 (THẮNG)
│  │  └─ IAttendanceService.cs / IAttendanceRepository.cs  (NGỌC)
│  ├─ Services/                       ← cài đặt các Interface Service
│  ├─ Repositories/                   ← cài đặt các Interface Repository
│  ├─ Models/                         ← ViewModel / DTO (KHÔNG phải entity)
│  │  ├─ LoginViewModel.cs            (ĐĂNG)
│  │  ├─ EnrollmentViewModel.cs       (HIẾU)
│  │  └─ ...
│  ├─ Patterns/                       ← 4 design pattern phục vụ M3
│  │  ├─ Factory/                     ReportExporterFactory, IReportExporter, Csv/PdfReportExporter (THẮNG)
│  │  ├─ Strategy/                    IAssignmentGrader, EssayGrader, QuizGrader                    (THẮNG)
│  │  ├─ Observer/                    IAssignmentObserver, AssignmentPublisher, StudentNotifier     (NGỌC)
│  │  └─ Adapter/                     (repository đã là adapter trên DbContext – ghi chú ở đây)    (ĐĂNG)
│  ├─ SimsDB/
│  │  ├─ SimsDbContext.cs             ← DbSet cho mọi entity (ĐĂNG tạo khung, mỗi người thêm DbSet của mình)
│  │  ├─ Entities/
│  │  │  ├─ User.cs                   (ĐĂNG)
│  │  │  ├─ Major.cs / Subject.cs / MajorSubject.cs      (HIẾU)
│  │  │  ├─ ClassRoom.cs / ClassSession.cs / Enrollment.cs (HIẾU)
│  │  │  ├─ Assignment.cs / Submission.cs                (THẮNG)
│  │  │  └─ Attendance.cs                                 (NGỌC)
│  │  └─ Seed/DbSeeder.cs             ← tạo dữ liệu mẫu lớn để demo "large dataset" (cả nhóm góp)
│  ├─ Views/
│  │  ├─ Shared/_Layout.cshtml        (ĐĂNG)
│  │  ├─ Login/  Admin/  Teacher/  Student/   (mỗi người làm View cho module mình)
│  │  ├─ _ViewImports.cshtml / _ViewStart.cshtml
│  └─ wwwroot/                        ← css, js, lib (Bootstrap)
│
└─ SIMS.Tests/                        ← Test project (xUnit)                     (khung: NGỌC)
   ├─ Unit/                           ← mỗi người viết test cho Service của mình
   ├─ Integration/                    ← test SQL Server và HTTP qua host riêng
   ├─ Helpers/                        ← InMemoryTestDatabase cho test EF đơn giản
   ├─ Fakes/                          ← repository giả, đồng hồ, host và fixture SQL riêng
   └─ SIMS.Tests.csproj
```

Chữ `(TVx)` = người chịu trách nhiệm chính file đó – chi tiết ở [`02_PHAN_CONG_4_NGUOI.md`](02_PHAN_CONG_4_NGUOI.md).

## 4. Mô hình dữ liệu (các bảng chính)

| Entity | Trường chính | Quan hệ |
|---|---|---|
Schema bám theo `lms.sql` (LMS ở ASM1), bỏ các bảng ngoài phạm vi (AI, BTEC, risk, policy, discussion). Tên bảng SQL ghi trong ngoặc.

| Entity (bảng) | Trường chính | Quan hệ | Người phụ trách |
|---|---|---|---|
| **User** (`users`) | UserId, Email, HashPassword, FullName, Role (ADMIN/TEACHER/STUDENT), StudentCode, MajorId, DateOfBirth, Gender, Address, Phone, Avatar, **Status (Active/Inactive)**, CreatedAt, UpdatedAt | thuộc 1 Major | ĐĂNG |
| **Major** (`majors`) | MajorId, Code, Name, Description | nhiều Subject (qua MajorSubject), nhiều User | HIẾU |
| **MajorSubject** (`majors_subjects`) | MajorSubjectId, MajorId, SubjectId (unique cặp) | nối Major ↔ Subject | HIẾU |
| **Subject** (`subjects`) | SubjectId, Code, Name, Credits, Description, MajorId, PrerequisiteId | thuộc Major, môn tiên quyết | HIẾU |
| **ClassRoom** (`classrooms`) | ClassId, Code, Name, SubjectId, MajorId, TeacherId, Capacity, Semester, StartDate, EndDate, TotalSessions, Status (0 chưa mở/1 đang học/2 đã đóng) | thuộc 1 Subject, 1 Teacher | HIẾU |
| **Room** (`rooms`) | RoomId, Name (unique), Capacity, Location | phòng học | HIẾU |
| **Slot** (`slots`) | SlotId, SlotNumber (1–6), StartTime, EndTime, Label | ca học | HIẾU |
| **ClassSession** (`class_sessions`) | SessionId, ClassId, Date, Topic, SlotId, RoomId (+ SlotNumber/StartTime/EndTime/Room cho module điểm danh) | thuộc 1 ClassRoom | HIẾU / NGỌC |
| **Enrollment** (`enrollments`) | EnrollmentId, UserId, ClassId (unique cặp), EnrolledAt, Status | nối Student ↔ ClassRoom | HIẾU |
| **Assignment** (`assignments`) | AssignmentId, ClassId, Title, Type (Essay/Quiz), Description, AttachmentPath, MaxScore, Deadline, ShowAnswers, GradesPublishedAt, CreatedAt | thuộc 1 ClassRoom | THẮNG |
| **Question** (`questions`) | QuestionId, AssignmentId, Content, QuestionType, OptionA–D, CorrectAnswer, CorrectText, Explanation | câu hỏi quiz | THẮNG |
| **Submission** (`submissions`) | SubmissionId, AssignmentId, UserId (unique cặp), Content, SubmitFilePath, OtherFilePath, GradedCanvasPath, Feedback, Score, SubmittedAt, GradedAt | thuộc 1 Assignment, 1 Student | THẮNG |
| **SubmissionDetail** (`submission_details`) | DetailId, SubmissionId, QuestionId, SelectedOption, AnswerText | câu trả lời quiz | THẮNG |
| **Material** (`materials`) | MaterialId, SubjectId, UserId, Title, FilePath, Description | học liệu theo môn | THẮNG |
| **Attendance** (`attendances`) | AttendanceId, ClassSessionId, UserId (unique cặp), Status (P/A/L), **Note**, AttendanceTime, IsRestored, RestoredAt, RestoredBy, RestoreReason | thuộc 1 ClassSession, 1 Student | NGỌC |
| Thông báo (`student_notifications`, `assignment_notification_*`, `assignment_deadline_reminders`, `announcements`, `announcement_recipients`) | xem tài liệu 12–15 | Observer | NGỌC |

## 5. Database

Mặc định **SQL Server LocalDB** (giống hệt thầy):

- `appsettings.json`: `"DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=SIMS;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"`
- `Program.cs`: `options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))`
- Package: `Microsoft.EntityFrameworkCore.SqlServer`
- Cần cài **SQL Server Express/LocalDB** (có sẵn khi cài Visual Studio).
- Schema quản lý bằng **EF Migrations** (`SIMS/SimsDB/Migrations/`, migration đầu tiên `InitialCreate`). Khi chạy, `Program.cs` gọi `Database.Migrate()` rồi `DbSeeder.Seed(...)`. Seeder nạp 15 bản/bảng nghiệp vụ (riêng `slots` có 6 ca) khi chưa có user, ngày mẫu trong tháng 12/2026.
- Thêm/sửa entity hoặc cột: cài công cụ `dotnet tool install --global dotnet-ef --version 10.*`, rồi chạy `dotnet ef migrations add <TenMigration> --project SIMS --output-dir SimsDB/Migrations`, commit kèm file migration. Không sửa migration đã merge vào `main`; cần đổi thì tạo migration mới.
- Database cũ tạo bằng `EnsureCreated()` (chưa có bảng `__EFMigrationsHistory`) không nâng cấp được bằng migration: sao lưu, rồi xóa/đổi tên database `SIMS` để app tạo lại từ migration. Các script trong `tools/sql/` chỉ còn giá trị lịch sử/kiểm thử nâng cấp, không còn là cách cập nhật schema chính.

> Service phụ thuộc interface Repository là minh chứng DIP. Cài đặt Repository SQL hiện dùng collation, transaction và khóa riêng SQL Server; đổi provider cần cài đặt/kiểm thử tương ứng, không mặc định InMemory hoặc SQLite thay thế được SQL Server.

## 6. Map tiêu chí ASM2 → việc làm

| Tiêu chí | Yêu cầu | Làm ở đâu |
|---|---|---|
| **P5** | Xây app xử lý dataset lớn theo thiết kế | Toàn bộ app + `DbSeeder` tạo nhiều bản ghi |
| **P6** | Khảo sát các phương pháp test tự động | Báo cáo Activity 1 + `SIMS.Tests` (unit/integration/e2e) |
| **P7** | Cài đặt test tự động | Mỗi người viết test cho module mình; NGỌC dựng khung |
| **M3** | Đánh giá SOLID + clean code + patterns trên app | Thư mục `Patterns/` + báo cáo; mỗi người nêu pattern mình dùng |
| **M4** | So sánh công cụ test tự tạo vs của hãng | Báo cáo (NGỌC chủ trì): xUnit (hãng) vs helper/test tự viết |
| **D2** | Phân tích lợi/hại các hình thức test, có ví dụ từ app | Báo cáo (cả nhóm góp ví dụ từ test thật) |

## 7. Lịch trình gợi ý (4 tuần)

| Tuần | Mục tiêu |
|---|---|
| 1 | ĐĂNG dựng nền (solution, DbContext, Auth, Layout, DI). Cả nhóm thống nhất entity & quy ước. |
| 2 | Mỗi người code module: entity → repository → service → controller → view (trên nhánh riêng). |
| 3 | Hoàn thiện chức năng + viết **test tự động** cho module của mình. Seed dữ liệu lớn. |
| 4 | Tích hợp, sửa bug, viết báo cáo (Activity 1/2/3, M3/M4/D2), quay demo, nộp. |
