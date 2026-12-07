# Nhật ký – NGỌC (Điểm danh + Observer + Test)

<!-- Thêm mục mới lên trên cùng. Xem mẫu trong README.md cùng thư mục. -->

## 2026-12-07 — Đóng gói và đưa bản prototype mới lên nhánh Ngọc

- Theo yêu cầu người dùng, đóng gói trên `feat/ngoc-attendance`, tách commit sửa giờ ca, UI/bộ lọc và tài liệu. Thân commit/PR giải thích thay đổi, ảnh hưởng file chung và kiểm chứng; không đưa dữ liệu LocalDB hoặc file cá nhân vào Git.
- Fetch xác nhận origin/main vẫn `8db8eae`, các thay đổi khớp bản đã kiểm tra **554/554**. PR đợt cũ #2/#3 đã merge; gói này chỉ gồm thay đổi mới so với main.
- Chỉ push nhánh Ngọc và tạo PR để Hiếu review/Đăng nghiệm thu; không approve, merge hoặc bật auto-merge. Quy trình hiện tại ở tài liệu18; các ghi chú “chưa commit/push” bên dưới là mốc lịch sử trước lần đóng gói này.

## 2026-12-07 — Sửa lệch giờ ca trước khi đóng gói

- Bỏ giờ ca cố định từ prototype; thêm DTO/Repository đọc `slots`, Service đưa cấu hình vào lịch Student. Dùng giờ của buổi trong tuần hoặc cấu hình khi hàng trống, giữ sáu hàng ca và hiển thị giờ riêng trên thẻ.
- Giữ giờ buổi cũ khi cấu hình thay đổi; nhiều khung giờ thì ghi “Giờ theo từng buổi”, thiếu dữ liệu ghi rõ thay vì gán giờ mẫu. Không đổi lịch/seed/schema/Program hoặc dữ liệu đã ghép.
- Bốn ca SQL/HTTP tái hiện lỗi trên bản cũ và đạt sau sửa; toàn solution Release **554/554 đạt**, 0 fail/skip/cảnh báo compile. Chrome thực tế xác nhận đủ sáu ca và tuần trống, 320/375/414/768/1440px không tràn trang, 0 lỗi JS; đã xem ảnh desktop/mobile.
- Đã chạy lại UI mặc định ở localhost:5053; ca 1 đúng 07:30–09:30. Cập nhật tài liệu15/17, bằng chứng `.local-review/slot-time-fix-20261207/`. Đã đọc quy ước03/04 trước đóng gói; chưa commit/push.

## 2026-12-07 — Ghép dữ liệu cũ và seed mới trong SIMS

- Điều chỉnh theo yêu cầu người dùng: bản chuyển sang seed mới trước đó chưa ghép dữ liệu cũ. Đối chiếu mã tài khoản/lớp/buổi và quan hệ, không có xung đột định danh. Ghép vào SIMS 5 thông báo/16 người nhận, metadata tài khoản gốc và một kết quả điểm danh đã chỉnh; giữ phòng/ca/giờ mới thay vì ghi đè bằng null cũ.
- Dùng baseline từ backup seed để nhận diện chỉnh sửa mới; có transaction, khóa, rollback và xác minh toàn bộ khóa/giá trị cũ không-null. Hash SHA256 theo bảng xác nhận dữ liệu mới ngoài phạm vi ghép không bị thay đổi. Thử ghép trên bản sao, thử chạy lại không tạo trùng và từ chối xung đột trước khi áp dụng thật.
- CHECKDB/CHECKCONSTRAINTS đạt; 0 FK/check không trusted hoặc bị tắt. Chạy lại UI mặc định, kiểm tra bảy màn qua ba role HTTP 200; An thấy lại 3 thông báo, Nga thấy kết quả L đã lưu trước đây. Không thay source ứng dụng hoặc schema; không chạy lại 550 test source của lượt trước.
- Sao lưu trước/sau COPY_ONLY/CHECKSUM và VERIFYONLY đạt; giữ database lưu trữ cũ. Chỉ dọn đúng hai DB thử, có kiểm tra đường dẫn trong workspace và không cưỡng bức ngắt kết nối. Script/log/backup tại `.local-review/data-merge-20261207/`. Cập nhật tài liệu15; chưa commit/push.

## 2026-12-07 — Chuyển SIMS sang dữ liệu seed mới trên main

- Theo yêu cầu lấy dữ liệu mới, fetch xác nhận origin/main vẫn `8db8eae`. Dùng DbSeeder/HieuSeeder hiện có: 15 tài khoản, 16 lớp, 30 buổi, 15 phòng, 6 ca, 15 học liệu, 15 câu hỏi; không có dump SQL thành viên hoặc thông báo mẫu mới.
- Sao lưu COPY_ONLY/CHECKSUM cả SIMS cũ và database seed mới, RESTORE VERIFYONLY đạt. Giữ database cũ thành `SIMS_Legacy_20261207_141908`, chuyển database seed mới thành `SIMS` mặc định; không xóa database hoặc ghép dữ liệu cũ vào bộ seed mới. Xác nhận bản lưu trữ còn 15 attendance/5 announcements/16 recipients.
- Dừng đúng tiến trình preview đã tạo trong phiên, khởi động lại ứng dụng với cấu hình connection mặc định: migration báo đã cập nhật đủ, không còn lỗi bảng trùng. Đăng nhập thật và kiểm tra bảy màn qua ba role đạt 7/7 HTTP 200, tải UI mới; đã mở trình duyệt lại. Không thay appsettings, Program hay code nghiệp vụ cho việc chuyển dữ liệu.
- Backup/log/HTTP và kế hoạch tại `.local-review/data-main-20261207/`, cập nhật tài liệu15. Không chạy lại toàn bộ 550 test vì lượt này chuyển database, không sửa source ứng dụng; kết quả 550 ở mục trước giữ theo lịch sử. Chưa commit/push.

## 2026-12-07 — Đồng bộ giao diện bảy màn với prototype mới

- Gộp breadcrumb/tiêu đề/action vào topbar, chỉnh khoảng cách/cỡ chữ/thẻ/nút qua ba role. Chỉ bật layout mới cho bảy màn của Ngọc; phiếu điểm danh gọn hơn, vẫn giữ các thao tác lưu/tải lại và cảnh báo chưa lưu.
- Form Admin theo Tiêu đề → Phạm vi → Nội dung, thông báo Teacher/Admin và hộp thư Student dùng thẻ gọn mở nội dung theo nhu cầu. Giữ thao tác đọc một/tất cả, thu hồi, tổng số/chưa đọc và ngữ cảnh bộ lọc.
- Lịch sử Student có icon thống kê/pill theo tuần; lịch thêm chọn năm ISO/tuần tự điều hướng và giờ điểm danh P/L của chính sinh viên từ DB. Đồng hồ/dải ca hiện tại dùng thời gian thật; không tạo giờ mẫu hay thêm khóa lưu.
- Kiểm chứng **550/550 solution** và **68/68 demo** đạt, 0 fail/skip/cảnh báo compile. Chrome kiểm tra mở thẻ/đọc, chọn năm/tuần và responsive; chụp bảy màn với prototype ở desktop/mobile. Bằng chứng `.local-review/prototype-redesign-results/`, `.local-review/prototype-redesign-ui/`, `.local-review/role-ui-audit/artifacts-after/comparison.html`.
- Cập nhật tài liệu15/17. Host/DB kiểm thử riêng; không khởi động SIMS chính, không chạy migration/schema mới, chưa commit/push. DashboardController và PROJECT_CONTEXT cũ giữ nguyên.

## 2026-12-07 — Hoàn thiện bộ lọc theo prototype mới

- Bổ sung tìm kiếm/lọc trạng thái điểm danh Teacher, tìm thông báo đã gửi Teacher/Admin kèm phạm vi, tìm tiêu đề và lọc Đã đọc trong hộp thư Student; đủ nút Đặt lại và trạng thái không có kết quả.
- GET giữ bộ lọc trên URL, Back/reload/phân trang và sau POST; thông báo lọc trước khi phân trang, chỉ lấy dữ liệu sở hữu/chưa thu hồi. Số thứ tự buổi và tổng số/chưa đọc của toàn hộp thư giữ đúng ý nghĩa. Không sửa Program, DbContext hoặc schema.
- Kiểm chứng **549/549 test đạt**, 0 fail/skip/cảnh báo; thêm 6 ca SQL/HTTP và 1 ca Chrome qua ba vai trò, bốn màn và 1440/320/375/414/768px. Có TRX và tám ảnh ở `.local-review/prototype-filters-results/` và `.local-review/prototype-filters-ui/`; đã xem ảnh desktop/mobile.
- Chỉ ghi dữ liệu trong database test GUID riêng, không chạy migration/khởi động SIMS chính. Cập nhật tài liệu15/17; chưa commit/push. Báo cáo P6/M4/D2 và ghép nguồn bài tập vẫn là công việc riêng.

Các mục theo ngày lưu lịch sử thực hiện; ghi chú “chưa có/chưa làm” ở mục cũ không phải trạng thái hiện tại. Xem mục mới nhất và docs/README.md để xác định việc còn lại.

## 2026-12-06 — Đóng gói toàn bộ đợt2–7 theo yêu cầu người dùng

- Tạo nhánh Ngọc tiếp nối test-foundation; gom phần còn lại thành ba commit chức năng/test, dữ liệu tháng12/2026 và tài liệu/công cụ. Giữ PR đợt1 riêng, không merge vào main hoặc bật auto-merge.
- Kiểm tra trước push phát hiện SQL có thể bọc deadlock qua InvalidOperationException/DbUpdateException; mở đúng chuỗi lỗi lưu trữ, giữ nguyên lỗi lập trình/cancellation và chính sách transaction. Thêm3ca SQL hồi quy, không đổi logic nghiệp vụ điểm danh.
- Kiểm chứng:321/321 cho code đợt2–6,325/325 cho bản có dữ liệu mẫu;0fail/skip/cảnh báo, có TRX/coverage/snapshot. Demo RAM30/30 và68/68 kiểm tra riêng. Không cập nhật database SIMS hoặc đưa backup/profile/kết quả test vào Git.
- Browser68/68 đạt với snapshot MVC mới và đọc/login main; không submit form snapshot vào SIMS. Các trạng thái cũ ở những mục nhật ký trước giữ theo lịch sử.
- Ghép nguồn bài tập của Thắng, nhập ca/phòng của Hiếu, nghiệm thu toàn nhóm và báo cáo P6/M4/D2 vẫn để sau. Nhóm review/nghiệm thu/merge theo quy tắc, agent chỉ push nhánh riêng.

## 2026-12-06 Pull origin/main, giữ phần Ngọc chưa commit

- Theo yêu cầu người dùng, fetch/pull `origin/main` bằng fast-forward trên nhánh `feat/ngoc-attendance`: bd66984→e8a9f23, thêm commit Auth/OTP/Firebase/Profile của nhóm. Không push hoặc tạo commit tính năng Ngọc.
- Trước pull lưu patch index/working tree, danh sách219 file staged và ghi nhớ cục bộ tại `%TEMP%/sims-before-pull-09d73964f76a4491bcf05994389ed6f7`; stash b77070f7becd315a45b156bec8816fffebc8b415 vẫn giữ dự phòng. Khôi phục/ghép3file xung đột Program/UserServiceTests/appsettings, giữ Auth mới và Attendance/Notifications/worker, giữ13ca UserService và helper RAM. Dashboard vẫn ngoài staging như trước.
- Host HTTP cần thêm các interface Auth mới và form cần Login.Email/Login.Password; bổ sung helper đăng nhập test, chặn email/Firebase, cập nhật5file test và script hỗ trợ. Không đổi nghiệp vụ Auth nguồn để giữ test cũ.
- Build Release0 lỗi/cảnh báo; full **322/322 test đạt**,0fail/skip, TRX trong backup/test-results. PowerShell scripts parse đạt, không chạy browser hoặc main/Seeder mới. Không tác động database SIMS. Phối hợp module Hiếu/Thắng và việc chia commit/PR theo chức năng vẫn để bước sau.

## 2026-12-06 Hoàn thiện helper/hướng dẫn test và chuẩn bị commit, không push

- Theo yêu cầu mới: chỉ hoàn thiện công việc1, dọn trạng thái tài liệu cũ và chuẩn bị commit. Hoãn phối hợp Hiếu/Thắng, không nghiệm thu tích hợp toàn nhóm và không viết thay báo cáo P6/M4/D2.
- Thêm `Helpers/InMemoryTestDatabase`: tên GUID/root riêng từng kịch bản, nhiều context cùng kịch bản chia sẻ dữ liệu đã lưu nhưng tracking riêng, dispose chỉ dọn RAM. Chuyển năm test UserService sang helper, thêm hai test độc lập/chia sẻ dữ liệu. Có hướng dẫn17 và SIMS.Tests/README về filter/provider/fixture SQL/viết test/TRX/coverage.
- Dọn hướng dẫn01/02/05–15 và README: SDK11/DI/Repository SQL/bảy màn/ca nullable/Observer-worker đã có; sửa chủ module trong sơ đồ, bỏ hướng dẫn xóa SIMS khi thiếu cột. Các giới hạn thật và nhật ký/bằng chứng cũ vẫn được ghi rõ theo mốc lịch sử.
- Rà soát phát hiện wildcard demo kéo subscriber SQL và model Student vào project thiếu dependency; loại các file đó khỏi demo RAM, dùng DLL qua dotnet để không cần native apphost. ObserverDemo build đạt; Observer.Tests30/30 và AttendanceDemo.Tests68/68 đạt, không cộng vào tổng solution.
- Full Release **308/308 đạt**,0 fail/skip/cảnh báo; có TRX và coverage ở `%TEMP%/sims-test-guide-9c4501f368ea472c889238e1a00ddfd3`. Database SIMS có cùng hash/số bản ghi của cả15 bảng và cùng định danh trước/sau. Không ghi/xóa database thật, không chạy lại browser vì không đổi UI.
- Chuẩn bị danh sách file/message trong `.local-review/`, hướng dẫn18 giải thích thay đổi các file chung. Loại DashboardController có dòng trắng ngoài phạm vi và PROJECT_CONTEXT ghi nhớ cục bộ khỏi staging; không tự tạo commit hoặc push. Chuẩn hóa whitespace chỉ các file C# thuộc gói Ngọc.

## 2026-12-06 Chạy lại project, kiểm thử và chuyển dữ liệu mẫu sang tháng 12/2026

- Người dùng yêu cầu chạy/test lại trước bước tiếp theo và chuyển thời gian năm 2025 vào tháng 12/2026. Đã hỏi lựa chọn rồi nêu giả định dồn toàn bộ mẫu vào tháng 12; không nhận được phản hồi khác trước khi làm. Dừng đúng process 13548, backup COPY_ONLY/CHECKSUM và VERIFYONLY hợp lệ trước UPDATE. Không xóa/tạo lại DB.
- Script bảo trì `MoveSeedDatesToDecember2026.sql` nhận diện 15 bộ CLS01..15, kiểm tra ngày/học kỳ cũ hoặc mới, từ chối mẫu mơ hồ/đã sửa hoặc assignment có lịch sử thông báo. Ghi danh 01–15, buổi 02–16, hạn 16–30, nộp 17–31/12/2026; semester đổi 2025→2026 giữ hậu tố. Seeder mới cùng lịch, không seed lại database có users. Không gán ca/phòng hoặc sửa nội dung khác.
- Main cập nhật 15 dòng/bảng trong 5 bảng. DBId/createDate và số bản ghi 15 bảng giữ nguyên; 10 bảng khác có SHA giữ nguyên, các trường ngoài ngày/học kỳ của 5 bảng cũng giữ nguyên. Bảo toàn 15 attendance/5 announcements/16 recipients. Bằng chứng và backup: `%TEMP%/sims-december-2026-fd4ca430ada341d7991e69b5f6ff2ee4`.
- Thêm 4 SQL test: seed tháng 12 đúng thứ tự và không ghi đè DB cũ; migration idempotent, giữ ID/status/note/score; ngày bị sửa hoặc bổ sung buổi mơ hồ bị từ chối nguyên tử. Full **306/306 đạt**, 0 fail/skip/cảnh báo. **68 Chrome đạt** (48 bảy màn +20 lọc/ngày/tuần), ảnh cuối `%TEMP%/sims-attendance-filter-ui-fea4b533ffcd4b299fe440359bf69433`. Không cộng các lượt chạy lại cùng 20 ca.
- Project đã chạy lại bản Debug mới http://localhost:5053, session 76794. Test DB còn 0. Chưa commit/push, chưa làm bước 2 hướng dẫn test chung. Cập nhật docs15/README/PROJECT_CONTEXT; báo cáo QA16 giữ mốc lịch sử.

## 2026-12-06 Hoàn thiện kiến trúc nhắc hạn và Observer SQL

- Theo mục 1 người dùng đồng ý: chuyển quy tắc 24h/2h, nguồn/roster, đổi hạn, trạng thái và batch từ DeadlineReminderRepository sang DeadlineReminderService. Repository chỉ query/stage dữ liệu và khóa SQL; DeadlineReminderTransaction lưu/commit cả lịch/thông báo, rollback lỗi/hủy và dọn riêng tracking liên quan.
- Thêm DeadlineReminderObserver vào DI cạnh StudentNotifier. Subscriber dùng scope mới đối chiếu nguồn SQL sau publish; worker tiếp tục gọi cùng Service để gửi đúng giờ và phục hồi. Scheduler bộ nhớ chỉ còn cho demo/test, không đăng ký trong main. Không đổi hợp đồng helper cho Thắng hoặc schema/UI.
- Thêm 21 unit test Service và 3 SQL integration test hai subscriber, gồm lỗi độc lập và worker phục hồi sau rollback. Full solution Release **302/302 đạt**, 0 fail/skip, compile 0 lỗi/cảnh báo; TRX `%TEMP%/sims-deadline-architecture-20261206/deadline-architecture.trx`. 63 Chrome là kết quả lượt QA trước, không chạy lại UI.
- Chạy Release vì app Debug đang giữ apphost; không dừng app của người dùng hoặc chạy lại main/Seeder. Test SQL chỉ dùng database GUID riêng, không chạy script SQL hay ghi dữ liệu vào SIMS. Cập nhật tài liệu 10/13/14/15/README. Chưa commit/push; bước tiếp theo là hướng dẫn/khung test chung rồi báo cáo P6/M4/D2 và ghép UI bài tập Thắng.

## 2026-12-05 QA các luồng SQL Server theo yêu cầu giữ database SIMS

- Bổ sung 12 ca SQL/HTTP xuyên suốt Teacher lưu/sửa/clear note → Student history/schedule, sáu ca học/biên tuần, dữ liệu sai/CSRF/quyền và stale role. Chạy full **278/278 đạt** (156 SQL,122 không phụ thuộc SQL), **63 Chrome đạt**; có TRX và báo cáo16.
- Chỉ ghi/xóa dữ liệu trong database test GUID, có guard; SIMS không bị xóa/tạo lại (DBId/create_date giữ nguyên). Fingerprint 12 bảng giữ nguyên; điểm danh và thông báo thay đổi trong khoảng test (thêm thông báo “học bù” CLS07), đã hỏi user về thao tác đồng thời, chưa xác nhận nguyên nhân. Không tự rollback dữ liệu của user.
- App vẫn localhost:5053, database test được dọn riêng. Không sửa business code/schema SIMS, chưa commit/push; việc ghép UI bài tập Thắng vẫn chờ module nguồn.

## 2026-12-05 Sửa dropdown lọc lớp của Student

- Lỗi người dùng báo: chọn lớp nhưng chưa gửi GET nên bảng/thống kê vẫn tất cả lớp. Backend classId đã lọc đúng. Thêm script tự submit khi đổi lớp, giữ từ khóa, reset form khi phục hồi từ bfcache; đặt action GET rõ ràng, giữ nút tìm kiếm và đặt lại.
- Kiểm tra: thêm ca HTTP sinh viên có hai lớp/P và A; 34/34 test nhóm màn đạt, 15 kiểm tra Chrome thực tế CLS01/CLS13 và mobile375 đạt. Có Back/All/search kết hợp/empty/reset. Không sửa database; ứng dụng đã chạy lại, chưa commit/push.

## 2026-12-05 Hoàn thiện bảy màn theo prototype

- Yêu cầu người dùng: làm đủ bảy màn, gồm Student history/schedule, Teacher điểm danh list/detail/compose, Admin compose và Student inbox chung. Giữ prototype gốc và chức năng các module khác.
- Làm: StudentLearning Controller/Service/Repository + Razor/CSS; ClassSession nullable ca/giờ/phòng; cập nhật Teacher metadata; Announcements Teacher/Admin, parent/recipient SQL, snapshot đối tượng Student, idempotent RequestId, transaction gửi trọn vẹn và xóa mềm riêng Admin/owner. Inbox ghép tự động/thủ công, preserve ReadAt và mark all atomic; menu role nối màn thật.
- Kiểm tra: 265/265 test đạt (33 SQL/HTTP mới), 48 kiểm tra Chrome qua; gồm role/riêng tư, tuần/UTC+7, scope/quyền, gửi đồng thời/rollback, read/delete/CSRF/encode, nâng cấp schema và responsive bảy màn. Bản cuối sửa nhãn hôm nay/sắp diễn ra/menu Admin đã chạy lại HTTP toàn luồng và Chrome; nhãn dài trong thẻ lịch đã chỉnh xuống dòng.
- Dữ liệu/bàn giao: đã chạy UpgradeNgocPrototypeScreens.sql giữ nguyên 15 bản/bảng cũ và checksum; không seed thông báo hoặc ca/phòng giả. Main http://localhost:5053; lịch seed năm2025 cần chọn tuần có dữ liệu. Tài liệu15 hướng dẫn tự test. Chưa commit/push; vẫn chờ ghép module bài tập/nhập ca thực tế, phần test/report và các việc kiến trúc đã ghi nhận.

## 2026-12-05 Nhắc hạn trước 24 giờ và 2 giờ

- Yêu cầu: người dùng chốt hai mốc 24 giờ/2 giờ. Đã thêm bảng lịch SQL, loại/nhãn thông báo riêng, Repository/Service và hosted worker kiểm tra mỗi 30 giây; lấy nguồn từ sự kiện helper tài liệu 13.
- Cách làm: mỗi mốc/hạn có ReminderId bền vững; giao dịch Serializable + khóa SQL theo database, thêm toàn bộ thông báo và đánh dấu Sent cùng commit. Lỗi/hủy rollback cả chu kỳ, retry scope mới, không trùng/không reset đã đọc. Đổi hạn hủy lịch Pending cũ, gửi theo hạn/Title/Student Active hiện tại. Bỏ mốc quá thời điểm tạo nguồn, bỏ 24h nếu đã vào cửa sổ 2h, không gửi quá hạn hoặc cho nguồn đã đổi lớp/mất.
- Kiểm tra: **232/232 test đạt**, không skip; 29 mới gồm 28 SQL và 1 worker, có HTTP cookie thật cho hai nhãn/đã đọc, lỗi/hủy giữa Save, đồng thời và script nâng cấp giữ dữ liệu. Build/test compile 0 lỗi/cảnh báo.
- Database: áp dụng CreateAssignmentDeadlineReminders.sql, giữ nguyên bản ghi nghiệp vụ; không seed lịch/thông báo giả. Tài liệu 14 mô tả quy tắc và giới hạn. Worker chỉ hoạt động khi web app chạy, không phát lại thông báo tạo bài tập mới.
- Còn lại: Thắng ghép helper sau commit/dispose và nghiệm thu UI; chưa bù khoảng trống commit→helper/outbox nguyên tử, chưa lọc người đã nộp/email/push; tiếp theo hướng dẫn test/coverage, báo cáo và bàn giao. Chưa commit/push.

## 2026-12-05 Chuẩn bị tích hợp sau khi lưu bài tập

- Làm gì: thêm IAssignmentNotificationService/Repository, hàm PublishCreatedAsync nhận actor/assignment ID, đọc dữ liệu SQL và gọi Publisher sau khi chốt sự kiện. Thêm hai bảng assignment_notification_events/recipients, unique AssignmentId và snapshot roster/nội dung/EventId, PublishedAt hoàn tất.
- Làm như thế nào: chỉ Teacher hiện tại phụ trách lớp; từ chối pending changes, transaction EF/ambient chưa kết thúc. Giao dịch RepeatableRead lưu event+người nhận cùng nhau, dispose trước Publisher. Retry giữ EventId/payload/roster, không reset thông báo đã đọc hoặc gửi cho người ghi danh muộn; Title≤500, diễn giải datetime2 theo cấu hình UTC+7 và lưu UTC. Không đổi lớp snapshot, không bắt đầu publish khi đã quá hạn.
- Kiểm tra: build 0 lỗi/cảnh báo, **203/203 test qua**, gồm 30 ca tích hợp mới với SQL riêng; có gọi đồng thời, lỗi một phần/hủy và retry, rollback event+recipients, schema chạy lại, quyền/thời gian và helper→hộp thư HTTP cookie thật→đã đọc→retry. Không cộng demo dùng chung.
- Database/app: đã thêm hai bảng mới, không gọi helper trên bài tập seed hoặc tạo thông báo giả trong SIMS. App đã khởi động lại với DI/config tại http://localhost:5053. Có tài liệu 13 hướng dẫn Thắng ghép sau commit/dispose.
- Còn lại: chưa có module tạo bài tập để tự gọi từ UI; chưa có cơ chế bù nếu dừng giữa commit bài tập và lần gọi helper đầu, chưa retry nền/outbox chung/lịch nhắc bền vững. Chưa commit/push.

## 2026-12-05 Thông báo SQL và hộp thư Student (bước 1–2)

- Làm gì: thêm StudentNotification, Repository, Service hộp thư, SqlAssignmentNotificationSink; DI sink/StudentNotifier/Publisher; bảng student_notifications có unique EventId/Kind/StudentId, check Kind, FK và index hộp thư. Thêm Controller/View/CSS/JS và menu Thông báo riêng cho Student.
- Luồng: sink kiểm tra sự kiện/nội dung/bài tập–lớp/Student/Active; SQL chống trùng kể cả gửi đồng thời, replay giữ CreatedAt/ReadAt, nội dung khác cùng khóa bị từ chối. Hộp thư chỉ lấy ID từ cookie, đọc lại role, lọc All/Unread, phân trang 20, POST anti-forgery mark một/tất cả và không đổi ReadAt cũ. Title được encode.
- Database: đã chạy CreateStudentNotifications.sql giữ 15 User/15 Attendance/checksum 45; bảng thông báo thật để trống vì chưa nối luồng tạo bài tập. Không seed thông báo giả, không chạy nhắc hạn nền.
- Kiểm tra: build 0 cảnh báo/lỗi, **173/173 test solution qua**, gồm 29 ca mới (18 SQL và 11 HTTP cookie thật), không skip. Chrome **16 kiểm tra qua**: host chính empty/filter/menu, snapshot MVC từ SQL test cho card read/unread/encode/loading và 320/375/414/768px; đã xem ảnh desktop/mobile, chưa điện thoại vật lý. Database test riêng tự dọn.
- Bàn giao: tài liệu 12 và context cập nhật. App http://localhost:5053/Notifications, tài khoản seed an@sims.edu / 123456. Bước 3 nối Thắng và bước 4 lịch nhắc bền vững/chạy nền còn lại. Chưa commit/push.

## 2026-12-05 Giao diện điểm danh theo prototype

- Làm gì: tạo trang thẻ buổi có lọc lớp và phiếu riêng; đổi select thành radio dạng pill P/L/A, thêm Tất cả Có mặt, giữ Note, bộ đếm và cảnh báo rời phiếu khi chưa lưu.
- Làm như thế nào: giữ route cũ, Service/giao dịch SQL; mở rộng DTO/ViewModel buổi với số P/A/L từ đúng buổi. Danh sách kiểm tra quyền từng lớp, không nạp tên sinh viên. Preview/demo dùng chung Razor/CSS/JS. Không sửa prototype, schema hoặc thêm ca/phòng/LIVE chưa có dữ liệu.
- Kiểm tra: **144/144 test solution qua**, gồm 23 test SQL Server; **68/68 demo qua** (có ca dùng chung, không cộng). Smoke HTTP 21 kiểm tra qua; SQL thật vẫn 15 bản, checksum các trường cũ 45 và Note null sau khôi phục.
- Chrome: **20 kiểm tra qua**: đăng nhập, thẻ/phiếu, phím mũi tên, hàng loạt, bộ đếm, giữ Note, hủy điều hướng, một trạng thái/người, POST Preview/quay lại danh sách. Đã sửa Note hẹp ở 768px; hai màn không tràn ngang tại 320/375/414/768px, nút trạng thái ít nhất 44px. Đã xem ảnh desktop/mobile trong Temp do script `tools/Test-AttendanceBrowser.ps1` xuất; chưa thử điện thoại vật lý.
- Bàn giao: cập nhật context/hợp đồng/tài liệu 11. App chạy http://localhost:5053/Attendance. Chưa mở rộng Student/Admin hoặc Observer. Chưa commit/push.

## 2026-12-05 Bổ sung ghi chú điểm danh

- Làm gì: thêm `Attendance.Note` nullable, cột SQL `nvarchar(500) NULL`, DTO/ViewModel/request và textarea từng sinh viên. Cập nhật Controller/Service/Repository, Preview, demo bộ nhớ và cảnh báo thay đổi chưa lưu.
- Làm như thế nào: Note không bắt buộc, form/Service chặn trên 500 ký tự, rỗng/trắng thành null, trim đầu/cuối; cùng giao dịch với trạng thái. Razor encode văn bản khi hiển thị. Script `AddAttendanceNote.sql` thêm cột không tạo lại bảng, chạy lại giữ dữ liệu và dừng nếu cột đã có nhưng khác schema.
- Database thật: đã thêm cột vào SIMS, giữ nguyên 15 bản điểm danh và checksum các trường cũ. HTTP smoke đã đổi rồi khôi phục Note/trạng thái gốc; sau kiểm tra không còn Note khác null hoặc database test.
- Kiểm tra: **142/142 test solution .NET 11 qua**, gồm 22 test SQL Server; 21 kiểm tra HTTP app chính qua. **68/68 test demo .NET 10 qua** bằng SDK 10.0.401 đã cài, dùng cấu hình SDK tạm ngoài repo; không cộng các bộ vì dùng chung Service tests. Có tiếng Việt/xuống dòng, giới hạn 500/501, sửa/xóa, rollback, encode và lỗi đúng dòng sau sắp xếp lại.
- Giới hạn: đã kiểm tra Razor/HTTP, chưa kiểm tra lại trình duyệt/điện thoại trong lượt này. Chưa đổi giao diện chọn P/A/L, thêm ca/phòng/LIVE hoặc mở rộng Observer. Chưa commit/push.

## 2026-12-05 Tích hợp điểm danh SQL Server

- Làm gì: kiểm chứng SDK 11.0.100; thêm AttendanceRepository/AttendanceTransaction bằng EF Core, đăng ký DI và chuyển menu Teacher sang luồng lưu thật. Bổ sung unique index buổi/sinh viên, check P/A/L và script nâng cấp schema cũ giữ dữ liệu.
- Làm như thế nào: ánh xạ Entity mới từ main; chỉ nhận Enrollment.Status đúng `Active` và role Student hiện tại; giao dịch Serializable bao trùm đọc lại quyền/ghi danh đến commit, rollback khi lỗi/hủy; giữ bản ghi người đã rút lớp, log/ánh xạ lỗi database.
- Kiểm tra: build solution .NET 11 thành công 0 lỗi/cảnh báo; **131/131 test qua** gồm 19 test SQL Server mới trên database riêng tự dọn. Có insert/update, rollback/FK/unique/check, quyền, roster đổi, lưu đồng thời, hủy và nâng cấp schema idempotent/từ chối dữ liệu trùng.
- Ứng dụng chính: chạy http://localhost:5053, tạo database SIMS và seed 15 bản/bảng cho 9 bảng. Smoke HTTP 15 kiểm tra qua với đăng nhập/cookie/anti-forgery thật; thay đổi dùng thử đã khôi phục, SQL vẫn 15 bản/bảng và constraint đang bật/trusted. Chưa kiểm tra trình duyệt lại trong lượt này.
- Tài liệu: cập nhật hợp đồng dữ liệu/context và thêm tài liệu 11, script smoke có thể chạy lại. `Active` theo Entity/Seeder, chưa trao đổi thay người dùng với Hiếu. Observer chưa tích hợp bài tập; chưa có báo cáo/coverage chung hoàn chỉnh. Chưa commit/push.

## 2026-12-04 Observer thông báo bài tập

- Làm gì: tạo `Patterns/Observer` gồm sự kiện, Publisher, StudentNotifier, DeadlineReminderScheduler và sink thông báo bộ nhớ; thêm demo terminal và tài liệu 10.
- Làm như thế nào: phát theo snapshot subscriber, gom lỗi và tiếp tục các bên còn lại, chống trùng theo EventId/loại/người nhận; nhắc trước 24 giờ (cấu hình được), dispatch thủ công theo TimeProvider, không gọi sink khi đã tới/quá hạn.
- Kiểm tra: 30 test liên kết mã gốc qua trên .NET 10, cảnh báo coi là lỗi; có fan-out, retry/lỗi/hủy, thời điểm/offset và dispatch đồng thời. Sink chỉ ghi nhận trong bộ nhớ, không gửi email/push/tin nhắn.
- Vướng / còn lại: cần Hiếu/Thắng chốt event/người nhận, nơi gọi sau commit và chính sách nhắc hạn; chưa sửa module người khác, DI, lịch nền hoặc database. Chưa commit/push.

## 2026-12-04 Host demo bộ nhớ

- Làm gì: tạo `tools/AttendanceDemo` và `tools/AttendanceDemo.Tests` dùng .NET 10; nối Controller → Service → Repository bộ nhớ, dùng Razor/JS chung và layout có thông báo lưu tạm.
- Làm như thế nào: store singleton giữ mẫu qua request, Repository scoped dùng vùng ghi tạm và SemaphoreSlim để commit/rollback nhất quán; host chỉ chạy Development/loopback, dùng giảng viên demo cố định. Không tham chiếu/chạy Program hoặc Seeder của SIMS.
- Kiểm tra: build 0 cảnh báo/lỗi; 62 test qua (15 demo + 47 Service), 17 kiểm tra Chrome qua; đã xem ảnh desktop/mobile và đo viewport 320/375/414/768 px. Lưu rồi reload giữ dữ liệu, host/store mới khôi phục mẫu.
- Vướng / còn lại: database thật/Entity/SDK của solution vẫn cần phối hợp nhóm; demo chỉ giữ dữ liệu khi tiến trình chạy. Chưa sửa database hoặc cấu hình ứng dụng chính, chưa commit/push.

## 2026-12-04 Controller dùng Service

- Làm gì: thêm `AttendanceController` GET/POST gọi `IAttendanceService`, View `Attendance/Index` và partial `_Sheet` dùng chung với bản xem thử; thêm tài liệu 09.
- Làm như thế nào: lấy UserId từ claim, kiểm tra ModelState, ánh xạ form/DTO và lỗi dòng; đọc lại danh tính từ Service khi hiển thị lỗi, bỏ attempted values khi danh sách đổi; lưu thành công dùng POST → Redirect → GET và TempData một lần.
- Kiểm tra: 21 ca HTTP trên Kestrel/repository giả qua; chạy chung 47 test Service và 9 test xem thử đạt 77/77 trên project .NET 10 tạm, biên dịch cả Razor với cảnh báo coi là lỗi.
- Vướng / còn lại: chưa đăng ký DI/menu lưu thật vào ứng dụng chính vì chưa có Repository EF; cần demo host riêng hoặc tích hợp Entity/schema/SDK với nhóm. Chưa sửa database, chưa commit/push.

## 2026-12-04 Service điểm danh

- Làm gì: tạo `IAttendanceService`, `IAttendanceRepository`, `IAttendanceTransaction`, DTO và `AttendanceService`; thêm tài liệu 08 và cập nhật hợp đồng dữ liệu.
- Làm như thế nào: kiểm tra role/phụ trách lớp/ghi danh hiện tại, P/A/L, dòng trùng và toàn bộ tập sinh viên trong phạm vi giao dịch; chỉ commit sau khi ghi xong, giữ lịch sử và truyền hủy thao tác ra ngoài.
- Kiểm tra: 47 unit test Service với repository/giao dịch giả qua trong project .NET 10 tạm; mã Service/DTO/interface biên dịch với cảnh báo được coi là lỗi. Test lỗi giữa lần ghi/commit kiểm tra rollback của bản giả, chưa chứng minh transaction database thật.
- Vướng / còn lại: cần Entity/trạng thái ghi danh từ Thắng, schema/SDK với Đăng, rồi Repository EF/integration test và Controller lưu thật. Bản xem thử vẫn chưa lưu database; chưa sửa `Program.cs`/DbContext/Seeder, chưa commit/push.

## 2026-12-04

- Làm gì: xác định nghiệp vụ/hợp đồng dữ liệu (tài liệu 05/06), tạo 6 ViewModel, dữ liệu mẫu và màn hình điểm danh; thêm hướng dẫn xem thử (tài liệu 07).
- Làm như thế nào: thêm `AttendancePreviewController`, Razor View và CSS/JS riêng; nối menu giảng viên trong Development, đánh dấu menu đang chọn. Có chọn lớp/buổi, bộ đếm P/A/L, validation và cảnh báo bỏ lựa chọn; chỉ kiểm tra form, không lưu database.
- Kiểm tra: host MVC .NET 10 tạm biên dịch được cả Razor (0 cảnh báo/lỗi), 9 test xem thử qua; kiểm tra HTTP cho validation lồng nhau, anti-forgery, role, danh sách và điều hướng; 20 kiểm tra Chrome qua, gồm viewport 320/375/414/768 px và thao tác form.
- Vướng / còn lại: solution thật vẫn bị NETSDK1045 vì target net11.0 nhưng SDK là 10.0.401. Tiếp theo viết Service/test bằng repository giả, rồi tích hợp Entity với Thắng/schema với Đăng. Chưa sửa database, chưa commit/push.
