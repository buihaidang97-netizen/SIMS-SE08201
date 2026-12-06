# 05 – Hướng dẫn chi tiết cho cả nhóm (spec đầy đủ + việc từng người)

Tài liệu này để **mỗi người biết chính xác phải làm gì** và làm được ngay cả khi nhờ AI hỗ trợ.

**Cách dùng nhanh:** clone repo về → mở AI (ChatGPT/Claude) → đưa cho nó đọc **cả thư mục `docs/`** (nhất là `01`, `02`, `03`, và đúng phần của bạn trong file này) → AI hiểu toàn bộ chức năng dự án và phần việc của bạn, rồi hỗ trợ code. **Nhưng phải tự hiểu + dọn code + giải thích được** — xem [mục E](#e-dùng-ai-để-code-mà-không-lộ-code-ai).

> **Trạng thái 2026-12-06:** phần Ngọc đã có bảy màn theo prototype, điểm danh SQL, thông báo thủ công/tự động, Observer và nhắc hạn 24 giờ/2 giờ. Hướng dẫn/helper test chung ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md); phạm vi màn và dữ liệu mẫu tháng 12/2026 ở [tài liệu15](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md). Các mục dưới là spec/phân công toàn nhóm, không phải danh sách tất cả công việc còn thiếu của Ngọc. Việc ghép module Hiếu/Thắng và nghiệm thu toàn nhóm được để sau theo yêu cầu người dùng.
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
Dự án dùng **SQL Server LocalDB** (cài kèm Visual Studio; nếu chưa có thì tải *SQL Server Express LocalDB*). Mở địa chỉ `Now listening on: http://localhost:xxxx`. Cần **.NET SDK 10** (repo có `global.json`). Lần đầu chạy, `Program.cs` gọi `Database.Migrate()` tạo database `SIMS` trong LocalDB từ EF Migrations, rồi `DbSeeder.Seed(...)` + nạp **dữ liệu mẫu 15 bản mỗi bảng** (ngành, môn, lớp, buổi học, ghi danh, bài tập, nộp bài, điểm danh). Tài khoản đăng nhập mẫu (mật khẩu `123456`): `admin@sims.edu` (ADMIN), `teacher@sims.edu` (TEACHER), `an@sims.edu` / `binh@sims.edu` (STUDENT).

> Schema dùng **EF Migrations**: kéo code mới về rồi chạy app là database tự cập nhật. Thêm entity/cột thì tạo migration mới (`dotnet ef migrations add <Ten> --project SIMS --output-dir SimsDB/Migrations`). Database cũ tạo bằng `EnsureCreated()` (chưa có bảng `__EFMigrationsHistory`) không nâng cấp được bằng migration: sao lưu, rồi xóa/đổi tên database `SIMS` để app tạo lại từ migration.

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

> **Khung dữ liệu đã dựng sẵn:** toàn bộ **entity + `SimsDbContext` + dữ liệu mẫu 15 bản/bảng** đã có trong repo (`SIMS/SimsDB/`). Mỗi người **không tạo lại entity** — chỉ viết **Repository → Service → Controller → View + test** cho phần của mình.
>
> **Không quy định sẵn hàm.** Phần dưới chỉ nêu *yêu cầu nghiệp vụ* và *file/tầng* cần làm. **Tên hàm mỗi người tự đặt** theo quy ước ở [`03` mục 1](03_QUY_UOC_CODE.md); **luồng đi của file** theo [mục C](#c-quy-trình-code-1-module) và khuôn 3 tầng ở [`03` mục 2](03_QUY_UOC_CODE.md).

### D.1. ĐĂNG — Nền tảng, Xác thực & Vai trò (Lead, nghiệm thu cuối)

**Đã dựng khung:** solution, `SimsDbContext` + toàn bộ entity, `DbSeeder` (15 bản/bảng), `Program.cs` (DI + pipeline + route `Login/Index`), `appsettings.json`, `.gitignore`, Layout.

**Phần việc:**
- Entity: `User` + class `Roles` (`ADMIN/TEACHER/STUDENT`) — đã có.
- Service/Repo: đăng nhập (so khớp mật khẩu bằng **BCrypt**), CRUD user, gán vai trò.
- Controller/View: `LoginController` (đăng nhập/đăng xuất), `Admin/UserController` (CRUD user + vai trò), `DashboardController`, `HomeController`.
- Phân quyền `[Authorize(Roles = ...)]`; `Program.cs` set `LoginPath=/Login`, `AccessDeniedPath=/Login/Denied`.
- **M3:** `Patterns/Adapter/` — ghi chú Repository là Adapter bọc `DbContext`.

**Yêu cầu nghiệp vụ:** sai email hoặc mật khẩu → báo lỗi, không cho vào; mật khẩu lưu dạng băm BCrypt.
**Test (P7):** đăng nhập đúng/sai mật khẩu; tạo user trùng email bị chặn; Student không vào được trang Admin.
**Báo cáo:** kiến trúc tổng thể + SOLID tổng quan (M3) + mục Adapter.
**Việc tích hợp:** giữ `main` sạch; **nghiệm thu** chức năng trước khi HIẾU merge.

### D.2. THẮNG — Bài tập, Chấm điểm, Báo cáo

**Entity liên quan (đã có):** `Assignment` (ClassId, Title, Type "Essay"/"Quiz", MaxScore, Deadline), `Submission` (AssignmentId, UserId, Content, SubmittedAt, Score).
**Tầng/file cần làm:** Service/Repo cho bài tập + chấm điểm + báo cáo; Controller `Teacher/AssignmentController`, `Teacher/GradingController`, `Student/SubmissionController`, `Admin/ReportController`; View tạo bài tập, nộp bài, chấm điểm, xuất báo cáo.

**Yêu cầu nghiệp vụ:**
- Giáo viên ra bài tập cho lớp; sinh viên nộp bài.
- **Chấm điểm theo loại bài** — pattern **Strategy** (`Patterns/Strategy/`): mỗi loại ("Essay", "Quiz") là một cách chấm riêng; chọn cách chấm theo `Assignment.Type`.
- **Xuất báo cáo** CSV/PDF — pattern **Factory** (`Patterns/Factory/`): chọn bộ xuất theo định dạng; định dạng lạ → ném `NotSupportedException`.

**Test (P7):** chọn đúng cách chấm theo loại bài; quiz 0 câu hỏi báo lỗi; factory trả đúng bộ xuất; định dạng lạ ném lỗi.
**Báo cáo:** OCP qua Strategy & Factory; ví dụ test cho D2.

### D.3. HIẾU — Đào tạo & Ghi danh (phần lõi P5, + **người merge PR**)

**Entity liên quan (đã có):** `Major`, `Subject` (có `MajorId`, `PrerequisiteId`, `Credits`), `ClassRoom` (SubjectId, Capacity, Semester, TeacherId), `ClassSession`, `Enrollment` (UserId, ClassId, Status).
**Tầng/file cần làm:** Service/Repo cho Major/Subject/Class và cho ghi danh; Controller `Admin/MajorController`, `Admin/SubjectController`, `Admin/ClassController`, `Student/EnrollmentController`; View quản lý Major–Subject–Class + trang sinh viên đăng ký lớp.

**Yêu cầu nghiệp vụ lõi (P5) — ghi danh phải áp đủ 6 quy tắc:**
1. Sinh viên đang active (Role STUDENT).
2. Ngành khớp (Subject thuộc Major của sinh viên).
3. Đủ môn tiên quyết (`Subject.PrerequisiteId`).
4. Lớp còn chỗ (số đã ghi danh < `ClassRoom.Capacity`).
5. Không đăng ký trùng (chưa có Enrollment cùng UserId + ClassId).
6. Không vượt giới hạn tín chỉ kỳ (tổng `Credits` ≤ 24).

Qua hết 6 quy tắc → tạo `Enrollment`; nếu trượt → trả về **lý do bị từ chối** (nên dùng enum kết quả). Tên hàm/enum tự đặt theo quy ước.
**Test (P7):** 1 case thành công + 6 case từng quy tắc bị từ chối.
**Báo cáo:** SRP & OCP qua module ghi danh; ví dụ unit test cho D2.
**Việc tích hợp:** **HIẾU là người bấm Merge** PR đã review Approve + ĐĂNG nghiệm thu vào `main` (*Squash and merge*), rồi xoá nhánh. Không tự merge PR của mình. Xem [mục F](#f-luồng-git--merge).

### D.4. NGỌC — Điểm danh, Thông báo & Trưởng mảng Test

**Bổ sung đã được người dùng yêu cầu 2026-12-05:** bảy màn theo prototype đã có, bao gồm lịch sử/thời khóa biểu Student và thông báo thủ công Teacher/Admin. Xem [tài liệu 15](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md) để biết phạm vi mới, cách nâng cấp schema giữ dữ liệu và kiểm thử; mô tả bên dưới là yêu cầu gốc.

**Entity liên quan (đã có):** `Attendance` (ClassSessionId, UserId, Status "P"/"A"/"L"), `ClassSession`.
**Tầng/file cần làm:** Service/Repo cho điểm danh; Controller `Teacher/AttendanceController`; View điểm danh theo buổi học (danh sách SV, chọn P/A/L).

**Yêu cầu nghiệp vụ:**
- Ghi điểm danh theo buổi học (`ClassSession`), mỗi sinh viên một trạng thái P/A/L.
- **Thông báo** — pattern **Observer** (`Patterns/Observer/`): khi tạo bài tập mới → gọi hết các bên đăng ký (báo sinh viên, đặt nhắc hạn nộp).

**Khung test chung (P6/P7/M4 — NGỌC chủ trì):**
- Đã có `SIMS.Tests` (xUnit), `Unit/`, `Integration/`, `Helpers/InMemoryTestDatabase.cs`, các fake/host/fixture SQL riêng trong `Fakes/`.
- Đã có [hướng dẫn chạy/thêm test, chọn provider và lưu bằng chứng](17_HUONG_DAN_KIEM_THU_CHUNG.md). InMemory không thay thế kiểm thử ràng buộc và giao dịch SQL Server.
**Test riêng:** điểm danh ghi đúng P/A/L; Observer gọi đủ mọi bên đăng ký khi publish.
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
| Thêm entity/cột, DB báo thiếu bảng/cột | Chưa tạo migration cho thay đổi | `dotnet ef migrations add <Ten> --project SIMS --output-dir SimsDB/Migrations` rồi chạy lại app |
| Lỗi `There is already an object named ...` khi chạy app | Database cũ tạo bằng `EnsureCreated()` | Sao lưu, xóa/đổi tên database `SIMS`, chạy lại app để migration tạo mới |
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
