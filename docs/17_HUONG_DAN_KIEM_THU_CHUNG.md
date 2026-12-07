# Hướng dẫn kiểm thử chung

Cập nhật 2026-12-06. Áp dụng cho `SIMS.slnx` và `SIMS.Tests` trên .NET 10. Tài liệu này hướng dẫn chạy, chọn dữ liệu và thêm test cho cả nhóm; không thay thế báo cáo P6/M4/D2. Việc ghép module của Hiếu/Thắng và nghiệm thu tích hợp toàn nhóm được để sau theo yêu cầu người dùng.

Kết quả bàn giao: **308/308 test đạt**, không fail/skip (163 SQL Server,145 không phụ thuộc SQL); lệnh coverage tại mục6 đã chạy thành công. TRX và coverage ở `%TEMP%/sims-test-guide-9c4501f368ea472c889238e1a00ddfd3`. Hai test mới kiểm tra helper InMemory, năm test UserService chuyển sang dùng helper mà giữ nguyên hành vi. Cả15 bảng của SIMS giữ nguyên số bản ghi/hash và định danh database trong lượt này. Demo điểm danh RAM68/68 và Observer30/30 được kiểm tra riêng, không cộng vào308 vì có test liên kết cùng mã. 68 kiểm tra browser là bằng chứng lượt trước, không chạy lại khi chỉ đổi helper/tài liệu/cấu hình demo.

Sau pull commit Auth `e8a9f23`, toàn solution **322/322 đạt** (163 SQL,159 không SQL), không fail/skip; TRX ở `%TEMP%/sims-before-pull-09d73964f76a4491bcf05994389ed6f7/test-results/after-pull.trx`. `Helpers/PasswordLoginTestServices.cs` nối các dịch vụ đăng nhập mật khẩu thật trong host SQL/HTTP, chặn email/Firebase bên ngoài; form test dùng Login.Email/Login.Password theo controller mới. Các script browser/smoke chọn prefix theo form thật để dùng được cả phiên đang mở và bản Auth mới. Chỉ phân tích cú pháp script sau lần chỉnh này, không coi đó là chạy lại Chrome.

Khi đóng gói đợt2–7, thêm3test SQL hồi quy cho chuỗi lỗi EF bọc sâu; bản đủ **325/325 đạt** (166 SQL,159 không SQL),0fail/skip/cảnh báo. Các mốc308/322 phía trên là lịch sử. Kết quả mới tại `.local-review/remaining-test-results/final/` của bản làm việc có TRX/coverage, và snapshot MVC tại thư mục snapshots bên cạnh; các artifact này không đưa vào Git.

Browser trong lượt đóng gói đã chạy lại **68/68 đạt**, gồm48 kiểm tra bảy màn/responsive với snapshot MVC mới và20 kiểm tra ngày/tuần/lọc trên app hiện tại. Các lần trước không chạy Chrome là ghi nhận lịch sử, không phải giới hạn của lần bàn giao này.

## 1. Chuẩn bị và chạy

Chạy các lệnh từ thư mục chứa `SIMS.slnx`. Cần .NET SDK 10 (ghim trong `global.json`) và các package trong hai project. Kiểm tra SDK, restore một lần trên máy mới:

```powershell
dotnet --list-sdks
dotnet restore SIMS.slnx
```

Các lệnh chính:

| Mục đích | Lệnh |
|---|---|
| Tất cả test của solution | `dotnet test SIMS.slnx -c Release --no-restore` |
| Nhóm không cần SQL Server | `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "Category!=SqlServer"` |
| Chỉ SQL Server | `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "Category=SqlServer"` |
| Unit test điểm danh | `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AttendanceServiceTests"` |
| Liệt kê ca SQL | `dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --list-tests --filter "Category=SqlServer"` |

Chạy nhiều lớp test trong một lệnh bằng bộ lọc nối với `|`:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~UserServiceTests|FullyQualifiedName~InMemoryTestDatabaseTests"
```

Release giúp tránh ghi đè file Debug khi ứng dụng đang chạy bằng launch profile mặc định. Nếu ứng dụng đang chạy Release, hãy dùng cấu hình còn lại hoặc dừng đúng ứng dụng trước khi build. Không cần chạy web app để chạy test .NET: host HTTP kiểm thử tự mở cổng loopback ngẫu nhiên rồi tự đóng.

Nhóm `Category!=SqlServer` gồm unit test, EF InMemory và một số test HTTP dùng repository giả; không gọi toàn bộ nhóm này là unit test. Số test được tính theo kết quả runner, không cộng các lần chạy lại hoặc các project demo liên kết lại cùng mã.

## 2. Chọn đúng loại dữ liệu

| Cần chứng minh | Dùng gì | Ví dụ trong repo |
|---|---|---|
| Quy tắc Service, role/roster, trường hợp lỗi | Fake của interface Repository/transaction | `Unit/AttendanceServiceTests.cs`, `Unit/DeadlineReminderServiceTests.cs` |
| Service/Repository truy vấn EF đơn giản, dữ liệu RAM riêng từng ca | `Helpers/InMemoryTestDatabase.cs` | `UserServiceTests.cs` |
| Dữ liệu tồn tại qua context mới trong cùng kịch bản | Nhiều context từ cùng một `InMemoryTestDatabase` | `Unit/InMemoryTestDatabaseTests.cs` |
| Unique/FK/check, collation, rollback, khóa, đồng thời | SQL Server thật qua `AttendanceSqlServerFixture` | `Integration/AttendanceSqlServerTests.cs`, `DeadlineReminderIntegrationTests.cs` |
| Routing, cookie, CSRF, form binding, Razor + SQL | Host HTTP riêng và fixture SQL | `Integration/DatabaseFlowAcceptanceTests.cs`, `PrototypeScreensIntegrationTests.cs` |
| Tương tác dropdown, Back, bố cục responsive | Chrome headless qua script browser | `tools/Test-StudentAttendanceFilterBrowser.ps1` |

EF InMemory không chứng minh các ràng buộc SQL, giao dịch Serializable, `sp_getapplock`, collation hoặc cú pháp SQL. Ví dụ test trùng email ở UserService chứng minh kiểm tra trong Service; để chứng minh unique index cần test SQL. Không tắt cảnh báo transaction của InMemory để giả lập rằng rollback đã được kiểm chứng.

## 3. Helper InMemory dùng chung

Mỗi `new InMemoryTestDatabase()` tạo một database RAM với tên GUID và root riêng. Helper không đọc `appsettings.json`, không nhận connection string và không kết nối SQL Server. Tạo dữ liệu tối thiểu trong test; helper không tự chạy Seeder.

```csharp
using Microsoft.EntityFrameworkCore;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

// Đặt trong một phương thức [Fact] của project SIMS.Tests.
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

Giữ cùng instance helper khi muốn nhiều context đọc chung dữ liệu đã SaveChanges; tạo helper mới cho một kịch bản độc lập. Context mới có tracking riêng. Dispose các context trước helper; helper hỗ trợ cả `using` và `await using`, chỉ dọn database RAM của nó. Không giữ helper/context trong biến static dùng chung cả bộ test, không dùng cùng một DbContext cho các tác vụ song song.

`UserServiceTests` đã dùng helper này để các thành viên có ví dụ chạy được. Test helper xác nhận hai kịch bản dùng cùng khóa vẫn độc lập, dọn một kịch bản không ảnh hưởng kịch bản khác và dữ liệu được đọc qua context mới mà không dùng nhầm entity đang tracking.

## 4. SQL Server riêng cho test

Mặc định fixture dùng `(localdb)\MSSQLLocalDB` với Windows authentication. Máy cần có SQL Server LocalDB đang hoạt động; tài khoản chạy test cần quyền tạo và dọn database kiểm thử riêng.

Nếu dùng SQL Server khác, chỉ cấu hình biến môi trường cho test, không sửa connection string của SIMS:

```powershell
$env:SIMS_TEST_SQLSERVER = 'Server=YOUR_TEST_SERVER;Integrated Security=true;TrustServerCertificate=true'
dotnet test SIMS.slnx -c Release --no-restore --filter "Category=SqlServer"
Remove-Item Env:SIMS_TEST_SQLSERVER
```

Fixture luôn thay `InitialCatalog` bằng `SIMS_AttendanceTests_<GUID>`, kể cả nếu chuỗi đầu vào có sẵn tên database. Nó không đọc database ứng dụng. `DisposeAsync` kiểm tra đúng tên database do fixture tạo trước khi dọn. Không tự gọi EnsureDeleted/Drop trên SIMS; không chép connection string ứng dụng vào code test. Với server yêu cầu mật khẩu, đặt biến cục bộ ngoài repo và không ghi credential vào log/commit.

Mẫu kiểm thử SQL:

```csharp
using SIMS.Tests.Fakes;

[Trait("Category", "SqlServer")]
public sealed class ExampleSqlTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task OpenSheet_ReturnsOwnClass()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var service = AttendanceSqlServerFixture.Service(db);
        var sheet = await service.GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId);
        Assert.True(sheet.Succeeded);
    }
}
```

Đây là mẫu vòng đời fixture và đọc Service; khi kiểm thử lưu, thêm thao tác Save và đối chiếu bằng context khác như `AttendanceSqlServerTests`. Không chạy script bảo trì `tools/sql/MoveSeedDatesToDecember2026.sql` trên SIMS để chuẩn bị một test; `December2026SeedDateTests` tự chuẩn bị dữ liệu trong database riêng.

## 5. Thêm test cho module

1. Đặt test quy tắc trong `Unit/`, test SQL/HTTP trong `Integration/`, helper dùng lại trong `Helpers/` hoặc `Fakes/`. Test cũ `UserServiceTests.cs` vẫn được runner tìm thấy ở thư mục gốc.
2. Tên ca mô tả điều kiện và kết quả, chẳng hạn `Save_OutsideClassStudent_RejectsWholeRequest`. Chuẩn bị dữ liệu, gọi hành vi cần kiểm tra rồi đối chiếu kết quả và tác động lưu trữ.
3. Test SQL phải có `[Trait("Category", "SqlServer")]`; bắt đầu từ fixture trên. Fake và dữ liệu mẫu chỉ được đăng ký trong host test, không đưa vào DI của ứng dụng chính.
4. Dùng `ObserverTimeProvider` để đi qua mốc thời gian, không đợi 24 giờ/2 giờ thật. `DeadlineReminderWorkerTests` là ví dụ kiểm tra worker thử lại và đóng scope đúng vòng đời.
5. Kiểm tra trường hợp thành công, đầu vào/quyền bị từ chối và ranh giới nghiệp vụ liên quan. Với lưu nhiều dòng, kiểm tra thất bại không ghi một phần bằng SQL. Dùng context mới để tránh nhầm dữ liệu tracking với dữ liệu đã commit.
6. Chạy nhóm vừa thay đổi; khi đạt, chạy solution và lưu TRX. Chỉ chạy lại browser khi đổi UI hoặc cần xác minh tương tác thực tế.

## 6. Báo cáo kết quả, coverage và ảnh giao diện

Lưu TRX và coverage ở thư mục không đưa vào Git:

```powershell
$testRunDir = Join-Path $env:TEMP ('sims-tests-' + [guid]::NewGuid().ToString('N'))
dotnet test SIMS.slnx -c Release --no-restore --logger 'trx;LogFileName=results.trx' --collect 'XPlat Code Coverage' --results-directory $testRunDir
```

TRX chứa ca passed/failed/skipped; collector tạo `coverage.cobertura.xml` trong thư mục con theo lượt chạy. Coverage là bằng chứng bổ sung, không tự đặt ngưỡng phần trăm khi đề bài/nhóm chưa quy định. Đạt tất cả test hiện tại không có nghĩa toàn bộ module của cả nhóm đã được tích hợp.

Browser cần Chrome và web app đang chạy. Các lệnh sau đăng nhập/đọc trên SIMS hiện tại; script bảy màn dùng snapshot MVC từ database test cho các form có dữ liệu, không gửi form snapshot vào SIMS:

```powershell
$env:SIMS_PROTOTYPE_UI_SNAPSHOT = Join-Path $env:TEMP 'sims-prototype-review'
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~TeacherToStudentHttpFlow_ValidatesCsrfAndRendersAllPrototypeScreens'
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-PrototypeScreensBrowser.ps1 -SnapshotDirectory $env:SIMS_PROTOTYPE_UI_SNAPSHOT
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-StudentAttendanceFilterBrowser.ps1
Remove-Item Env:SIMS_PROTOTYPE_UI_SNAPSHOT
```

`-CheckDecember2026Dates` của script filter chỉ dùng khi SIMS còn bộ mẫu tháng 12/2026 đã chuyển ở tài liệu15; nó kỳ vọng tài khoản An có CLS01 ngày02/12 và CLS13 ngày14/12. Script filter mặc định cần An có lịch sử ít nhất hai lớp. Đây là điều kiện của script kiểm tra mẫu, không phải điều kiện để ứng dụng hoạt động. `Test-AttendanceBrowser.ps1`, `Test-AttendanceSmoke.ps1` và `Test-NotificationsBrowser.ps1` là công cụ demo/kiểm tra chuyên biệt; đọc tham số và nguồn dữ liệu trước khi dùng, không chạy mặc định trong bộ test chung.

## 7. Khi gặp lỗi

| Hiện tượng | Xử lý |
|---|---|
| SDK không hỗ trợ net10.0 | Cài .NET SDK 10 (bản 10.0.100 trở lên) |
| Thiếu project.assets.json/package | Chạy restore; kiểm tra NuGet/network, giữ phiên bản trong csproj |
| File SIMS.exe bị khóa | Dùng Release khi app chạy Debug; không dừng nhầm process khác |
| SQL không kết nối/quyền tạo database thiếu | Kiểm tra instance/tài khoản hoặc dùng nhóm `Category!=SqlServer`; báo rõ SQL chưa được chạy |
| Bảng/cột của SIMS thiếu khi mở app | Thiếu migration hoặc DB cũ tạo bằng `EnsureCreated()`: tạo migration mới, hoặc sao lưu rồi xóa database `SIMS` để migration tạo lại |
| Test được phát hiện nhưng không chạy | Kiểm tra filter, dấu ngoặc kép và trait; không xem kết quả 0 test là đạt |
| SQL test bị gián đoạn để lại DB GUID | Kiểm tra tên/GUID và tiến trình test trước khi dọn đúng DB test; không dùng lệnh xóa hàng loạt theo prefix |

## 8. Phạm vi nghiệm thu

Hướng dẫn/helper dùng chung có thể bàn giao độc lập. Các ca SQL/HTTP hiện có kiểm tra các thành phần đang nằm trong repo. Theo yêu cầu người dùng, không ghép module của Hiếu/Thắng và không thực hiện nghiệm thu tích hợp toàn nhóm trong lượt này; phần đó cần làm sau khi chia sẻ code. Báo cáo P6/M4/D2 là công việc riêng tiếp theo.

## 9. Kiểm tra bộ lọc prototype mới (2026-12-07)

`PrototypeListFiltersIntegrationTests.cs` bổ sung sáu ca SQL/HTTP trong lớp `PrototypeScreensIntegrationTests`: kết hợp tìm kiếm/phạm vi/trạng thái, tiếng Việt và ký tự `%_[]` như văn bản thường, riêng tư dữ liệu, phân trang hai nguồn, trang vượt giới hạn, giữ ngữ cảnh khi lưu/gửi/thu hồi/đánh dấu đã đọc, kiểm tra đầu vào và số thứ tự buổi ổn định.

`PrototypeListFiltersBrowserTests.cs` có một ca Chrome headless đi từ đăng nhập, thực hiện tìm/lọc/đặt lại, chuyển trang, tải lại và Back qua ba vai trò. Kiểm tra bốn màn ở 1440/320/375/414/768px: không tràn ngang, điều khiển cao tối thiểu 44px và sidebar ẩn trên mobile. Ảnh desktop/mobile có thể xuất bằng biến môi trường:

```powershell
$env:SIMS_FILTER_UI_ARTIFACTS = Join-Path $env:TEMP 'sims-filter-ui'
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~PrototypeFiltersBrowser'
Remove-Item Env:SIMS_FILTER_UI_ARTIFACTS
```

Ca trình duyệt dùng Chrome đã cài và host Kestrel riêng trên database `SIMS_AttendanceTests_<GUID>`; không cần chạy ứng dụng SIMS hoặc migration trên database người dùng. Tất cả ca mới thuộc `Category=SqlServer`, riêng ca trình duyệt có thêm `Category=Browser`. Khi MSBuild server không khởi động được trên máy hiện tại, thêm `--disable-build-servers -m:1` vào lệnh build/test.

## 10. Kiểm chứng giao diện mới bảy màn (2026-12-07)

Sau chỉnh bố cục theo prototype, toàn solution đạt **550/550**, demo dùng chung Razor đạt **68/68**, không fail/skip/cảnh báo compile. Kết quả mới thay mốc 549 của bản chỉ bổ sung bộ lọc; các mốc cũ giữ theo lịch sử.

- Ca `ScheduleHttp_SelectsRequestedYear_AndDisplaysOnlyOwnStoredAttendanceTime` kiểm tra chọn năm ISO, giá trị năm sai và giờ điểm danh của chính sinh viên, không lộ giờ của người khác.
- Ca Chrome bộ lọc bổ sung mở/đóng nội dung, đọc một thông báo từ thẻ mở, topbar không lặp tiêu đề, và tự đổi lịch khi chọn năm/tuần. Các ca HTTP đã có vẫn kiểm tra lưu/gửi/thu hồi/đọc tất cả, phân quyền và anti-forgery.
- Chụp lại bảy màn thật và prototype ở desktop/mobile; đo không tràn trang tại 320/375/414/768/1440px. Dữ liệu test độc lập với SIMS; không có kiểm tra điện thoại vật lý.

```powershell
dotnet test SIMS.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet test tools/AttendanceDemo.Tests/AttendanceDemo.Tests.csproj --no-restore --disable-build-servers -m:1
```

Bằng chứng cục bộ (không đưa vào Git): `.local-review/prototype-redesign-results/redesign.trx`, `.local-review/prototype-redesign-ui/` và `.local-review/role-ui-audit/artifacts-after/` (ảnh, `audit.json`, `comparison.html` có chọn màn/kích thước và chế độ trước/sau).

## 11. Hồi quy giờ ca Student (2026-12-07)

`StudentScheduleSlotLabelsIntegrationTests.cs` thêm bốn ca SQL/HTTP: sáu hàng ca theo cấu hình mới kể cả tuần trống; giờ buổi cũ khác cấu hình hiện tại; nhiều giờ trong cùng một ca; thiếu cấu hình nhưng vẫn dùng giờ buổi hoặc hiện chưa có giờ. Tất cả đã thất bại trên bản cũ và đạt sau sửa. Toàn solution Release đạt **554/554**, 0 fail/skip/cảnh báo compile.

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj -c Release --no-restore --disable-build-servers -m:1 --filter 'FullyQualifiedName~ScheduleSlotLabels'
```

TRX trước/sau và toàn solution ở `.local-review/slot-time-fix-20261207/results/`. Kiểm tra Chrome riêng trên ứng dụng đang chạy chỉ đăng nhập/GET, xác nhận ca 1 **07:30–09:30**, đủ sáu ca, thời gian trên thẻ và tuần trống, cùng năm kích thước không tràn trang và 0 lỗi JS; ảnh/JSON tại thư mục `ui/` bên cạnh. Không sửa dữ liệu SIMS trong lượt sửa giờ ca.
