# 02 – Phân công chi tiết 4 người

Chia theo **lát cắt chức năng**: mỗi người làm **trọn gói** từ Entity → Repository → Service → Controller → View → Test cho module của mình. Như vậy ai cũng thực hành đủ 3 tầng, và ít đụng file nhau (ít conflict Git).

> Mỗi người là **owner** module của mình: tự code, tự viết test, tự viết phần báo cáo tương ứng. Thứ tự tên gán mặc định — nhóm có thể hoán vai nếu muốn.
>
> **Tên class/file liệt kê bên dưới chỉ là gợi ý, KHÔNG bắt buộc.** Mỗi người tự đặt tên theo **quy ước chung** ở [03 – Quy ước code](03_QUY_UOC_CODE.md#1-đặt-tên) (PascalCase, interface có tiền tố `I`, 1 class = 1 file trùng tên class, để đúng thư mục theo tầng). Miễn giữ đúng quy ước là được, không phải copy y hệt tên ở đây.

---

## ĐĂNG — Nền tảng, Xác thực & Vai trò (Team Lead / Integrator)

**Vai trò:** dựng khung trước cho cả nhóm, giữ nhánh `main` sạch, **nghiệm thu** chức năng trước khi vào `main` (HIẾU là người bấm Merge).

**Làm TRƯỚC TIÊN (tuần 1), push `main` để người khác pull:**
- Tạo solution `SIMS.sln` + web project `SIMS` + test project `SIMS.Tests`.
- `SimsDB/SimsDbContext.cs` (khung + `DbSet<User>`), `SimsDB/Entities/User.cs`.
- `Program.cs`: cấu hình `DbContext`, đăng ký DI, pipeline, route mặc định `Login/Index`.
- `appsettings.json` (connection string), `.gitignore` cho .NET.
- `Views/Shared/_Layout.cshtml`, `_ViewImports.cshtml`, `_ViewStart.cshtml`, Bootstrap trong `wwwroot`.

**Module sở hữu:**
- Entity: `User`.
- Interface/Service/Repository: `IUserService`/`UserService`, `IUserRepository`/`UserRepository`.
- Controller: `LoginController`, `Admin/UserController` (CRUD user, gán vai trò), `Student/DashboardController`, `HomeController`.
- View: Login, Admin/User, Dashboard, Shared.
- Phân quyền theo Role (middleware/attribute hoặc kiểm tra session đơn giản).
- `Patterns/Adapter/` – ghi chú: Repository chính là Adapter bọc `DbContext` (giải thích cho M3).

**Test (P7):** đăng nhập đúng/sai mật khẩu; tạo user trùng username/email bị chặn; phân quyền (Student không vào được trang Admin).

**Báo cáo:** phần kiến trúc tổng thể + SOLID tổng quan (M3) + mục Adapter.

---

## THẮNG — Bài tập, Nộp bài, Chấm điểm & Báo cáo

**Module sở hữu:**
- Entity: `Assignment`, `Submission`.
- Interface/Service/Repository: `IAssignmentService`/`AssignmentService`, `IAssignmentRepository`/`AssignmentRepository`, `IGradingService`/`GradingService`, `IReportService`/`ReportService`.
- Controller: `Teacher/AssignmentController`, `Teacher/GradingController`, `Student/SubmissionController`, `Admin/ReportController`.
- View: tạo bài tập, nộp bài, chấm điểm, trang xuất báo cáo.

**Pattern sở hữu (cho M3):**
- `Patterns/Strategy/`: `IAssignmentGrader` + `EssayGrader`, `QuizGrader`; `GradingService` chọn grader theo loại bài.
- `Patterns/Factory/`: `IReportExporter` + `CsvReportExporter`, `PdfReportExporter`; `ReportExporterFactory.Create(format)`.

**Test (P7):** chọn đúng grader theo loại bài; quiz 0 câu hỏi ném lỗi; factory trả đúng exporter; format lạ ném `NotSupportedException`.

**Báo cáo:** OCP qua Strategy & Factory; ví dụ test cho D2.

---

## HIẾU — Tổ chức đào tạo & Ghi danh (Enrollment) + người merge PR

**Module sở hữu:**
- Entity: `Major`, `Subject`, `MajorSubject`, `ClassRoom`, `ClassSession`, `Enrollment`.
- Interface/Service/Repository:
  - `IClassService`/`ClassService`, `IClassRepository`/`ClassRepository` (quản lý Major/Subject/ClassRoom).
  - `IEnrollmentService`/`EnrollmentService`, `IEnrollmentRepository`/`EnrollmentRepository`.
- Controller: `Admin/MajorController`, `Admin/SubjectController`, `Admin/ClassController`, `Student/EnrollmentController`.
- View: danh sách/tạo/sửa Major–Subject–Class; trang sinh viên đăng ký lớp.

**Trọng tâm nghiệp vụ (phần "lõi" P5):** hàm ghi danh trong `EnrollmentService` (tên tự đặt) áp **6 quy tắc** (bê từ prototype ASM1):
1. sinh viên đang active; 2. ngành khớp; 3. đủ điều kiện tiên quyết; 4. lớp còn chỗ (Capacity); 5. không đăng ký trùng; 6. không vượt giới hạn tín chỉ.

**Test (P7):** 1 case thành công + 6 case từng quy tắc bị từ chối (giống 7 test ASM1).

**Báo cáo:** SRP & OCP qua module ghi danh; ví dụ test đơn vị cho D2.

**Việc tích hợp:** HIẾU là người **bấm Merge** các PR đã được review Approve + ĐĂNG nghiệm thu vào `main` (*Squash and merge*), rồi xoá nhánh. Không tự merge PR của chính mình.

---

## NGỌC — Điểm danh, Thông báo & Trưởng mảng Test

**Cập nhật phạm vi theo yêu cầu người dùng 2026-12-05:** đã triển khai đủ bảy màn đối chiếu prototype, bổ sung lịch sử điểm danh và thời khóa biểu Student, soạn thông báo lớp Teacher, thông báo hệ thống Admin và hộp thư chung. Chi tiết đường dẫn, dữ liệu ca/phòng cần phối hợp Hiếu và giới hạn ở [tài liệu 15](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md). Các mục dưới đây mô tả phân công gốc; Dashboard/báo cáo/module lớp vẫn thuộc owner tương ứng.

**Module sở hữu:**
- Entity: `Attendance`.
- Interface/Service/Repository: `IAttendanceService`/`AttendanceService`, `IAttendanceRepository`/`AttendanceRepository`.
- Controller: `Teacher/AttendanceController`.
- View: điểm danh theo buổi học.
- Pattern: `Patterns/Observer/` – `IAssignmentObserver` + `AssignmentPublisher`, `StudentNotifier`, `DeadlineReminderScheduler` (khi tạo bài tập → thông báo).

**Trách nhiệm chung cả nhóm – Test (P6/P7/M4):**
- Đã dựng **khung `SIMS.Tests`** (xUnit): `Unit/`, `Integration/`, `Helpers/InMemoryTestDatabase.cs` cho EF InMemory; fake/host và fixture SQL riêng trong `Fakes/`.
- Đã viết **[hướng dẫn chạy và thêm test chung](17_HUONG_DAN_KIEM_THU_CHUNG.md)**: lệnh lọc nhóm, giới hạn InMemory, database SQL GUID riêng và bằng chứng TRX/coverage.
- Chủ trì phần báo cáo **P6** (so sánh unit vs integration vs end-to-end), **M4** (công cụ test tự viết vs của hãng – xUnit), **D2** (lợi/hại từng hình thức, lấy ví dụ test thật của cả nhóm).

**Test riêng:** điểm danh ghi đúng trạng thái P/A/L; Observer gọi đủ mọi subscriber khi publish.

---

## Bảng tổng hợp sở hữu

| TV | Entity chính | Pattern | Controller tiêu biểu | Phần báo cáo |
|----|--------------|---------|----------------------|--------------|
| **ĐĂNG** | User | Adapter (ghi chú) | Login, Admin/User, Dashboard | Kiến trúc + SOLID tổng quan |
| **THẮNG** | Assignment, Submission | Strategy, Factory | Teacher/Grading, Admin/Report | OCP (Strategy/Factory) |
| **HIẾU** | Major, Subject, ClassRoom, Enrollment | — | Admin/Class, Student/Enrollment | SRP, OCP (ghi danh) |
| **NGỌC** | Attendance | Observer | Teacher/Attendance | P6, M4, D2 (test) |

## Nguyên tắc tránh đụng việc

- **Không ai sửa file của người khác.** Cần đổi file chung (`SimsDbContext.cs`, `Program.cs`) → báo trong nhóm, thêm **DbSet/đăng ký DI của riêng mình**, không xoá dòng người khác.
- `SimsDbContext.cs` và `Program.cs` là 2 file **dễ conflict nhất** → mỗi người chỉ thêm đúng 1–2 dòng của mình, commit nhỏ, merge sớm.
- Ai xong module trước thì **seed dữ liệu mẫu** cho module đó vào `DbSeeder.cs` (thêm, không sửa của người khác).
