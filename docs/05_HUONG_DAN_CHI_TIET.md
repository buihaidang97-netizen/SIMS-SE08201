# 05 – Hướng dẫn chi tiết cho cả nhóm (spec đầy đủ + việc từng người)

Tài liệu này để **mỗi người biết chính xác phải làm gì** và làm được ngay cả khi nhờ AI hỗ trợ.

**Cách dùng nhanh:** clone repo về → mở AI (ChatGPT/Claude) → đưa cho nó đọc **cả thư mục `docs/`** (nhất là `01`, `02`, `03`, và đúng phần của bạn trong file này) → AI hiểu toàn bộ chức năng dự án và phần việc của bạn, rồi hỗ trợ code. **Nhưng phải tự hiểu + dọn code + giải thích được** — xem [mục E](#e-dùng-ai-để-code-mà-không-lộ-code-ai).

> **Điểm xuất phát:** repo hiện mới chỉ có **KHUNG** — solution, `SimsDbContext` + entity `User`, `Program.cs`, Layout, màn đăng nhập cơ bản. **Toàn bộ chức năng nghiệp vụ bên dưới CHƯA làm** — đó là việc chia cho từng người.
>
> Đường dẫn tính từ gốc repo (`SIMS-SE08201/`); code nằm trong thư mục con `SIMS/`.

---

## A. Toàn cảnh chức năng dự án (full spec)

SIMS là hệ quản lý thông tin sinh viên, 3 vai trò: **ADMIN**, **TEACHER**, **STUDENT**. Dưới đây là **tất cả** chức năng cần có và **ai sở hữu** (chi tiết từng phần ở [mục D](#d-việc-chi-tiết-từng-người)):

| Nhóm chức năng | Mô tả | Vai trò dùng | Chủ |
|---|---|---|---|
| Xác thực & phân quyền | Đăng nhập, đăng xuất, chặn theo vai trò | Tất cả | **ĐĂNG** |
| Quản lý người dùng | CRUD user, gán vai trò | ADMIN | **ĐĂNG** |
| Quản lý đào tạo | CRUD Ngành / Môn / Lớp học | ADMIN | **HIẾU** |
| Ghi danh lớp | Sinh viên đăng ký lớp, **áp 6 quy tắc** | STUDENT | **HIẾU** |
| Bài tập & nộp bài | Giáo viên ra bài, sinh viên nộp | TEACHER / STUDENT | **THẮNG** |
| Chấm điểm | Chấm theo loại bài (**Strategy**) | TEACHER | **THẮNG** |
| Báo cáo | Xuất CSV/PDF (**Factory**) | ADMIN | **THẮNG** |
| Điểm danh | Ghi P/A/L theo buổi học | TEACHER | **NGỌC** |
| Thông báo | Ra bài tập → báo sinh viên (**Observer**) | hệ thống | **NGỌC** |
| Khung test | `SIMS.Tests` + hướng dẫn chạy test | cả nhóm | **NGỌC** (chủ trì) |

---

## B. Chạy khung & hiểu kiến trúc

### B.1. Chạy project
```powershell
git clone https://github.com/buihaidang97-netizen/SIMS-SE08201.git
cd SIMS-SE08201
dotnet run --project SIMS
```
Dự án dùng **SQL Server LocalDB** (cài kèm Visual Studio; nếu chưa có thì tải *SQL Server Express LocalDB*). Mở địa chỉ `Now listening on: http://localhost:xxxx`. Lần đầu chạy, `Program.cs` gọi `DbSeeder.Seed(...)` tạo database `SIMS` trong LocalDB + 4 tài khoản mẫu (mật khẩu `123456`): `admin@sims.edu` (ADMIN), `teacher@sims.edu` (TEACHER), `an@sims.edu` / `binh@sims.edu` (STUDENT).

> Thêm/sửa entity xong mà DB báo thiếu bảng/cột → **tắt app, xoá database `SIMS` rồi chạy lại** (project dùng `EnsureCreated()`, không migration — xem [mục G](#g-lỗi-hay-gặp)).

### B.2. Kiến trúc: MVC + 3 tầng (Controller → Service → Repository)

```
          (1) request
Trình duyệt ───────────────►  Controller  ──gọi──►  Service ──►  Repository ──►  SimsDbContext ──►  SQL Server
     ▲                          │                   (logic)      (truy vấn EF)     (DbSet)
     │                          │  ◄──────────────── dữ liệu trả về ───────────────────────────────┘
     │                          │
     │                   (2) nhét dữ liệu vào ViewModel → return View(vm)
     │                          ▼
     └──── (3) HTML ◄──────── VIEW (.cshtml)   ← render ra HTML rồi trả về trình duyệt
```

| Thành phần MVC | Trong project | Nhiệm vụ | Cấm |
|---|---|---|---|
| **Controller** | `Controllers/*.cs` | Nhận request, gọi Service, `return View()/Redirect()` | ❌ chạm DbContext, ❌ chứa logic nghiệp vụ |
| **Service** | `Services/*.cs` | Logic nghiệp vụ, phụ thuộc **Interface** Repository | ❌ trả `IActionResult`, ❌ dùng EF trực tiếp |
| **Repository** | `Repositories/*.cs` | Truy vấn DB qua `DbContext` (EF Core) | ❌ chứa quy tắc nghiệp vụ |
| **Entity (Model)** | `SimsDB/Entities/*.cs` | Map bảng DB | ❌ ném thẳng ra View nếu có dữ liệu nhạy cảm |
| **ViewModel (Model)** | `Models/*.cs` | Dữ liệu đẩy ra View | — |
| **View** | `Views/<TênController>/*.cshtml` | Hiển thị (Razor HTML) | ❌ gọi DB, ❌ chứa logic nghiệp vụ |

**View tìm theo tên Controller:** `MajorController.Index()` → `Views/Major/Index.cshtml`. Khung chung ở `Views/Shared/_Layout.cshtml`.

**Khuôn 3 tầng mẫu (đã có sẵn trong khung — copy cấu trúc này):** đọc 3 file cạnh nhau để nắm khuôn, rồi làm y hệt cho module của mình:
[`Repositories/UserRepository.cs`](../SIMS/Repositories/UserRepository.cs) · [`Services/UserService.cs`](../SIMS/Services/UserService.cs) · [`Controllers/LoginController.cs`](../SIMS/Controllers/LoginController.cs).

### B.3. Mô hình dữ liệu (các entity cần tạo & quan hệ)

```
User (có sẵn) ──< Enrollment >── ClassRoom ──> Subject ──> Major
   │                               │             ▲
   │                               │             └── (Subject.PrerequisiteId: môn tiên quyết)
   ├──< Submission >── Assignment ──┘
   └──< Attendance >── ClassSession ── ClassRoom
```
`──<` nghĩa là "một–nhiều". Field cụ thể từng entity ở [mục D](#d-việc-chi-tiết-từng-người).

---

## C. Quy trình code 1 module (áp cho mọi người)

Làm **đúng thứ tự dưới–lên**, mỗi file 1 class đúng thư mục ([`03`](03_QUY_UOC_CODE.md)):

1. **Entity** → `SIMS/SimsDB/Entities/Ten.cs`
2. **Khai bảng** trong `SimsDB/SimsDbContext.cs`: thêm `public DbSet<Ten> Tens => Set<Ten>();` + ràng buộc trong `OnModelCreating` *(file chung — chỉ thêm dòng của mình, báo nhóm)*
3. **Repository**: `Interfaces/ITenRepository.cs` + `Repositories/TenRepository.cs` (chỉ truy vấn EF)
4. **Service**: `Interfaces/ITenService.cs` + `Services/TenService.cs` (đặt logic nghiệp vụ ở đây)
5. **Đăng ký DI** trong `Program.cs` — 2 dòng *(file chung — báo nhóm)*:
   ```csharp
   builder.Services.AddScoped<ITenRepository, TenRepository>();
   builder.Services.AddScoped<ITenService, TenService>();
   ```
6. **ViewModel** (nếu có form) → `Models/TenFormViewModel.cs` (gắn DataAnnotation để validate)
7. **Controller** → `Controllers/.../TenController.cs`, gắn `[Authorize(Roles = ...)]`
8. **View** → `Views/Ten/*.cshtml`, dùng Layout chung
9. **Test** → trong `SIMS.Tests` (test phần Service có logic)

Mỗi method nghiệp vụ trong Service có 1–2 dòng `///` nói *làm gì + quy tắc chính*.

---

## D. Việc chi tiết từng người

> Mỗi phần dưới đây đủ chi tiết để **đưa cho AI đọc là hiểu và code được**. Field/entity là gợi ý chuẩn — thêm bớt hợp lý khi cần.

### D.1. ĐĂNG — Nền tảng, Xác thực & Vai trò (Lead, nghiệm thu cuối)

**Dựng khung trước (đã xong phần lớn):** solution `SIMS.sln`, project `SIMS` + `SIMS.Tests`, `SimsDbContext` + `User`, `Program.cs` (DI + pipeline + route `Login/Index`), `appsettings.json`, `.gitignore`, `Views/Shared/_Layout.cshtml` + `_ViewImports` + `_ViewStart`.

**Module sở hữu:**
- Entity: `User` (`UserId, StudentCode, MajorId, Role, Email, HashPassword, FullName, DateOfBirth, Gender, Address, Phone, Avatar, CreatedAt`) — đã có. Class `Roles` (`ADMIN/TEACHER/STUDENT`).
- Service/Repo: `IUserService`/`UserService`, `IUserRepository`/`UserRepository` — đăng nhập (BCrypt), CRUD user.
- Controller: `LoginController` (đăng nhập/đăng xuất), `Admin/UserController` (CRUD user + gán vai trò), `DashboardController`, `HomeController`.
- View: Login, Admin/User (danh sách/tạo/sửa), Dashboard, Shared.
- Phân quyền: `[Authorize(Roles = Roles.Admin)]`… ; `Program.cs` set `LoginPath=/Login`, `AccessDeniedPath=/Login/Denied`.
- **M3:** `Patterns/Adapter/` — ghi chú Repository chính là Adapter bọc `DbContext`.

**Logic chính (BCrypt):**
```csharp
public async Task<User?> LoginAsync(string email, string password)
{
    var user = await _users.GetByEmailAsync(email);
    if (user == null) return null;
    return BCrypt.Net.BCrypt.Verify(password, user.HashPassword) ? user : null;
}
```
**Test (P7):** đăng nhập đúng/sai mật khẩu; tạo user trùng email bị chặn; Student không vào được trang Admin.
**Báo cáo:** kiến trúc tổng thể + SOLID tổng quan (M3) + mục Adapter.
**Việc tích hợp:** giữ `main` sạch; **nghiệm thu** chức năng trước khi HIẾU merge.

### D.2. THẮNG — Bài tập, Chấm điểm, Báo cáo

**Entity cần tạo:**
```csharp
class Assignment { int AssignmentId; int ClassId; string Title; string Type; int MaxScore; DateTime Deadline; } // Type: "Essay" | "Quiz"
class Submission { int SubmissionId; int AssignmentId; int UserId; string Content; DateTime SubmittedAt; int? Score; }
```
**Service/Repo:** `IAssignmentService`/`AssignmentService` (+repo), `IGradingService`/`GradingService`, `IReportService`/`ReportService`.
**Controller:** `Teacher/AssignmentController`, `Teacher/GradingController`, `Student/SubmissionController`, `Admin/ReportController`.
**View:** tạo bài tập, nộp bài, chấm điểm, trang xuất báo cáo.

**Pattern (M3):**
- **Strategy** `Patterns/Strategy/`: `IAssignmentGrader` + `EssayGrader`, `QuizGrader`; `GradingService` chọn grader theo `Assignment.Type`.
  ```csharp
  public interface IAssignmentGrader { int Grade(Submission s, Assignment a); }
  // GradingService: Type=="Quiz" -> QuizGrader, "Essay" -> EssayGrader
  ```
- **Factory** `Patterns/Factory/`: `IReportExporter` + `CsvReportExporter`, `PdfReportExporter`; `ReportExporterFactory.Create(format)` (format lạ → `NotSupportedException`).

**Test (P7):** chọn đúng grader theo loại bài; quiz 0 câu hỏi ném lỗi; factory trả đúng exporter; format lạ ném `NotSupportedException`.
**Báo cáo:** OCP qua Strategy & Factory; ví dụ test cho D2.

### D.3. HIẾU — Đào tạo & Ghi danh (phần lõi P5, + **người merge PR**)

**Entity cần tạo:**
```csharp
class Major        { int MajorId; string Code; string Name; }
class Subject      { int SubjectId; string Code; string Name; int Credits; int? PrerequisiteId; }
class ClassRoom    { int ClassId; int SubjectId; string Code; int Capacity; string Semester; int? TeacherId; }
class Enrollment   { int EnrollmentId; int UserId; int ClassId; DateTime EnrolledAt; string Status; }
```
(Có thể thêm `MajorSubject`, `ClassSession` nếu cần cho tiên quyết/điểm danh — bàn với NGỌC về `ClassSession`.)

**Service/Repo:** `IClassService`/`ClassService` (+repo) cho Major/Subject/Class; `IEnrollmentService`/`EnrollmentService` (+repo) cho ghi danh.
**Controller:** `Admin/MajorController`, `Admin/SubjectController`, `Admin/ClassController`, `Student/EnrollmentController`.
**View:** danh sách/tạo/sửa Major–Subject–Class; trang sinh viên chọn & đăng ký lớp.

**Logic lõi — `EnrollmentService.EnrollAsync` áp 6 quy tắc (khung để điền):**
```csharp
/// Ghi danh sinh viên vào lớp. Trả về kết quả kèm lý do nếu bị từ chối.
public async Task<EnrollmentResult> EnrollAsync(int studentId, int classId)
{
    // 1. Sinh viên đang active (Role == STUDENT, còn hiệu lực)
    // 2. Ngành khớp (Subject thuộc Major của sinh viên)
    // 3. Đủ điều kiện tiên quyết (đã qua Subject.PrerequisiteId)
    // 4. Lớp còn chỗ (số đã ghi danh < ClassRoom.Capacity)
    // 5. Không đăng ký trùng (chưa có Enrollment cùng UserId + ClassId)
    // 6. Không vượt giới hạn tín chỉ (tổng Credits kỳ này <= 24)
    // → nếu qua hết: tạo Enrollment, trả Success
}
```
Dùng enum `EnrollmentResult { Success, NotActive, MajorMismatch, PrerequisiteMissing, ClassFull, Duplicated, CreditExceeded }`.
**Test (P7):** 1 case thành công + 6 case từng quy tắc bị từ chối.
**Báo cáo:** SRP & OCP qua module ghi danh; ví dụ unit test cho D2.
**Việc tích hợp (MỚI):** **HIẾU là người bấm Merge** các PR đã được review Approve vào `main` (chọn *Squash and merge*), rồi xoá nhánh. ĐĂNG nghiệm thu trước khi HIẾU merge. Xem [mục F](#f-luồng-git--merge).

### D.4. NGỌC — Điểm danh, Thông báo & Trưởng mảng Test

**Entity cần tạo:**
```csharp
class Attendance { int AttendanceId; int ClassId; int UserId; DateTime Date; string Status; } // Status: "P" | "A" | "L"
```
(Nếu dùng `ClassSession`: `Attendance` trỏ `SessionId` thay cho `ClassId + Date` — thống nhất với THẮNG.)
**Service/Repo:** `IAttendanceService`/`AttendanceService` (+repo).
**Controller:** `Teacher/AttendanceController`. **View:** điểm danh theo buổi học (danh sách SV, chọn P/A/L).

**Pattern (M3) — Observer** `Patterns/Observer/`: khi tạo Assignment → thông báo.
```csharp
public interface IAssignmentObserver { void OnAssignmentCreated(Assignment a); }
// AssignmentPublisher giữ danh sách observer, gọi hết khi có bài mới:
//   StudentNotifier (báo sinh viên), DeadlineReminderScheduler (đặt nhắc hạn nộp)
```
**Khung test chung (P6/P7/M4 — NGỌC chủ trì):**
- Dựng `SIMS.Tests` (xUnit): thư mục `Unit/`, `Integration/`, helper tạo `DbContext` InMemory/SQLite cho test.
- Viết hướng dẫn `dotnet test` cho cả nhóm.
**Test riêng:** điểm danh ghi đúng P/A/L; Observer gọi đủ mọi subscriber khi publish.
**Báo cáo:** P6 (unit vs integration vs end-to-end), M4 (test tự viết vs xUnit), D2.

---

## E. Dùng AI để code mà không lộ "code AI"

AI giúp code nhanh, **nhưng thầy chấm đóng góp từng người và hỏi "phần này em làm thế nào"**. Code lộ AI (comment thừa, rối, không giải thích được) là mất điểm. Làm đúng cách:

**1. Nạp đúng ngữ cảnh cho AI** (để nó code đúng chuẩn nhóm, không bịa):
- Đưa nó đọc: `03_QUY_UOC_CODE.md`, phần của bạn trong file này, và **1 file khung mẫu thật** (vd `UserRepository.cs` + `UserService.cs`).
- Yêu cầu rõ: "làm đúng khuôn 3 tầng, đặt tên theo quy ước, Controller không chạm DbContext, Service không trả IActionResult, 1 class 1 file".

**2. Luôn đọc hiểu & dọn trước khi commit** (chống AI-slop):
- ❌ Bỏ comment mô tả hiển nhiên (`// tăng biến đếm`, `// lặp qua danh sách`). Chỉ giữ comment nói *tại sao*.
- ❌ Bỏ abstraction thừa (interface/factory "để sau này", wrapper gọi lại y hệt).
- ❌ Bỏ `try/catch` nuốt lỗi rồi chạy tiếp trong trạng thái hỏng; bỏ check cho trường hợp không thể xảy ra.
- ❌ Bỏ `Console.WriteLine`/log rác, emoji trong log.
- ✅ Đặt tên theo nhóm (không `data`, `result`, `temp`, `handleX`); đúng thư mục; `Ctrl+K,Ctrl+D` format.
- ✅ Diff cuối phải **ngắn hơn** bản AND đầu AI phun ra — chỉ giữ cái cần.

**3. Phải giải thích được:**
- Tự viết lại logic chính **bằng lời của mình** vào thân commit, mô tả PR, và nhật ký `docs/nhat-ky/<ten>.md`.
- **Commit nhỏ của chính mình**, đừng để AI phun 1 cục khổng lồ rồi commit một phát — thầy nhìn là biết.
- Nếu không giải thích được 1 đoạn → chưa hiểu → đừng commit, hỏi lại AI/nhóm cho hiểu đã.

> Nguyên tắc vàng: **AI viết nháp, bạn là người chịu trách nhiệm.** Code nào trong PR của bạn, bạn phải bảo vệ được trước thầy.

---

## F. Luồng Git & merge

Chi tiết ở [`04_QUY_UOC_GIT_GITHUB.md`](04_QUY_UOC_GIT_GITHUB.md). Tóm tắt + **cập nhật vai trò**:

1. Mỗi người làm trên **nhánh riêng** `feat/<ten>-<module>`, **không** code thẳng `main`.
2. Commit nhỏ, có thân commit giải thích *làm gì – vì sao*; ghi nhật ký cá nhân mỗi buổi.
3. Mở **Pull Request**, điền đủ mô tả theo mẫu; nhờ **người review** theo cặp (ĐĂNG ⇄ THẮNG, HIẾU ⇄ NGỌC).
4. **Cập nhật:** sau khi review Approve và **ĐĂNG nghiệm thu**, **HIẾU là người bấm Merge** vào `main` (*Squash and merge*) rồi xoá nhánh. ❌ Không ai tự merge PR của chính mình.
5. `main` được bảo vệ: Require PR + 1 approval, không push thẳng.

---

## G. Lỗi hay gặp

| Hiện tượng | Nguyên nhân | Cách xử |
|---|---|---|
| Sửa `.cshtml` chạy không thấy đổi | View biên dịch vào DLL | Tắt app, chạy lại `dotnet run` |
| Thêm entity/cột, DB báo thiếu bảng/cột | `EnsureCreated` không sửa DB đã có | Tắt app, xoá database `SIMS` (VS → SQL Server Object Explorer → chuột phải DB `SIMS` → Delete, hoặc `dotnet ef database drop -f`), chạy lại |
| `address already in use` | Port bận | `dotnet run --project SIMS --urls http://localhost:5090` |
| Không kết nối được LocalDB | Chưa cài / chưa chạy LocalDB | `sqllocaldb start MSSQLLocalDB`; kiểm tra chuỗi kết nối trong `appsettings.json` |
| Conflict `Program.cs` / `SimsDbContext.cs` | Nhiều người thêm dòng | Giữ **cả hai** phần, xoá `<<<<`/`====`/`>>>>`, build lại ([`04` mục 8](04_QUY_UOC_GIT_GITHUB.md)) |

---

## H. Checklist trước khi mở PR

- [ ] `dotnet build` 0 lỗi, `dotnet test` xanh (phần có test).
- [ ] Làm trên nhánh riêng, đặt tên đúng quy ước, 1 class/file, đúng thư mục.
- [ ] Controller không chạm DbContext; Service không trả `IActionResult`.
- [ ] Đã đọc hiểu & dọn code (kể cả code AI hỗ trợ), format `Ctrl+K,Ctrl+D`.
- [ ] Không commit `bin/`, `obj/`, `*.db`, file secret (App Password, `.env`).
- [ ] Thân commit + mô tả PR + nhật ký cá nhân đã ghi rõ *làm gì – vì sao*.
