# Nghiệp vụ điểm danh theo buổi học

Ngọc phụ trách module điểm danh: giảng viên chọn lớp và buổi học, đánh dấu **Có mặt / Vắng / Muộn**, lưu và mở lại để cập nhật. Tài liệu này là cơ sở triển khai phiên bản đầu và viết các ca kiểm thử tương ứng.

**Phạm vi mới 2026-12-05:** người dùng đã yêu cầu và đã có màn Student xem lịch sử điểm danh, thời khóa biểu và thông tin ca/phòng; xem [tài liệu 15](15_BAY_MAN_NGOC_THEO_PROTOTYPE.md). Các giới hạn “phiên bản đầu” bên dưới là lịch sử thiết kế, không phải trạng thái thiếu màn hiện tại.

Cập nhật 2026-12-06: đã tích hợp SQL Server theo [tài liệu 11](11_DIEM_DANH_SQL_SERVER.md); helper/hướng dẫn test chung ở [tài liệu17](17_HUONG_DAN_KIEM_THU_CHUNG.md). Lớp/buổi/ghi danh thuộc **Hiếu**; các nội dung phối hợp còn lại được để sau khi chia sẻ code theo yêu cầu người dùng.

## 1. Phạm vi phiên bản đầu

Theo mục 4 của [kế hoạch hệ thống](01_KE_HOACH_VA_CAU_TRUC.md) và [phân công cho Ngọc](02_PHAN_CONG_4_NGUOI.md), yêu cầu gốc là điểm danh theo `ClassSession`, lưu `Attendance` và kiểm tra đúng trạng thái P/A/L. Các quy tắc chi tiết bên dưới là lựa chọn thiết kế cho phiên bản đầu.

Phiên bản đầu gồm chọn lớp phụ trách, chọn buổi học, hiển thị danh sách sinh viên được ghi danh, nhập trạng thái, lưu cả danh sách và sửa kết quả đã lưu. Observer thông báo bài tập là công việc riêng; không phát thông báo bài tập từ luồng điểm danh.

Điểm danh bằng QR/GPS, sinh viên tự điểm danh, xuất báo cáo, lịch sử từng lần sửa và khóa sổ nằm ngoài phạm vi hiện tại. Student đã có lịch sử điểm danh cá nhân; prototype không yêu cầu một màn điểm danh Admin riêng.

## 2. Người dùng và quyền truy cập

| Người dùng | Quyền trong phiên bản đầu |
|---|---|
| Chưa đăng nhập | Phải đăng nhập trước khi truy cập |
| Giảng viên phụ trách lớp | Xem danh sách và lưu/sửa điểm danh của các buổi thuộc lớp đó |
| Giảng viên khác | Không được xem hoặc ghi điểm danh của lớp không phụ trách |
| Sinh viên | Không được truy cập chức năng điểm danh dành cho giảng viên hoặc tự gửi trạng thái |
| Admin | Chưa có quyền xem/ghi trong chức năng dành cho giảng viên; không mặc định được ghi đè |

Quyền được kiểm tra khi mở trang và khi lưu, kể cả khi người dùng tự sửa URL hoặc nội dung gửi lên. Mã giảng viên lấy từ tài khoản đăng nhập (`ClaimTypes.NameIdentifier`), không nhận từ form. Menu Teacher mở `/Attendance`; Student mở `/Student/Attendance` và chỉ đọc kết quả của mình.

## 3. Trạng thái điểm danh

| Mã lưu | Nhãn hiển thị | Ý nghĩa |
|---|---|---|
| `P` | Có mặt | Sinh viên tham dự buổi học |
| `A` | Vắng | Sinh viên không tham dự buổi học |
| `L` | Muộn | Sinh viên đến muộn theo xác nhận của giảng viên |

Sinh viên chưa có bản ghi được hiển thị là **Chưa điểm danh** và chưa chọn P/A/L. Đây là trạng thái hiển thị, không phải mã thứ tư lưu trong database. Không tự chuyển thành Vắng hoặc Có mặt. Giảng viên chọn Muộn thủ công; phiên bản đầu chưa tính muộn theo số phút.

## 4. Luồng thao tác

1. Giảng viên mở Điểm danh và chọn một lớp mình phụ trách. Nếu không có lớp, hiển thị “Bạn chưa được phân công lớp học.”
2. Hệ thống hiển thị các buổi thuộc lớp đã chọn, kèm ngày và giờ học nếu dữ liệu có. Nếu chưa có buổi học, hiển thị “Lớp chưa có buổi học để điểm danh.”
3. Giảng viên chọn buổi. Hệ thống tải danh sách sinh viên đủ điều kiện điểm danh và kết quả đã lưu của chính buổi đó. Mỗi dòng gồm mã sinh viên, họ tên và trạng thái; dùng `UserId` để định danh, không dùng tên hoặc mã hiển thị làm khóa.
4. Giảng viên chọn một trạng thái P/A/L cho từng sinh viên. Thay đổi trên màn hình chỉ được lưu khi bấm **Lưu điểm danh**.
5. Hệ thống kiểm tra lại toàn bộ quyền, buổi học, danh sách và trạng thái trước khi ghi. Lưu thành công cả danh sách hoặc không lưu dòng nào.
6. Thành công: hiển thị “Đã lưu điểm danh.” và tải lại dữ liệu đã lưu. Nếu lỗi kiểm tra, hiển thị lý do và giữ lựa chọn người dùng khi danh sách vẫn còn hợp lệ. Nếu danh sách đã thay đổi, yêu cầu tải lại và kiểm tra trước khi lưu tiếp.
7. Khi mở lại, giảng viên thấy đúng trạng thái đã lưu và có thể sửa rồi lưu lại. Không tạo thêm bản ghi cho cặp sinh viên và buổi học đã có.

Khi đổi lớp, phải bỏ lựa chọn buổi và danh sách của lớp trước. Khi đổi buổi, tải lại dữ liệu của buổi mới. Nếu có thay đổi chưa lưu, giao diện cần cảnh báo trước khi chuyển lớp/buổi hoặc rời trang.

## 5. Quy tắc kiểm tra và lưu dữ liệu

| Mã | Quy tắc |
|---|---|
| DD01 | Tài khoản thực hiện có vai trò `TEACHER` và đang phụ trách lớp của buổi học tại thời điểm truy cập/lưu. |
| DD02 | Lớp và buổi học phải tồn tại; buổi phải thuộc đúng lớp đã chọn. Không tin quan hệ do form gửi lên. |
| DD03 | Danh sách lấy từ ghi danh hợp lệ của lớp, mỗi sinh viên xuất hiện một lần. Khi lưu phải kiểm tra lại ghi danh và User có vai trò `STUDENT`. |
| DD04 | Mỗi sinh viên trong danh sách cần có đúng một lựa chọn thuộc tập `P`, `A`, `L`. Trống, mã lạ hoặc dòng trùng đều làm yêu cầu lưu bị từ chối. |
| DD05 | Một lần lưu gửi đầy đủ danh sách đủ điều kiện đang hiển thị. Thiếu/thừa sinh viên so với danh sách hợp lệ tại thời điểm lưu thì không ghi dữ liệu và yêu cầu tải lại. |
| DD06 | Không lưu danh sách rỗng. Hiển thị “Lớp chưa có sinh viên đủ điều kiện điểm danh.” và vô hiệu hóa nút Lưu. Server vẫn phải từ chối yêu cầu rỗng. |
| DD07 | Mỗi cặp `(ClassSessionId, StudentId)` chỉ có một bản ghi. Chưa có thì thêm; đã có thì cập nhật trạng thái. Lưu lại cùng dữ liệu không tăng số bản ghi. |
| DD08 | Kiểm tra tất cả các dòng trước khi lưu; nếu một dòng không hợp lệ hoặc ghi database thất bại, toàn bộ lần lưu không được ghi một phần. |
| DD09 | Không xóa điểm danh cũ chỉ vì sinh viên không còn nằm trong danh sách ghi danh hiện tại. Không dùng lần lưu này để xóa lịch sử. |
| DD10 | Dùng danh sách ghi danh hợp lệ tại thời điểm đọc/lưu, chưa có roster chốt theo ngày buổi học. Nếu cần roster lịch sử, thống nhất với Hiếu ở giai đoạn ghép module sau. |

Khi triển khai database, DD07 cần unique index cho cặp khóa; kiểm tra trong Service đơn thuần không ngăn được hai yêu cầu đồng thời cùng thêm bản ghi. Phiên bản đầu chưa có kiểm soát phiên bản khi sửa: hai lần sửa hợp lệ liên tiếp sẽ giữ kết quả của lần lưu thành công sau, không hợp nhất thay đổi giữa hai lần sửa.

Chưa áp dụng giới hạn theo giờ/ngày hoặc khóa buổi trong phiên bản đầu. Giảng viên phụ trách có thể sửa buổi đã lưu; quy định chỉ mở điểm danh khi buổi bắt đầu hoặc sau khi kết thúc cần được nhóm bổ sung nếu có yêu cầu.

## 6. Kết quả khi không thể xử lý

| Tình huống | Cách xử lý |
|---|---|
| Chưa chọn lớp/buổi | Yêu cầu chọn trước khi hiển thị hoặc lưu danh sách |
| Lớp/buổi không tồn tại | Báo không tìm thấy, không ghi dữ liệu |
| Sai vai trò hoặc không phụ trách lớp | Từ chối truy cập, không trả danh sách sinh viên hoặc ghi dữ liệu |
| Buổi không thuộc lớp được gửi lên | Từ chối yêu cầu, yêu cầu chọn lại buổi |
| Có dòng chưa chọn hoặc trạng thái sai | Chỉ rõ sinh viên/dòng cần sửa, không lưu dòng nào |
| Có sinh viên trùng, ngoài lớp hoặc không tồn tại | Từ chối cả lần lưu; không tự bỏ qua dòng sai |
| Ghi danh hoặc người phụ trách đổi trong lúc nhập | Kiểm tra lại; từ chối nếu không còn đủ điều kiện và yêu cầu tải lại |
| Ghi database lỗi hoặc xung đột thêm bản ghi | Không báo thành công; không lưu một phần; thông báo không thể lưu và cho phép tải lại/thử lại |

## 7. Các ca nghiệm thu khi triển khai

Các ca dưới đây là tiêu chí nghiệm thu. Các test Service/SQL/HTTP/browser đã kiểm tra các nhóm hành vi này; bằng chứng và giới hạn ở tài liệu11,15,16 và hướng dẫn17. Bảng này không thay thế kết quả runner theo từng lượt chạy.

| Mã | Thao tác hoặc điều kiện | Kết quả mong đợi |
|---|---|---|
| AC01 | Giảng viên mở lớp mình phụ trách và chọn một buổi | Danh sách đúng lớp/buổi, mỗi sinh viên một dòng |
| AC02 | Buổi chưa có điểm danh | Các dòng hiện Chưa điểm danh, không tự có P/A/L |
| AC03 | Chọn lần lượt P, A, L cho ba sinh viên rồi lưu và mở lại | Đọc lại đúng từng trạng thái |
| AC04 | Sửa A thành P rồi lưu hai lần | Trạng thái là P; cặp sinh viên/buổi vẫn chỉ có một bản ghi |
| AC05 | Một dòng trống hoặc gửi mã ngoài P/A/L | Bị từ chối, dữ liệu trước đó giữ nguyên |
| AC06 | Gửi một sinh viên ngoài lớp, không tồn tại hoặc sai vai trò | Bị từ chối toàn bộ |
| AC07 | Gửi trùng một sinh viên hoặc thiếu/thừa dòng so với danh sách hợp lệ | Bị từ chối toàn bộ |
| AC08 | Chưa đăng nhập, Student hoặc Admin gọi trực tiếp trang/lệnh lưu | Không được truy cập chức năng giảng viên |
| AC09 | Giảng viên khác sửa URL hoặc giả mã giảng viên trong form | Không xem/ghi được lớp không phụ trách |
| AC10 | Mã lớp/buổi sai hoặc buổi thuộc lớp khác | Bị từ chối, không có bản ghi mới |
| AC11 | Không có lớp, buổi hoặc sinh viên | Hiển thị trạng thái rỗng phù hợp, không cho lưu rỗng |
| AC12 | Ghi danh hoặc phân công giảng viên đổi trước khi bấm Lưu | Kiểm tra theo dữ liệu hiện tại; từ chối yêu cầu không còn hợp lệ |
| AC13 | Lỗi ghi database giữa lần lưu nhiều sinh viên | Không dòng nào trong lần lưu được ghi một phần |
| AC14 | Đổi lớp/buổi khi đang có lựa chọn chưa lưu | Có cảnh báo; sau khi chuyển không lẫn danh sách hoặc trạng thái buổi cũ |

## 8. Hợp đồng đã triển khai và phối hợp còn lại

| Người phối hợp | Nội dung cần thống nhất |
|---|---|
| Hiếu | Đã map các khóa int và quan hệ lớp/buổi/giảng viên; hiện dùng Enrollment.Status đúng `Active`. Nhập ca/giờ/phòng và thay đổi chính sách ghi danh sẽ phối hợp sau. |
| Hiếu | Hiện dùng roster Active hiện tại, giữ bản ghi attendance cũ. Roster lịch sử theo buổi là yêu cầu bổ sung nếu nhóm cần. |
| Đăng | DI/DbSet/check/index đã đăng ký; database cũ nâng cấp bằng script bổ sung giữ dữ liệu. User vẫn chưa có trường active/inactive. |

Đã có hợp đồng dữ liệu, Controller/Service/Repository EF, schema bổ sung và test thật. Bản xem thử vẫn là công cụ riêng, không thay thế dữ liệu SQL. Phối hợp với các thành viên và nghiệm thu tích hợp toàn nhóm được hoãn theo yêu cầu người dùng.
