# Demo điểm danh lưu trong bộ nhớ

Host này chạy toàn luồng **AttendanceController → AttendanceService → DemoAttendanceRepository** bằng mã nguồn dùng chung của SIMS. Có thể lưu P/A/L, tải lại trang và mở lại buổi học để xem kết quả. Dữ liệu chỉ tồn tại trong bộ nhớ của tiến trình; dừng rồi chạy lại sẽ khôi phục mẫu ban đầu.

**Hiện tại:** demo .NET10 là công cụ tùy chọn; solution chính .NET11 đã có SQL Server/DI/bảy màn và helper test chung, xem [hướng dẫn17](../../docs/17_HUONG_DAN_KIEM_THU_CHUNG.md). Demo chạy DLL qua dotnet (`UseAppHost=false`), chỉ liên kết model điểm danh Teacher, không kéo model lịch sử Student vào host RAM.

## Chạy demo

Từ thư mục gốc `D:\APDP\GIT`, với SDK .NET 10:

```powershell
dotnet run --project tools/AttendanceDemo/AttendanceDemo.csproj
```

Mở [demo điểm danh](http://127.0.0.1:5190/Attendance?classRoomId=10&classSessionId=101). Bấm `Ctrl+C` tại terminal chạy demo để dừng. Trên Windows, dừng demo trước khi build hoặc chạy test để tránh khóa file thực thi.

Host có launch profile `Development`, chỉ lắng nghe loopback `127.0.0.1`. Dùng danh tính cố định **Giảng viên demo, UserId 5**, không cần tài khoản/mật khẩu thật. Tất cả cửa sổ trình duyệt dùng chung bộ dữ liệu của tiến trình này.

Nếu cổng 5190 đang được dùng:

```powershell
dotnet run --project tools/AttendanceDemo/AttendanceDemo.csproj -- --DemoPort 5191
```

Khi không dùng launch profile, chỉ định môi trường:

```powershell
dotnet run --project tools/AttendanceDemo/AttendanceDemo.csproj --no-launch-profile -- --environment Development --DemoPort 5190
```

Production/Staging bị từ chối khi khởi động. Danh tính demo không nhận UserId/role từ form hoặc header. Host chỉ phục vụ màn hình điểm danh và static assets local; không tải thư viện giao diện từ CDN.

## Thử các tình huống

| Lựa chọn | Dữ liệu |
|---|---|
| APDP-SE08201, buổi 04/12/2026 (101) | Ba sinh viên chưa điểm danh |
| APDP-SE08201, buổi 02/12/2026 (102) | Đã có P/A/L, có thể sửa và lưu lại |
| UIUX-SE08201 (12) | Chưa có buổi học |
| SDLC-SE08201, buổi 04/12/2026 (1401) | Chưa có sinh viên đủ điều kiện |

1. Chọn lớp rồi bấm **Xem danh sách** để tải các buổi.
2. Chọn buổi và bấm **Xem danh sách** để mở phiếu.
3. Chọn P/A/L cho mọi sinh viên rồi bấm **Lưu điểm danh**.
4. Sau khi chuyển về GET, kiểm tra thông báo thành công và các trạng thái đã lưu.
5. Bấm **Tải lại dữ liệu** hoặc tải lại trang: dữ liệu đã lưu vẫn còn. Dừng/khởi động lại host để trở về mẫu ban đầu.

Không có tự động chuyển người chưa được chọn thành Có mặt/Vắng. Không thể truy cập lớp 11 của giảng viên khác qua URL. Mã sinh viên nullable không cản trở lưu bằng UserId. Giao diện luôn có thông báo **lưu tạm trong bộ nhớ, không ghi database**; thông báo lưu thành công nằm trong ngữ cảnh demo này.

## Cách tách khỏi ứng dụng chính

`AttendanceDemo.csproj` nhắm `net10.0` và liên kết trực tiếp các file Controller, Service, interface, DTO/ViewModel và Razor điểm danh của SIMS. Không tham chiếu project SIMS nhắm .NET 11, không kéo EF Core, không chạy `SIMS/Program.cs` hoặc Seeder. `NuGet.Config` của host không có package source vì host chỉ cần framework ASP.NET Core có sẵn trong SDK .NET 10.

- `DemoApplication` đăng ký DI riêng cho host demo, cùng xác thực cố định và Data Protection dùng bộ nhớ.
- `DemoAttendanceStore` là singleton giữ dữ liệu mẫu; metadata lớp/ghi danh/vai trò không có thao tác chỉnh sửa trong demo.
- `DemoAttendanceRepository` là scoped theo request, dùng vùng ghi tạm và khóa chung để các lần lưu không trộn lẫn hoặc đọc dữ liệu chưa commit.
- `DemoAttendanceTransaction` chỉ chuyển dữ liệu sang store khi commit. Dispose trước commit bỏ vùng ghi tạm và mở khóa; hủy thao tác cũng đi qua luồng giải phóng này.
- Layout demo nằm trong host; phần phiếu và JavaScript được dùng chung với ứng dụng chính.

Demo không thay cấu hình .NET11, DI, database hoặc menu của ứng dụng chính. Luồng EF/SQL Server thật đã có trong main; repository RAM không chứng minh constraint, collation hoặc khóa SQL.

## Kiểm tra

Test nằm trong `tools/AttendanceDemo.Tests`, nhắm .NET 10. Với các package test đã có trong cache trên máy, có thể chạy offline:

```powershell
dotnet restore tools/AttendanceDemo.Tests/AttendanceDemo.Tests.csproj --configfile tools/AttendanceDemo/NuGet.Config
dotnet test tools/AttendanceDemo.Tests/AttendanceDemo.Tests.csproj --no-restore
```

Máy chưa có package xUnit/Test SDK cần restore project test bằng package source NuGet được cấu hình trên máy trước; host demo không cần các package test này để chạy.

Kết quả đã xác nhận:

- Build host và Razor thành công, 0 cảnh báo/lỗi.
- **62 ca qua**: 15 ca cho host/repository bộ nhớ và 47 ca Service liên kết từ `SIMS.Tests`.
- Các ca mới kiểm tra dữ liệu qua nhiều request, khởi tạo lại store/host, rollback, đọc chờ commit, 12 lần lưu đồng thời, hủy thao tác, vòng đời giao dịch, anti-forgery, phân quyền và static assets.
- **17 kiểm tra Chrome qua**: bộ đếm, required, trạng thái đang gửi, POST/Redirect/GET, đọc lại sau reload và thông báo thành công một lần.
- Đã kiểm tra ảnh desktop, khung mobile 375 px và viewport iframe 320/375/414/768 px: không tràn ngang, ô chọn cao ít nhất 44 px. Chưa kiểm tra trên điện thoại thật.

Đây là bằng chứng của host bộ nhớ; bằng chứng unique/FK/check/transaction nằm ở test SQL của solution chính. SDK11 đã sẵn sàng, không còn bước chờ hạ/đổi target framework.
