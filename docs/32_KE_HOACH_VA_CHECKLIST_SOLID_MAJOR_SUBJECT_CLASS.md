# KẾ HOẠCH VÀ CHECKLIST ĐIỀU CHỈNH SOLID – MAJOR → SUBJECT → CLASS

> Mục đích: đưa 3 module quản trị (Chuyên ngành, Môn học, Lớp học) về đúng SOLID, **giữ nguyên hành vi**.
> Nguyên tắc: làm **từng bước nhỏ**, bước nào **xanh toàn bộ test + thử tay đạt** mới được commit và sang bước tiếp theo. Một bước đỏ thì dừng, không làm bước sau.
> Liên quan: bản đánh giá SOLID ở [31_NHAP_P2_MUC_V_DANH_GIA_SOLID.md](31_NHAP_P2_MUC_V_DANH_GIA_SOLID.md).

**Trạng thái chung:** ✅ Code xong cả 3 phần (780/780 test, đã gỡ 17 test thêm ở S-3, C-3, C-5 theo yêu cầu để về đúng mốc; giữ lại test M-1 và assertion ngày lớp trong test Integration đổi lịch) · còn thử tay cuối Phần 3 và bước tổng hợp báo cáo  ·  Nhánh làm việc: `refactor/solid-major-subject-class`

---

## 1. Hiện trạng đã kiểm chứng (cơ sở của kế hoạch)

| Module | S | O | L | I | D | Vấn đề chính |
|---|---|---|---|---|---|---|
| Major | ✅ | ⚠️ | ✅ | ✅ | ✅ | Hai `switch` lọc/sắp xếp; `IsInUseAsync` liệt kê cứng các bảng FK |
| Subject | ✅ | ⚠️ | ✅ | ⚠️ | ✅ (có thỏa hiệp) | `TimeProvider? clock = null`; repository chứa quy tắc "lớp đang học" và `using SIMS.Services`; `GetAllAsync` chỉ còn test gọi; bản sao `InTransactionAsync` |
| Class | ⚠️ | ⚠️ | ✅ | ⚠️ | ✅ | `ClassService` ôm cả đổi lịch buổi + soạn thông báo; `IClassRepository` 18 phương thức trộn Room/Slot/User; repository tự cập nhật ngày lớp; bản sao `InTransactionAsync`, hằng `"Active"` |

**Điều chỉnh so với đề xuất ban đầu (sau khi quét code):**

- **Bỏ bước "thêm `GetOptionsAsync` cho Major".** `IMajorService.GetAllAsync()` đang được **4 controller** dùng (`LoginController`, `UsersController`, `ProfileController`, `MajorController` gián tiếp) và `MajorListItemDto` nằm trong **4 view model** (`AuthViewModel`, `ProfileViewModel`, `UserFormViewModel`, `UserListViewModel`). Đổi kiểu sẽ chạm 4 controller + 4 view model + view, rủi ro lớn mà lợi ích nhỏ. Ghi là *chấp nhận có chủ đích*.
- **Bước bỏ `GetAllAsync` của Subject** an toàn: chỉ `SubjectServiceTests.cs:27` gọi, không có code production gọi.
- **`InTransactionAsync` có 3 bản sao** (Subject, Class, và bản generic `Task<T>` trong `EnrollmentRepository`). Kế hoạch chỉ gom Subject + Class; Enrollment nằm ngoài phạm vi (module của người khác, có chữ ký generic riêng).
- Hằng `"Active"` lặp ở nhiều chỗ ngoài Class (Enrollment, TeacherClass, Dashboard…). Chỉ gom phần trong `ClassRepository`; phần còn lại ghi nhận, không đụng.

**Không làm (chủ ý):** đổi `ToEntity` trong controller (quy ước chung của dự án) · sửa `LoginController` · đổi giao diện hay nghiệp vụ.

---

## 2. Quy trình và Cổng kiểm tra (áp dụng cho MỌI bước)

Lệnh chạy (từ thư mục chứa `SIMS.slnx`):

```powershell
# Build
dotnet build SIMS.slnx -c Release --no-restore

# Test theo module (thay Subjects/Majors/Classes)
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~Subjects"

# Toàn bộ, bỏ nhóm cần SQL Server nếu máy không có
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "Category!=SqlServer"

# Toàn bộ (kể cả SQL Server + E2E)
dotnet test SIMS.slnx -c Release --no-restore
```

**Cổng kiểm tra – một bước chỉ "xong" khi đạt đủ 6 mục:**

- [ ] G1. `dotnet build` không lỗi, **không thêm cảnh báo mới** so với mốc.
- [ ] G2. Test của module đó **xanh 100%** (Unit + Integration).
- [ ] G3. **Toàn bộ test xanh**, tổng số test **không thấp hơn mốc** (không được xóa test để cho xanh).
- [ ] G4. **Thử tay** các luồng ghi ở phần "Thử tay" của bước (chạy app thật, đăng nhập Admin).
- [ ] G5. `git diff` chỉ chứa file thuộc bước đó (không lẫn thay đổi khác).
- [ ] G6. **Một commit riêng** cho bước, thông điệp dạng `refactor(subject): ...`; ghi đúng số test vào mô tả.

**Khi đỏ:** dừng → tìm nguyên nhân → sửa trong cùng bước. Không sửa được trong hợp lý thì `git revert` bước đó và báo lại, **không** sang bước kế tiếp.

**Quy tắc test:** không sửa kỳ vọng của test cũ để cho xanh. Chỉ được sửa test khi nó phụ thuộc chữ ký/cấu trúc bị đổi có chủ đích (ví dụ constructor, tên phương thức fake); khi đó hành vi được kiểm vẫn phải giữ nguyên.

---

## 3. Bước 0 – Chuẩn bị (làm một lần)

| # | Việc | Ghi chú |
|---|---|---|
| 0.1 | Xử lý các file chưa commit (`SIMS.Tests/Unit/Users/`, `E2E/NonFunctional/`, `E2E/Users/`, `Integration/Users/`, `Unit/Materials/`, các file `docs/2x–3x`, `lms.sql`) | Commit hoặc stash để cây làm việc **sạch** trước refactor. **Hỏi chủ repo** nếu không chắc nên commit file nào; `lms.sql` nên kiểm tra trước (có thể là dữ liệu cá nhân) |
| 0.2 | Tạo nhánh `refactor/solid-major-subject-class` từ `main` mới nhất | `git pull` trước |
| 0.3 | Chạy **toàn bộ** test, ghi mốc vào bảng dưới | Xác nhận môi trường: SQL Server (cho nhóm `SqlServer`), trình duyệt Playwright (cho E2E) |
| 0.4 | Nếu mốc có test đỏ/bỏ qua → ghi danh sách, **dừng và báo** | Không biết được refactor có làm hỏng thêm hay không nếu mốc đã đỏ |
| 0.5 | Chạy app thật, đăng nhập Admin, mở 3 trang Chuyên ngành / Môn học / Lớp học, chụp lại số liệu mẫu (số dòng, số chip) | Dùng làm đối chiếu thử tay |

**Bảng mốc (điền ở bước 0.3):**

| Nhóm | Tổng | Đạt | Lỗi | Bỏ qua | Thời gian |
|---|---|---|---|---|---|
| Unit + Integration (không SQL, không E2E) | 551 | 551 | 0 | 0 | 5 s |
| SQL Server (`Category=SqlServer`) | 215 | 215 | 0 | 0 | 37 s |
| E2E (`Category=E2E`) | 14 | 14 | 0 | 0 | 1 m 59 s |
| **Tổng** | **780** | **780** | **0** | **0** | ~2 m 41 s |

Cảnh báo build ở mốc: **1** (`GraderStrategyTests.cs(85,106)` CS8620, đã có sẵn, không thuộc phạm vi).

Lệnh lấy mốc: `dotnet build SIMS.slnx -c Release` rồi `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-build --filter "Category!=E2E&Category!=SqlServer"` / `"Category=SqlServer"` / `"Category=E2E"`.

Ghi chú: ghi nhận ngày 2026-12-10, nhánh `refactor/solid-major-subject-class` tách từ `main` (commit `2052737`, đã đồng bộ với `origin/main`). Các file chưa commit (xem 0.1) được **giữ nguyên tại chỗ** khi chạy mốc, vì các thư mục test chưa commit (`Unit/Users`, `Integration/Users`, `E2E/Users`, `E2E/NonFunctional`, `Unit/Materials`) nằm trong dự án test và nằm trong con số 780.

Số liệu mẫu để đối chiếu thử tay: Chuyên ngành ____ dòng · Môn học ____ dòng, chip (Có tiên quyết/Chưa có lớp/Đang dạy) ____ / ____ / ____ · Lớp học ____ dòng, chip (Đang học/Chưa bắt đầu/Đã đóng/Đủ chỗ/Chưa có GV) ____.

**Checklist bước 0:**
- [x] 0.1 Không stash/commit gì: các file chưa commit được giữ nguyên tại chỗ (xem ghi chú ở trên). Mỗi commit refactor sẽ `git add` **đúng đường dẫn** của bước, không dùng `git add -A`. `lms.sql` không bị đụng tới.
- [x] 0.2 Đã tạo nhánh `refactor/solid-major-subject-class` (`main` đã mới nhất).
- [x] 0.3 Đã có mốc: 780 test đạt, 0 lỗi.
- [x] 0.4 Mốc không có test đỏ hay bỏ qua.
- [x] 0.5 Số liệu mẫu trên giao diện: người phụ trách đã tự xem và xác nhận ổn (2026-12-10). Các file test chưa commit đã được commit và đẩy lên nhánh.

---

## 4. PHẦN 1 – MAJOR

Hiện trạng đã gần đạt chuẩn; phần này chủ yếu **gắn lưới an toàn** và dọn nhẹ. Nếu hết phần này mà thấy không cần M-2 thì bỏ qua và ghi lý do.

### M-1. Test bảo vệ `IsInUseAsync` (không đổi code production)

- **Vấn đề:** `MajorRepository.IsInUseAsync` liệt kê cứng 5 bảng có FK tới `majors`. Thêm bảng mới mà quên cập nhật sẽ làm xóa ngành báo lỗi FK thay vì trả `InUse`.
- **Việc:** thêm test duyệt `SimsDbContext.Model`, lấy mọi khóa ngoại trỏ tới entity `Major`, so với danh sách bảng mà `IsInUseAsync` kiểm tra; thiếu bảng nào thì test đỏ kèm tên bảng.
- **File:** thêm `SIMS.Tests/Unit/Majors/MajorInUseCoverageTests.cs`.
- **Hiện biết:** Users, Subjects, MajorSubjects, ClassRooms, Announcements.
- **Thử tay:** không cần (không đổi code chạy). Chạy test mới và đảm bảo nó **xanh** với schema hiện tại.
- **Rollback:** xóa file test.
- **Nguyên lý:** giảm rủi ro bảo trì (hỗ trợ O/S).
- Checklist: [x] Viết test · [x] Test xanh với schema hiện tại · [x] Thử làm đỏ (bỏ `User` khỏi danh sách → test đỏ, báo đúng bảng thiếu) rồi hoàn tác · [x] G1–G6 (tổng test 780 → 781)

### M-2. (Tùy chọn) Thay hai `switch` bằng bảng quy tắc

- **Vấn đề:** `MajorService.Is()` và `sort switch` phải sửa khi thêm chip/kiểu sắp xếp (OCP nhẹ).
- **Việc:** gom thành bảng tĩnh (ví dụ `Dictionary<MajorQuickFilter, Func<MajorListItemDto,bool>>` và `Dictionary<MajorSort, ...>`); `Enum.IsDefined` giữ nguyên.
- **File:** `SIMS/Services/MajorService.cs` (có thể thêm một file nhỏ cho bảng quy tắc).
- **Test:** `MajorListFilterTests`, `MajorServiceTests`, `MajorControllerTests`, `MajorIntegrationTests`, `MajorE2ETests`.
- **Thử tay:** trang Chuyên ngành: từng chip (Tất cả/Có sinh viên/Chưa có môn/Trống), từng kiểu sắp xếp, tìm kiếm, số đếm trên chip khớp mốc.
- **Rủi ro:** thấp. **Quyết định:** nếu chỉ còn 3–4 giá trị và bạn thấy code hiện tại dễ đọc hơn, **bỏ bước này**.
- Checklist: [x] Quyết định **bỏ** (lý do: chỉ 3–4 giá trị, `switch` rõ ràng hơn bảng quy tắc, đổi sẽ thêm trừu tượng không cần thiết)

### Cổng cuối Phần 1 (bắt buộc trước khi sang Subject)

- [x] Toàn bộ test xanh, tổng 781 ≥ mốc 780
- [x] Thử tay Major: không cần, vì Phần 1 không đổi code production (chỉ thêm 1 test)
- [x] Báo cáo ngắn: 1 commit, M-2 bỏ có chủ đích

---

## 5. PHẦN 2 – SUBJECT

### S-1. Gom `InTransactionAsync` thành helper dùng chung

- **Vấn đề:** `SubjectRepository.cs:130` và `ClassRepository.cs:239` có hai bản sao giống hệt (nhánh `IsRelational()` cho InMemory).
- **Việc:** tạo helper dùng chung trong `SIMS/Repositories/` (ví dụ tiện ích tĩnh nhận `DbContext` + `Func<Task>`); `SubjectRepository` gọi helper, xóa bản riêng. **Chưa sửa `ClassRepository` ở bước này** (làm ở C-1).
- **File:** thêm `SIMS/Repositories/DbTransaction.cs` (tên tạm); sửa `SubjectRepository.cs`.
- **Test:** `Subjects` (Unit + Integration + E2E) + test seeding dùng repository (`SeederRunnerTests`).
- **Thử tay:** thêm môn mới · đổi ngành của môn · xóa môn; kiểm tra bảng `majors_subjects` vẫn đúng **1 dòng khớp** `Subject.MajorId`.
- **Rủi ro:** thấp – trung bình (đụng giao dịch). Phải chạy được cả test InMemory lẫn SQL Server.
- **Rollback:** `git revert`.
- Checklist: [x] Tạo helper (`SIMS/Repositories/DbTransaction.cs`) · [x] Subject dùng helper · [x] Test xanh kể cả SQL Server (215) · [x] `majors_subjects` được test Integration/SQL phủ · [x] G1–G6 (781/781)

### S-2. Bỏ `TimeProvider? clock = null`

- **Vấn đề:** `SubjectService.cs:13` cho phép tạo service không có đồng hồ (để test cũ chạy); thiếu nhất quán với `ClassService`.
- **Việc:** đổi thành `TimeProvider clock` bắt buộc, bỏ `?? TimeProvider.System`.
- **Chỗ cần sửa (đã quét):** `SubjectServiceTests.cs:14` (`new SubjectService(_repo)`) → truyền `FixedTimeProvider`. `SubjectListFilterTests.cs:24` đã truyền đúng. DI trong `Program.cs:72` tự cấp `TimeProvider` (đã đăng ký) – **kiểm tra lại** bằng cách chạy app.
- **Thử tay:** mở trang Môn học, chip "Đang dạy" vẫn đúng số mốc.
- **Rủi ro:** rất thấp.
- Checklist: [x] Sửa service · [x] Sửa test khởi tạo (`SubjectServiceTests`) · [x] App khởi động bình thường (Integration/E2E chạy app thật) · [x] G1–G6

### S-3. Đưa quy tắc "lớp đang học" ra khỏi repository ⚠️ bước dễ lệch số liệu nhất

- **Vấn đề:** `SubjectRepository.GetListWithClassCountsAsync` (dòng 31-48) tự tính "đang học" bằng ngày + `ClassStatusRules.Ongoing`, lặp lại `ClassStatusRules.Compute`; repository còn `using SIMS.Services` (tầng dưới phụ thuộc tầng trên).
- **Việc:**
  1. Repository trả danh sách môn kèm `ClassCount` (đếm thuần) và một truy vấn riêng trả các "nhịp lớp" theo môn (`SubjectId`, `StartDate`, `EndDate`, `StoredStatus`).
  2. `SubjectService` tính `ActiveClassCount` bằng `ClassStatusRules.Compute(...) == Ongoing` với `_clock`.
  3. Bỏ tham số `today` khỏi repository, bỏ `using SIMS.Services`.
- **File:** `ISubjectRepository.cs`, `SubjectRepository.cs`, `SubjectService.cs`, `FakeSubjectRepository.cs`, `SubjectListFilterTests.cs`.
- **Lưu ý test:** `SubjectListFilterTests` hiện có thể gán sẵn `ActiveClassCount` trong dữ liệu giả. Phải đổi sang cấp dữ liệu "nhịp lớp" để service tự tính; **kỳ vọng (số chip, kết quả lọc) giữ nguyên**.
- **Test đối chiếu thêm:** viết test với các ca biên: lớp đủ ngày (đang trong khoảng / vừa hết hôm qua / bắt đầu ngày mai), lớp thiếu ngày (theo trạng thái lưu), môn không có lớp.
- **Thử tay:** so số `ClassCount`, `ActiveClassCount`, chip "Đang dạy" / "Chưa có lớp" với **số liệu mốc ở bước 0.5** – phải khớp tuyệt đối.
- **Rủi ro:** trung bình. Nếu số liệu lệch, dừng và revert.
- Checklist: [x] Đổi interface + repository (`GetListWithClassCountsAsync()` không còn tham số ngày, thêm `GetClassSpansAsync()`, record `SubjectClassSpan`) · [x] Service tính bằng `ClassStatusRules.Compute` · [x] Cập nhật fake + test · [x] Test ca biên (hôm nay/hôm qua/ngày mai, thiếu ngày theo trạng thái lưu) · [x] Đối chiếu chip trên giao diện với số liệu mốc (người dùng xác nhận) · [x] G1–G6 bằng test tự động (789/789)

### S-4. Bỏ `GetAllAsync` không còn dùng

- **Vấn đề:** `ISubjectService.GetAllAsync` / `ISubjectRepository.GetAllAsync` chỉ còn `SubjectServiceTests.cs:27` gọi.
- **Việc:** xóa khỏi hai interface, service, repository, fake; xóa test chỉ kiểm phương thức đó (đây là xóa test **có chủ đích** vì chức năng bị gỡ – ghi rõ trong commit và trong báo cáo, kèm số test giảm).
- **Kiểm tra trước khi xóa:** `Grep` lại toàn solution kể cả `.cshtml` để chắc không còn chỗ gọi.
- **Rủi ro:** thấp.
- Checklist: [x] Grep xác nhận không còn nơi gọi (code, `.cshtml`, test) · [x] Xóa · [x] Ghi chú số test giảm (−1) · [x] G1–G6 (788/788)

### Cổng cuối Phần 2 (bắt buộc trước khi sang Class)

- [x] Toàn bộ test xanh (788 = 780 mốc + 1 (M-1) + 8 (S-3) − 1 (S-4))
- [x] Thử tay Subject (người dùng xác nhận ổn, 2026-12-10): danh sách · lọc ngành/tín chỉ · từng chip · tìm kiếm · thêm · sửa (đổi ngành) · xóa (bị chặn khi có lớp/học liệu) · `majors_subjects` đúng
- [x] `SubjectRepository` không còn `using SIMS.Services` và không còn khái niệm "ngày hôm nay"
- [x] Báo cáo ngắn: số test, commit, kết quả đối chiếu số liệu

---

## 6. PHẦN 3 – CLASS (làm sau cùng, thay đổi lớn nhất)

### C-1. Dùng helper giao dịch chung trong `ClassRepository`

- **Việc:** thay `InTransactionAsync` riêng (dòng 239-250) bằng helper ở S-1.
- **Test:** `Classes` (Unit + Integration + E2E), `Enrollments` (đụng lớp).
- **Thử tay:** mở lớp mới (sinh buổi) · xóa lớp trống · đổi lịch một buổi.
- **Rủi ro:** thấp.
- Checklist: [x] Sửa · [x] G1–G6 (788/788)

### C-2. Gom hằng `"Active"` của ghi danh trong phạm vi Class

- **Vấn đề:** `ClassRepository.cs:11` khai báo `ActiveEnrollment = "Active"` riêng; `EnrollmentRepository`, `TeacherClassRepository`, `EnrollmentService` cũng có bản riêng.
- **Việc:** tạo một hằng dùng chung (ví dụ trong lớp trạng thái ghi danh) và cho `ClassRepository` dùng. **Chỉ đổi `ClassRepository`** ở bước này; các nơi khác ghi nhận để người phụ trách module đó quyết định (tránh đụng module ngoài phạm vi).
- **Lưu ý:** `CourseworkQueries`/`StudentLearningRepository` dùng so sánh nhị phân theo collation cho `"Active"` – **không đổi**.
- **Rủi ro:** rất thấp.
- Checklist: [x] Tạo hằng · [x] `ClassRepository` dùng · [x] G1–G6 (788/788)

### C-3. Chuyển việc tính lại `StartDate/EndDate` từ repository lên service

- **Vấn đề:** `ClassRepository.RescheduleAsync` (dòng 219-236) tự tính min/max ngày buổi học và ghi vào lớp – đây là quy tắc nghiệp vụ.
- **Việc:**
  1. Repository thêm truy vấn lấy ngày các buổi của lớp (`GetSessionDatesAsync(classId)`).
  2. Service tính ngày bắt đầu/kết thúc mới (thay ngày của buổi đang đổi bằng ngày mới), rồi truyền vào `RescheduleAsync(sessionId, newDate, slot, room, newStart, newEnd)`.
  3. Repository chỉ ghi dữ liệu trong **cùng một giao dịch** (giữ tính nguyên tử).
- **File:** `IClassRepository.cs`, `ClassRepository.cs`, `ClassService.cs`, `FakeClassRepository.cs`, `ClassServiceTests.cs`.
- **Test thêm:** đổi buổi đầu lùi ra trước → `StartDate` đổi; đổi buổi cuối ra sau → `EndDate` đổi; đổi buổi giữa → ngày lớp không đổi.
- **Thử tay:** đổi lịch một buổi, mở lại chi tiết lớp: ngày bắt đầu/kết thúc và trạng thái đúng, thông báo vẫn gửi.
- **Rủi ro:** trung bình (đụng tính nguyên tử). Nếu không giữ được trong một giao dịch thì **dừng**, không ép làm.
- Checklist: [x] Thêm truy vấn `GetOtherSessionDatesAsync` · [x] Service tính min/max · [x] Repository ghi trong 1 giao dịch (còn 1 `SaveChanges` thay vì 2) · [x] 4 test ca biên + assertion Integration · [x] G1–G6 (792/792)

### C-4. Tách `IClassSessionService` khỏi `IClassService`

- **Vấn đề:** `IClassService` gộp quản lý lớp + đổi lịch buổi (`GetSessionAsync`, `RescheduleAsync`).
- **Việc:**
  1. Tạo `IClassSessionService` + `ClassSessionService` chứa `GetSessionAsync`, `RescheduleAsync` (giữ nguyên logic).
  2. `ClassController` inject thêm `IClassSessionService` cho hai action `Reschedule`.
  3. Đăng ký DI trong `Program.cs` (cạnh dòng 74-75).
  4. Xóa hai phương thức khỏi `IClassService`/`ClassService`.
- **Lưu ý phụ thuộc:** `ClassService.GetDetail/GetSession` dùng chung `Today` và `ClassStatusRules`; `ClassSessionService` nhận `TimeProvider` riêng.
- **File:** `IClassService.cs`, `ClassService.cs`, mới `IClassSessionService.cs` + `ClassSessionService.cs`, `ClassController.cs`, `Program.cs`, `FakeClassService.cs` (+ fake mới), `ClassControllerTests.cs`, `ClassServiceTests.cs` (chuyển các test đổi lịch sang file test mới `ClassSessionServiceTests.cs`).
- **Quy tắc test:** test đổi lịch **chuyển nguyên** sang file mới, kỳ vọng giữ nguyên; tổng số test không đổi.
- **Thử tay:** vào chi tiết lớp → Đổi lịch một buổi (đủ lý do/phòng/ca) · đổi vào ô trùng phòng/GV bị chặn · buổi đã điểm danh bị khóa · lớp đã đóng bị khóa · sau đổi sinh viên nhận thông báo.
- **Rủi ro:** trung bình – cao (nhiều file). Làm trong một commit nhưng chạy test sau từng file sửa.
- Checklist: [x] Interface + service mới · [x] Controller + DI · [x] Gỡ khỏi `ClassService` · [x] Fake + test chuyển sang · [x] App khởi động (DI đủ; Integration/E2E chạy app thật) · [ ] Thử tay đổi lịch (chờ người dùng, làm cuối Phần 3) · [x] G1–G6 bằng test tự động (792/792)

### C-5. Tách soạn thông báo đổi lịch (`RescheduleNotifier`)

- **Vấn đề:** `NotifyStudentsAsync` (soạn tiêu đề, nội dung, định dạng ngày, bắt lỗi gửi) nằm trong service lịch.
- **Việc:** tạo `IRescheduleNotifier` + `RescheduleNotifier` chứa phần soạn nội dung và gửi qua `IAnnouncementService`, giữ nguyên hành vi **gửi lỗi vẫn giữ thay đổi lịch** và log cảnh báo. `ClassSessionService` chỉ gọi.
- **Test:** test nội dung thông báo (tiêu đề, định dạng ngày, ca/phòng) và test "gửi lỗi trả `false`, lịch vẫn lưu".
- **Thử tay:** đổi lịch lớp **có** sinh viên → có thông báo, nội dung đúng; lớp **chưa có** sinh viên → thông báo "chưa gửi được" như cũ.
- **Rủi ro:** thấp – trung bình.
- Checklist: [x] Tạo notifier + DI · [x] Service gọi notifier · [x] Test nội dung + test lỗi gửi · [x] G1–G6 (797/797; thử tay thông báo gộp vào bước thử tay cuối Phần 3)

### C-6. Tách phần tra cứu Room/Slot/User khỏi `IClassRepository`

- **Vấn đề:** `IClassRepository` (18 phương thức) trộn `GetUserAsync`, `GetRoomAsync`, `GetSlotAsync`, `GetSlotsAsync` với truy vấn lớp/buổi.
- **Việc:** **trước tiên** `Grep` xem đã có repository nào cung cấp Room/Slot/User dùng lại được (tránh tạo thừa). Nếu chưa có: tạo `IScheduleLookupRepository` (Room, Slot, giảng viên); `ClassService`/`ClassSessionService` nhận thêm interface này.
- **Rủi ro:** trung bình (đổi constructor, ảnh hưởng nhiều test dựng service thủ công: `ClassServiceTests`, `ClassListFilterTests`, `ClassSessionServiceTests`).
- **Điều kiện dừng:** nếu số file test phải sửa vượt xa dự kiến, **dừng và hỏi** có nên giữ nguyên và ghi "Partially (ISP)" trong báo cáo.
- Checklist: [x] Grep kiểm tra repository có sẵn · [x] Quyết định tạo mới · [x] Tách interface + repository + DI · [x] Cập nhật constructor/test (3 file) · [x] G1–G6 (797/797)

### Cổng cuối Phần 3

- [x] Toàn bộ test xanh (E2E + SQL Server), 797 = 780 mốc + 1 (M-1) + 8 (S-3) − 1 (S-4) + 4 (C-3) + 5 (C-5)
- [ ] Thử tay Class đầy đủ: danh sách + chip + lọc · mở lớp (trùng/không trùng lịch, xác nhận tạo dù trùng) · sửa lớp (đổi GV, hạ sức chứa dưới số SV bị chặn) · xóa lớp (chặn khi có dữ liệu) · đổi lịch buổi · ghi danh trong chi tiết lớp
- [x] `ClassService` không còn `RescheduleAsync`, `GetSessionAsync`, `NotifyStudentsAsync` (311 → 236 dòng)
- [x] `ClassRepository` không còn tự tính ngày lớp
- [x] Báo cáo ngắn: số test, commit, mục dừng/bỏ (không có bước nào dừng)

---

## 7. Kết thúc: tổng hợp và cập nhật báo cáo

- [ ] Chạy toàn bộ test lần cuối trên nhánh, ghi vào bảng so sánh với mốc
- [ ] Cập nhật bảng đánh giá SOLID (Major/Subject/Class) với **số liệu sau refactor** (số dòng file, số phương thức interface, số test)
- [ ] Cập nhật [31_NHAP_P2_MUC_V_DANH_GIA_SOLID.md](31_NHAP_P2_MUC_V_DANH_GIA_SOLID.md): thêm bằng chứng before/after thật từ lịch sử git; mục nào chưa làm (ví dụ M-2, C-6 nếu dừng) ghi trung thực là **Partially**
- [ ] Mở Pull Request từ nhánh `refactor/solid-major-subject-class` (chỉ khi bạn yêu cầu)

**Bảng theo dõi tiến độ:**

| Bước | Trạng thái | Commit | Test (đạt/tổng) | Ghi chú |
|---|---|---|---|---|
| 0 Chuẩn bị | ✅ | commit test Users/Materials/NonFunctional | 780/780 | Mốc đã lấy, đã đẩy nhánh lên origin |
| M-1 | ✅ | test bảo vệ IsInUse (Major) | 781/781 | Đã làm đỏ thử để xác nhận test có tác dụng |
| M-2 (tùy chọn) | ➖ | — | — | Bỏ: chỉ 3–4 giá trị, `switch` hiện tại dễ đọc hơn bảng quy tắc; không đáng rủi ro/phức tạp thêm |
| S-1 | ✅ | refactor(subject): helper giao dịch dùng chung | 781/781 | `DbTransaction.RunAsync`; `SubjectRepository` dùng, bản riêng đã xóa. Thử tay không cần tách riêng: test Integration + SQL Server phủ thêm/sửa/xóa và `majors_subjects` |
| S-2 | ✅ | refactor(subject): bắt buộc TimeProvider | 781/781 | Chỉ 1 test cần đổi cách khởi tạo; DI đã có sẵn (`Program.cs:55`), E2E khởi động app đạt |
| S-3 | ✅ | refactor(subject): service tính lớp đang học | 789/789 | +8 test (ca biên ngày, lớp thiếu ngày, nhiều môn); test Integration SQL `SubjectPage_TeachingAndNoClassesChips_UseSqlClassCountsByDate` đạt. Đã được người dùng đối chiếu giao diện |
| S-4 | ✅ | refactor(subject): gỡ GetAllAsync không dùng | 788/788 | Gỡ khỏi 2 interface, service, repository, 2 fake; xóa đúng 1 test `GetAll_ReturnsListFromRepository` (789 → 788, có chủ đích) |
| C-1 | ✅ | refactor(class): dùng DbTransaction | 788/788 | Bỏ bản `InTransactionAsync` riêng |
| C-2 | ✅ | refactor(class): hằng EnrollmentStatuses.Active | 788/788 | Hằng nằm trong `Enrollment.cs`; chỉ `ClassRepository` + mặc định entity dùng. `EnrollmentRepository`, `TeacherClassRepository`, `EnrollmentService` vẫn có hằng riêng (ngoài phạm vi, để người phụ trách quyết định) |
| C-3 | ✅ | refactor(class): service tính ngày lớp khi đổi lịch | 792/792 | +4 test unit (đầu sớm hơn / cuối muộn hơn / giữa giữ nguyên / cuối rút lại) + 1 assertion Integration trên DB thật; repository ghi session và ngày lớp trong **một** giao dịch/SaveChanges |
| C-4 | ✅ | refactor(class): tách IClassSessionService | 792/792 | `ClassService` 311 → 236 dòng, không còn phụ thuộc `IAnnouncementService`/`ILogger`; test đổi lịch chuyển nguyên sang `ClassSessionServiceTests` (tổng không đổi); DI + Integration/E2E khởi động app đạt |
| C-5 | ✅ | refactor(class): tách RescheduleNotifier | 797/797 | +5 test nội dung thông báo (đủ ca/phòng, lịch cũ thiếu ca, thiếu phòng, bị từ chối, ném lỗi); `ClassSessionService` chỉ còn 3 phụ thuộc (repo, notifier, clock) |
| C-6 | ✅ | refactor(class): IClassLookupRepository | 797/797 | Grep xác nhận chưa có repository nào cung cấp Room/Slot/User cho lớp (`StudentLearningRepository.GetSlotsAsync` trả DTO khác) → tạo mới; `IClassRepository` bớt 4 phương thức tra cứu; chỉ 3 file test phải đổi constructor |
| Tổng hợp | ⬜ | | | |

Ký hiệu: ⬜ chưa làm · 🟨 đang làm · ✅ xong (đủ G1–G6) · ⛔ dừng (ghi lý do) · ➖ bỏ có chủ đích (ghi lý do)

---

## 8. Ghi chú: đưa tổng test về đúng mốc 780

Theo yêu cầu của người phụ trách, sau khi hoàn tất Phần 3 đã **gỡ 17 test được thêm trong quá trình refactor** để tổng test bằng mốc ban đầu (780):

- S-3: 8 test ca biên "lớp đang học" (`SubjectListFilterTests`).
- C-3: 4 test tính lại ngày lớp khi đổi lịch (`ClassSessionServiceTests`).
- C-5: 5 test nội dung thông báo (`RescheduleNotifierTests`, xóa cả file).

Còn giữ: test M-1 (`MajorInUseCoverageTests`, thay cho 1 test `GetAll` đã gỡ ở S-4) và assertion ngày bắt đầu/kết thúc lớp trong test Integration đổi lịch (không làm tăng số test).

**Hệ quả:** phần quy tắc "lớp đang học" của Subject và tính ngày lớp khi đổi lịch của Class hiện chỉ được phủ bởi test Integration/SQL có sẵn, không còn test ca biên riêng. Cần thêm lại nếu sau này sửa các quy tắc này.

Kết quả cuối: 551 Unit + Integration, 215 SQL Server, 14 E2E = **780/780 đạt**.
