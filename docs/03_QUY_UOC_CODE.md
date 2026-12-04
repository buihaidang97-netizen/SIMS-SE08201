# 03 – Quy ước code

Mục tiêu: cả 4 người viết ra code **nhìn như của một người**, đúng chuẩn thầy, và dễ chấm SOLID (M3).

## 1. Đặt tên

| Thành phần | Quy ước | Ví dụ |
|---|---|---|
| Namespace | `SIMS.<Tầng>` | `SIMS.Services`, `SIMS.SimsDB.Entities` |
| Class / Method / Property | PascalCase | `EnrollmentService`, `GetByStudentCode` |
| Interface | tiền tố `I` | `IEnrollmentService` |
| Biến cục bộ / tham số | camelCase | `studentCode`, `classId` |
| Field private | `_camelCase` | `_repository`, `_dbContext` |
| Method async | hậu tố `Async` + trả `Task` | `LoginUserAsync` |
| Entity | danh từ số ít | `User`, `Enrollment` |
| ViewModel | hậu tố `ViewModel` | `LoginViewModel` |
| Bảng DB | danh từ số nhiều | `Users`, `Enrollments` |

- **1 class = 1 file**, tên file trùng tên class.
- File nằm đúng thư mục theo tầng (`Services/`, `Repositories/`, `Interfaces/`...).
- Bật `Nullable` + `ImplicitUsings` (đã có trong `.csproj`).

## 2. Quy tắc theo tầng (bắt buộc)

**Controller**
- Chỉ: nhận request → gọi Service → trả `View()`/`Json()`/`RedirectToAction()`.
- ❌ Không truy cập `DbContext`. ❌ Không chứa logic nghiệp vụ (if/else quy tắc).
- Nhận Service qua constructor (DI).

**Service**
- Chứa logic nghiệp vụ. Phụ thuộc **Interface Repository**, không dùng EF trực tiếp.
- Trả về Entity/DTO hoặc kết quả enum (vd `EnrollmentResult`), không trả `IActionResult`.

**Repository**
- Chỉ thao tác dữ liệu qua `DbContext` (EF). Không chứa quy tắc nghiệp vụ.
- Dùng async: `FirstOrDefaultAsync`, `FindAsync`, `ToListAsync`, `SaveChangesAsync`.

**Entity vs ViewModel**
- Entity chỉ để map DB. Đẩy ra View bằng **ViewModel/DTO** (trong `Models/`), không ném thẳng entity có mật khẩu ra View.

### Mẫu chuẩn (copy làm khuôn)
```csharp
// Interfaces/IEnrollmentService.cs
namespace SIMS.Interfaces;
public interface IEnrollmentService
{
    Task<EnrollmentResult> EnrollAsync(int studentId, int classId);
}

// Services/EnrollmentService.cs
namespace SIMS.Services;
public class EnrollmentService : IEnrollmentService
{
    private readonly IEnrollmentRepository _repo;
    public EnrollmentService(IEnrollmentRepository repo) => _repo = repo;

    public async Task<EnrollmentResult> EnrollAsync(int studentId, int classId)
    {
        // ... 6 quy tắc nghiệp vụ ở đây ...
    }
}
```
Đăng ký DI trong `Program.cs` (mỗi người thêm dòng của mình):
```csharp
builder.Services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
```

## 3. SOLID – áp ở đâu (phục vụ M3)

| Nguyên tắc | Thể hiện trong project |
|---|---|
| **SRP** | Mỗi tầng 1 việc: Controller ≠ Service ≠ Repository |
| **OCP** | Thêm loại chấm điểm / định dạng báo cáo = thêm class mới (Strategy/Factory), không sửa code cũ |
| **LSP** | Mọi Repository cài cùng Interface phải hành xử như nhau (CSV/SQLite/SQL Server thay được) |
| **ISP** | Interface nhỏ, tách riêng theo nhu cầu (vd đọc vs ghi) |
| **DIP** | Service phụ thuộc Interface, bản cài cụ thể được bơm qua DI trong `Program.cs` |

## 4. 4 Design Pattern – đặt ở đâu (M3)

| Pattern | Nhóm | Vị trí | Chủ |
|---|---|---|---|
| **Factory** | Creational | `Patterns/Factory/` – chọn `IReportExporter` theo format | HIẾU |
| **Adapter** | Structural | `Repositories/` – bọc `DbContext` sau Interface | ĐĂNG |
| **Strategy** | Behavioural | `Patterns/Strategy/` – chọn `IAssignmentGrader` lúc chạy | HIẾU |
| **Observer** | Behavioural | `Patterns/Observer/` – publish bài tập → nhiều subscriber | NGỌC |

## 5. Comment & format

- Comment giải thích **tại sao**, không mô tả lại code hiển nhiên.
- Mỗi **method nghiệp vụ** trong Service (vd `EnrollAsync`, `GradeAsync`) có 1–2 dòng `///` nói *hàm làm gì* và *quy tắc chính*, để người review và thầy hiểu nhanh mà không phải đọc hết thân hàm.
- Format bằng tính năng mặc định của Visual Studio (`Ctrl+K, Ctrl+D`) trước khi commit.
- Tiếng Anh cho tên định danh; comment có thể tiếng Việt.
- Việc *giải thích mình làm gì / sửa gì* bằng commit body, mô tả PR và nhật ký cá nhân là **bắt buộc** – xem [`04_QUY_UOC_GIT_GITHUB.md`](04_QUY_UOC_GIT_GITHUB.md) mục 3.1.

## 6. Checklist trước khi mở Pull Request

- [ ] Build không lỗi (`dotnet build`).
- [ ] Test của mình chạy xanh (`dotnet test`).
- [ ] Đặt tên đúng quy ước, 1 class/file, đúng thư mục.
- [ ] Controller không chạm DbContext; Service không trả `IActionResult`.
- [ ] Đã `Ctrl+K,Ctrl+D` format.
- [ ] Không commit `bin/`, `obj/`, `.vs/`, `*.db`, file secret.
