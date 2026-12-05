# Hướng dẫn kiểm thử chung — đợt 1

Phạm vi: nền tảng test trên .NET11, helper EF Core InMemory và cách chạy/thêm test. Các test Auth, OTP, Authorization và UserService đã có trên main được giữ nguyên; đợt này chỉ thay cách chuẩn bị dữ liệu của UserServiceTests và thêm test helper. Chức năng điểm danh, thời khóa biểu, thông báo, SQL/HTTP/browser test của chúng sẽ được bàn giao ở các nhánh sau.

Kiểm chứng trên chính nhánh này: **21/21 test đạt**,0 fail/skip, build không lỗi/cảnh báo; gồm19 ca đã có trên main và2 ca helper mới. Đã tạo TRX và `coverage.cobertura.xml` bằng lệnh ở mục5. Không dùng kết quả322 test của bản đầy đủ để đại diện cho đợt1.

## 1. Chuẩn bị và chạy

Chạy tại thư mục chứa `SIMS.slnx`. Cần .NET SDK11 và package trong hai project. Máy mới restore trước:

```powershell
dotnet --list-sdks
dotnet restore SIMS.slnx
dotnet test SIMS.slnx -c Release --no-restore
```

Release tránh ghi đè bản Debug khi ứng dụng đang chạy cấu hình mặc định. Nếu app đang chạy Release, dùng cấu hình khác hoặc dừng đúng app trước khi build. Không cần chạy web app để chạy bộ test của đợt1.

Lệnh chọn nhóm:

```powershell
# Các ca UserService hiện có, dùng helper dữ liệu RAM chung
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~UserServiceTests'

# Hai ca kiểm tra sự độc lập của database và chia sẻ qua context mới
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~InMemoryTestDatabaseTests'

# Liệt kê các ca được runner phát hiện
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --list-tests
```

Không xem kết quả0 test là đạt. Không cộng nhiều lần chạy cùng một ca thành nhiều ca kiểm thử khác nhau.

## 2. Helper InMemory dùng chung

Mỗi instance `InMemoryTestDatabase` có tên GUID và `InMemoryDatabaseRoot` riêng. Helper không đọc appsettings, không nhận connection string và không kết nối SQL Server. Nó không tự seed dữ liệu nghiệp vụ.

```csharp
using Microsoft.EntityFrameworkCore;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

// Đặt trong một phương thức [Fact] của SIMS.Tests.
await using var database = new InMemoryTestDatabase();
await using (var write = database.CreateContext())
{
    var service = new UserService(new UserRepository(write));
    await service.CreateAsync(new User
    {
        Email = "student@test.invalid",
        FullName = "Sinh viên kiểm thử",
        Role = Roles.Student
    }, "test-password-123");
}

await using var read = database.CreateContext();
var saved = await read.Users.SingleAsync();
Assert.Equal("student@test.invalid", saved.Email);
Assert.True(BCrypt.Net.BCrypt.Verify("test-password-123", saved.HashPassword));
```

- Tạo helper mới cho từng kịch bản độc lập; không giữ helper/DbContext trong biến static dùng chung cả bộ test.
- Nhiều context tạo từ cùng helper đọc chung dữ liệu đã SaveChanges nhưng có tracking riêng. Dùng context mới khi muốn kiểm tra dữ liệu đã lưu.
- Dispose các context trước helper. Hỗ trợ `using` và `await using`; cleanup chỉ dọn database RAM của instance đó, không truy cập SIMS.
- Không dùng cùng một DbContext cho các tác vụ song song.

`UserServiceTests.cs` là ví dụ áp dụng vào Service/Repository hiện có. `Unit/InMemoryTestDatabaseTests.cs` chứng minh hai kịch bản dùng cùng khóa vẫn độc lập, dọn một kịch bản không làm mất dữ liệu kịch bản kia và dữ liệu qua context mới không bị nhầm với entity đang tracking.

## 3. Chọn loại test

| Cần kiểm tra | Cách làm |
|---|---|
| Quy tắc Service | Fake của interface hoặc InMemory nếu chỉ cần truy vấn EF đơn giản |
| Truy vấn/lưu dữ liệu RAM, vòng đời context | Helper InMemory trong đợt1 |
| Định nghĩa `[Authorize]` và role trên Controller | Các ca `AuthorizationTests` đang có; đây không phải bằng chứng request HTTP thật đã bị chặn |
| Trạng thái OTP và hạn dùng trong session giả | Các ca `OtpServiceTests` đang có, không gửi email thật |
| Unique/FK/check, rollback, Serializable, collation/khóa SQL | Cần test SQL Server riêng trong đợt chức năng tương ứng |
| Cookie, CSRF, form/Razor qua HTTP hoặc tương tác trình duyệt | Cần host/browser test riêng khi bàn giao chức năng tương ứng |

EF InMemory không chứng minh constraint hoặc transaction của SQL Server. Test trùng email trong UserService chứng minh kiểm tra của Service, không thay thế test unique index. Không tắt cảnh báo transaction của InMemory để xem như đã kiểm tra rollback SQL.

Nhánh đợt1 chưa có fixture SQL hoặc test `Category=SqlServer`; không dùng bộ lọc này rồi báo0 ca là đạt. Khi thêm các đợt SQL sau, tạo database GUID riêng và gắn trait để tách nhóm; không dùng database SIMS thật làm nơi test và không chạy script bảo trì dữ liệu để chuẩn bị test.

## 4. Thêm test mới

1. Đặt test quy tắc/helper trong `Unit/`; test HTTP/SQL khi có đặt trong `Integration/`. Giữ helper dùng lại trong `Helpers/`, fake trong `Fakes/` khi cần. Test cũ ở gốc project vẫn được runner phát hiện.
2. Dùng tên mô tả điều kiện/kết quả, chuẩn bị dữ liệu tối thiểu → gọi hành vi → đối chiếu kết quả và tác động lưu trữ.
3. Đọc dữ liệu qua context mới khi cần chứng minh SaveChanges. Mỗi test tạo helper riêng, không phụ thuộc thứ tự chạy.
4. Chạy nhóm vừa thay đổi; khi đạt, chạy solution và lưu TRX. Chỉ thêm SQL/HTTP test khi có thành phần cần kiểm tra tương ứng.

## 5. Lưu kết quả và coverage

```powershell
$testRunDir = Join-Path $env:TEMP ('sims-test-foundation-' + [guid]::NewGuid().ToString('N'))
dotnet test SIMS.slnx -c Release --no-restore --logger 'trx;LogFileName=results.trx' --collect 'XPlat Code Coverage' --results-directory $testRunDir
```

TRX ghi số passed/failed/skipped; collector tạo `coverage.cobertura.xml` trong thư mục con. Coverage là bằng chứng bổ sung, chưa có ngưỡng phần trăm bắt buộc trong gói này. `.gitignore` giữ kết quả test, coverage, database/backup và artifact review ngoài commit.

## 6. Xử lý lỗi

| Hiện tượng | Cách xử lý |
|---|---|
| SDK không hỗ trợ net11.0 | Cài SDK11; không hạ target của nhóm |
| Thiếu assets/package | Restore; kiểm tra NuGet/network, giữ phiên bản trong csproj |
| SIMS.exe bị khóa | Dùng cấu hình khác với app đang chạy |
| Không thấy test mong muốn | Kiểm tra filter, tên lớp và kết quả `--list-tests` |
| Lỗi cần SQL Server nhưng chỉ chạy InMemory | Viết test SQL riêng ở đợt chức năng đó; không coi InMemory là SQL |

Hướng dẫn này hoàn thành phần nền tảng đợt1, không khẳng định các màn hoặc module toàn nhóm đã được ghép. Báo cáo P6/M4/D2 được thực hiện riêng.
