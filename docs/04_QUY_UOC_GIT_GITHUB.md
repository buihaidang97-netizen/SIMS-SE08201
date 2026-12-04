# 04 – Quy ước Git & GitHub (cho từng người)

Mục tiêu: 4 người làm song song trên **1 repo** mà không ghi đè nhau, `main` luôn chạy được, và lịch sử commit rõ ràng để chấm điểm đóng góp.

## 0. Thông tin repo (điền vào)

- Repo GitHub: `https://github.com/________/SIMS-SE08201` (ĐĂNG tạo, mời 3 người còn lại làm **Collaborator**).
- Nhánh chính: `main` (được bảo vệ – xem mục 6).

| | Tên + MSSV | GitHub username | Module | Nhánh làm việc |
|---|---|---|---|---|
| ĐĂNG | ____________ | @________ | Nền tảng + Auth | `feat/dang-auth` |
| THẮNG | ____________ | @________ | Ghi danh / lớp | `feat/thang-enrollment` |
| HIẾU | ____________ | @________ | Bài tập / chấm điểm | `feat/hieu-assignment` |
| NGỌC | ____________ | @________ | Điểm danh + Test | `feat/ngoc-attendance` |

## 1. Thiết lập ban đầu (mỗi người làm 1 lần)

```powershell
git config --global user.name "Ten That"
git config --global user.email "email-github@example.com"
git clone https://github.com/________/SIMS-SE08201.git
cd SIMS-SE08201
```

> **ĐĂNG làm trước:** tạo repo, push phần nền lên `main`, thêm `.gitignore` .NET (xem mục 7). 3 người kia chỉ `git clone` **sau khi** ĐĂNG đã push nền.

## 2. Quy ước đặt tên nhánh

- Nhánh chính: **`main`** – luôn chạy được, chỉ cập nhật qua Pull Request.
- Nhánh tính năng: **`feat/<ten>-<mô-tả-ngắn>`**
  - `feat/thang-enrollment-rules`, `feat/hieu-grading-strategy`
- Nhánh sửa lỗi: **`fix/<ten>-<mô-tả>`** → `fix/ngoc-attendance-null`
- **Mỗi chức năng một nhánh**, làm xong merge rồi mới mở nhánh mới. Không code lung tung trên `main`.

## 3. Quy ước commit message (Conventional Commits)

Cú pháp: `<loại>: <mô tả ngắn, có thể tiếng Việt>`

| Loại | Dùng khi |
|---|---|
| `feat:` | thêm chức năng mới |
| `fix:` | sửa lỗi |
| `test:` | thêm/sửa test |
| `refactor:` | sửa cấu trúc code, không đổi hành vi |
| `docs:` | sửa tài liệu/README |
| `style:` | format, đổi tên, không đổi logic |

Ví dụ: `feat: them quy tac gioi han tin chi cho EnrollmentService`

- Commit **nhỏ, thường xuyên**, mỗi commit một ý.
- ❌ Không commit kiểu `update`, `sửa tí`, `commit lần 2`.

## 3.1. Giải thích chi tiết việc mình làm (BẮT BUỘC)

Đây là bài nhóm, thầy chấm đóng góp từng người qua Insights → Contributors và lịch sử PR. Vì vậy mỗi người **phải giải thích rõ mình làm *gì* và làm *như thế nào***, ở 3 chỗ:

**a) Thân commit cho commit quan trọng.** Dòng đầu là tiêu đề ngắn, cách 1 dòng trống rồi viết thân: *làm gì – vì sao làm vậy – còn thiếu gì*. Dùng `-m` hai lần:
```powershell
git commit -m "feat: them quy tac gioi han tin chi" -m "EnrollmentService kiem tra tong tin chi dang ky <= 24 truoc khi ghi danh, va chan ghi danh trung lop (unique user_id + class_id). Chua xu ly lop day si so - de o commit sau."
```

**b) Mô tả Pull Request** – điền đủ theo mẫu ở mục 5, không để trống.

**c) Nhật ký cá nhân** `docs/nhat-ky/<ten>.md` – mỗi buổi làm ghi 2–4 dòng: hôm nay làm hàm / chức năng nào, nó hoạt động ra sao, còn vướng gì. Đây là bằng chứng đóng góp khi thầy hỏi "phần này em làm thế nào".

> **Khi update / sửa:** mỗi lần sửa code đã merge vào `main`, hoặc sửa phần dùng chung (`Program.cs`, `SimsDbContext.cs`, migration), phải ghi rõ trong thân commit **sửa gì, tại sao sửa, có ảnh hưởng phần ai không**, và báo nhóm trước. Không "sửa thầm" – người khác không đoán được thay đổi của bạn.

## 4. Vòng làm việc hằng ngày (mỗi người)

```powershell
# 1. Lấy code mới nhất từ main vào máy
git checkout main
git pull origin main

# 2. Tạo / quay về nhánh của mình
git checkout -b feat/thang-enrollment      # lần đầu
# (các lần sau: git checkout feat/thang-enrollment)

# 3. Code... rồi commit
git add .
git commit -m "feat: them EnrollmentRepository"

# 4. Đẩy nhánh của mình lên GitHub
git push -u origin feat/thang-enrollment
```

**Trước khi mở PR, đồng bộ lại với main** để tránh conflict lớn:
```powershell
git checkout main
git pull origin main
git checkout feat/thang-enrollment
git merge main            # xử lý conflict nếu có, tại máy mình
git push
```

## 5. Pull Request (PR) – cách đưa code vào `main`

1. Lên GitHub → **Compare & pull request** từ nhánh của mình vào `main`.
2. Tiêu đề PR = mô tả chức năng. Phần mô tả điền đủ theo mẫu (dán vào ô Description):
   ```markdown
   ## Làm gì
   Tóm tắt chức năng của PR này (vd: thêm ghi danh lớp cho sinh viên).

   ## Làm như thế nào
   - Thêm/sửa file nào, tầng nào (Controller / Service / Repository / Entity).
   - Quy tắc nghiệp vụ chính xử lý ra sao (vd: chặn ghi danh quá 24 tín chỉ).
   - Đụng tới phần dùng chung nào không (Program.cs, SimsDbContext.cs, migration).

   ## Đã test gì
   - Test tự động nào chạy xanh, hoặc đã bấm thử màn hình nào (kèm ảnh nếu có UI).

   ## Còn thiếu / cần review kỹ
   - Chỗ chưa chắc, muốn người review để ý.
   ```
3. Gán **người review** theo cặp (mục bên dưới).
4. Người review xem code, comment; tác giả sửa nếu cần.
5. Review **Approve** → **ĐĂNG nghiệm thu** → **HIẾU bấm Merge** (chọn *Squash and merge* cho gọn lịch sử). Tác giả không tự merge PR của mình.
6. Xoá nhánh đã merge trên GitHub.

### Cặp review (ai duyệt của ai)
- ĐĂNG ⇄ THẮNG, HIẾU ⇄ NGỌC. **ĐĂNG nghiệm thu chức năng; HIẾU là người bấm Merge vào `main`** (giữ nền ổn định).
- ❌ Không ai tự approve + merge PR của chính mình.

## 6. Bảo vệ nhánh `main` (ĐĂNG thiết lập trên GitHub)

Settings → Branches → Add rule cho `main`:
- ☑ Require a pull request before merging
- ☑ Require approvals: **1**
- ☑ (khuyến khích) Require status checks to pass (nếu bật GitHub Actions chạy `dotnet test`)
- ❌ Không cho push thẳng vào `main`.

## 7. File `.gitignore` (ĐĂNG thêm vào gốc repo)

```gitignore
bin/
obj/
.vs/
*.user
*.db
*.db-shm
*.db-wal
appsettings.*.Local.json
.env
```
> Không commit database, file build, hay secret. `appsettings.json` không chứa mật khẩu thật.

## 8. Xử lý conflict (bình tĩnh)

- Conflict hay xảy ra ở `SimsDbContext.cs` và `Program.cs` vì nhiều người thêm dòng.
- Khi `git merge main` báo conflict: mở file, giữ **cả hai** phần (dòng của mình + của người kia), xoá dấu `<<<<<<`, `======`, `>>>>>>`, build lại, rồi commit.
- Không chắc → hỏi nhóm trước khi `git push`, đừng ép `--force`.

## 9. Cheat-sheet cho TỪNG người

**ĐĂNG (nền + lead):** tạo repo → push nền lên `main` → bật branch protection + mời collaborator → sau đó làm `feat/dang-auth` → **nghiệm thu** chức năng (HIẾU merge).
**THẮNG:** `pull main` → `feat/thang-enrollment` → code Major/Subject/Class/Enrollment + test → PR, nhờ ĐĂNG review.
**HIẾU:** `pull main` → `feat/hieu-assignment` → code Assignment/Submission/Grading/Report + Strategy/Factory + test → PR, nhờ NGỌC review. **Phụ trách bấm Merge các PR đã duyệt + ĐĂNG nghiệm thu vào `main`.**
**NGỌC:** `pull main` → `feat/ngoc-attendance` → code Attendance + Observer + **khung SIMS.Tests** → PR, nhờ HIẾU review.

## 10. Việc chung cuối kỳ

- Mỗi người commit **đều tay** để lịch sử GitHub phản ánh đóng góp (thầy có thể xem Insights → Contributors).
- README repo ghi rõ ai làm phần nào (bê từ [`02_PHAN_CONG_4_NGUOI.md`](02_PHAN_CONG_4_NGUOI.md)).
- Tạo tag/release khi nộp: `git tag v1.0-submission && git push --tags`.
