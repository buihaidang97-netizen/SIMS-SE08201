# 06 – Quy định giao diện (UI Guideline)

Tài liệu chốt **phong cách giao diện** cho SIMS, bám theo dự án **SDLC (Smart LMS)** — hệ **"V10" light theme**: nền xanh lá đậm bọc khung trắng bo tròn, sidebar nổi, nhấn **emerald**. Mọi người code View phải theo đúng đây để 4 người ra giao diện "như của một người".

---

## 1. Nguyên tắc chung

- **Light theme**, sạch, nhiều khoảng trắng; nhấn màu **emerald** (xanh lá ngọc).
- Khung làm việc = **thẻ trắng bo tròn lớn** đặt trên nền xanh lá đậm (cảm giác "app nổi").
- **Sidebar xanh lá đậm**: màn rộng (≥ 1280px) luôn mở 256px; 768–1279px là rail thu gọn 72px, rê chuột nở 256px.
- Icon dùng **Lucide**; biểu đồ dùng **Chart.js**.
- Font: **Inter** (và **Be Vietnam Pro** cho tiếng Việt).
- Tiếng Việt toàn bộ nhãn; số căn theo cột (`tabular-nums`).

## 2. Màu (design tokens)

| Token | Mã | Dùng cho |
|---|---|---|
| `--bg` | `#eef2f0` | nền trang (ngoài khung) |
| nền ngoài đậm | `#103e30` | nền xanh lá bọc khung (desktop) |
| `--surface` | `#ffffff` | thẻ, bảng, khung làm việc |
| workspace | `#f9fbfa` | nền vùng nội dung bên trong khung |
| `--line` | `#e4ebe7` | viền, đường kẻ |
| `--ink` | `#10241c` | chữ chính |
| `--ink-2` | `#425149` | chữ phụ |
| `--ink-3` | `#7b8c83` | chữ mờ / placeholder |
| **emerald** | `#10b981` | màu thương hiệu, nút chính, active |
| emerald-2 | `#34d399` | hover sáng, gradient |
| emerald-đậm | `#0f9d6b` / `#0b8a5d` | nút nhấn, chữ nhấn |
| emerald-soft | `#e7f6ef` | nền nhạt, badge, focus ring |
| sidebar | `#123a2c → #0c2b20` | gradient dọc sidebar |

**Màu trạng thái:** thành công = emerald (`#10b981`); lỗi/nguy hiểm = rose (`#e11d48`); cảnh báo = amber (`#d97706`); thông tin = dùng chính emerald (không dùng xanh dương làm nhấn).

## 3. Typography

- Family: `'Inter','Be Vietnam Pro',sans-serif`.
- Tiêu đề trang: `text-2xl font-bold` (hoặc `text-base font-semibold` ở header).
- Section heading trong thẻ: `text-base font-semibold`.
- Nội dung: `text-sm`; ghi chú phụ: `text-xs` màu `--ink-3`.
- Con số thống kê: `font-bold tabular-nums`, cỡ `text-xl`→`text-3xl`.

**Bảng cỡ chữ chuẩn:**

| Dùng cho | Class | Cỡ |
|---|---|---|
| Tiêu đề trang | `text-2xl font-bold` | 24px |
| Heading thẻ / header | `text-base font-semibold` | 16px |
| Nội dung / nhãn | `text-sm` | 14px |
| Ghi chú phụ, placeholder | `text-xs` | 12px / 11px |
| Số thống kê | `text-xl`→`text-3xl` | 20–30px |

> Không tự chế cỡ chữ ngoài thang trên; luôn dùng thang Tailwind (`text-*`).

## 4. Bố cục (layout)

- **Sidebar** `#sidebar`: cố định trái, gradient xanh lá đậm, bo góc, nổi bóng; màn ≥ 1280px luôn mở 256px, 768–1279px là rail 72px nở 256px khi hover. Gồm: logo + tên app; các nhóm nav (`bento-nav-group` chữ nhỏ in hoa) + link (`bento-nav-link`); khối tài khoản + nút đăng xuất ở đáy.
- **Workspace**: vùng nội dung là **thẻ trắng bo tròn** (`border-radius: 24px`) đặt trên nền xanh đậm, cách mép 12px.
- **Header** dính trên: thanh trắng mờ (`backdrop-blur`), cao ~56px, bo tròn, chứa tiêu đề trang + badge ngày + badge vai trò.
- Nội dung chính: `max-width ~1440px`, padding 24px, các khối cách nhau `gap-5` (1.25rem).
- Dashboard theo kiểu **bento**: hàng đầu hero 2:1, dưới là lưới thẻ.

## 5. Bo góc, bóng, khoảng cách

- Bóng thẻ: nhẹ ở trạng thái thường, **nhấc lên + bóng xanh** khi hover (`translateY(-3px)`).
- Khoảng cách chuẩn: trong thẻ `p-6`; giữa các thẻ `gap-5`; nhóm nhỏ `gap-2.5/gap-3`.

**Bảng bo góc chuẩn:**

| Thành phần | Bo góc |
|---|---|
| Khung workspace (surface) | `24px` |
| Sidebar nổi | `22px` |
| Thẻ `bento-card` | `1.25rem` (20px, rounded-2xl) |
| Nút, ô nhập, select, textarea | `0.75rem` (12px) |
| Icon button nhỏ | `0.6rem` (~10px) |
| Badge / pill | bo tràn (`9999px`, rounded-full) |

> Không tự chế bán kính khác; dùng đúng thang trên cho mọi View.

## 6. Thành phần (components)

**Thẻ `bento-card`:** nền trắng, viền `--line`, bo `1.25rem`, bóng nhẹ, hover nhấc lên. Khối nhấn mạnh dùng `bento-hero` (gradient emerald, chữ trắng).

**Nút:**
- *Chính:* nền emerald, chữ trắng, bo `0.75rem`, có icon trái — `inline-flex items-center gap-1.5`. Hover sang emerald đậm.
- *Phụ:* nền trắng/xám nhạt, viền `--line`, chữ đậm; hover viền emerald.
- *Nút trên nền tối (hero/sidebar):* nền trắng mờ `bg-white/10`.

**Badge / pill trạng thái:** bo tròn tràn (`rounded-full`), nền nhạt + viền + chữ cùng tông (emerald-soft/emerald; rose; amber). Pill "Live" có chấm tròn nhỏ nhấp nháy.

**Bảng:** bọc trong thẻ trắng bo góc; `thead` nền `#f8faf9`, chữ in hoa nhỏ; dòng cách nhau bằng `divide-y`; hover dòng nền xám nhạt; cột thao tác căn phải (icon sửa/xóa).

**Form / ô nhập:** nền trắng, viền `--line`, bo `0.75rem`; focus → viền emerald + ring `emerald-soft`. Nhãn `text-xs font-medium`. Lỗi field: viền rose + dòng chữ rose nhỏ.

**Flash / alert:** thẻ trắng viền theo trạng thái (emerald/rose), icon Lucide trái, chữ `text-xs`.

**Stat card:** nhãn nhỏ mờ trên, số lớn `tabular-nums` giữa, dòng phụ nhỏ dưới; cho phép bấm (card là link).

## 7. Icon & biểu đồ

- Icon: **Lucide** (`<i data-lucide="...">`), nét 1.75, cỡ 16–18px trong nav, 20–24px tiêu đề.
- Biểu đồ: **Chart.js**, tông emerald bán trong suốt, bo góc cột, nền thẻ `glass-card-3d`.

## 8. Chuyển động (animation)

- Nội dung vào trang: trượt lên + mờ dần (`lms-content-enter`).
- Thẻ hiện dần khi cuộn tới (reveal), stagger nhẹ theo thứ tự.
- Số liệu có thể chạy đếm (`data-countup`).
- Tôn trọng `prefers-reduced-motion`: tắt hết hiệu ứng.

## 9. Responsive

- `< 768px`: sidebar ẩn, mở bằng nút menu (overlay + backdrop); thẻ xếp 1 cột.
- `768–1279px`: sidebar rail nở-khi-hover; nền xanh đậm bọc khung trắng.
- `≥ 1280px`: sidebar luôn mở 256px (không tự thu), nội dung lùi vào 280px.
- Lưới dashboard: `grid-cols-1` → `lg:grid-cols-3`; bảng cho `overflow-x-auto`.

## 10. Quy ước đặt tên class (khi viết View)

- Dùng **Tailwind** là chính; các class dùng lại nhiều đặt tên `bento-*` (card, hero, nav-link, nav-group).
- Màu lấy từ token ở mục 2, **không** chế màu mới ngoài bảng.
- Mỗi trang 1 tiêu đề `@section('title', ...)`; nội dung bọc trong `bento-card`.

## 11. Trang theo vai trò (áp cho SIMS)

| Vai trò | Trang |
|---|---|
| **ADMIN** | Tổng quan, Người dùng (CRUD + gán quyền), Chuyên ngành, Môn học, Lớp học (chi tiết: roster + buổi học), Ghi danh, Thống kê & Báo cáo (xuất CSV/PDF), Thông báo |
| **TEACHER** | Tổng quan, Lớp phụ trách, Buổi học, Điểm danh, Bài tập & Chấm bài (Essay/Quiz), Thống kê lớp, Thông báo |
| **STUDENT** | Tổng quan, **Thời khóa biểu**, Ghi danh lớp, Lớp của tôi, Điểm danh, Bài tập & Quiz (nộp bài / làm quiz), Bảng điểm, Thông báo |

> SIMS bám sát giao diện dự án **SDLC (Smart LMS)** và **bỏ hoàn toàn phần chatbot AI** (không giữ lại). Các màn nghiệp vụ còn lại giữ nguyên tinh thần SDLC: người dùng, đào tạo, ghi danh, thời khóa biểu, bài tập/nộp bài/quiz, chấm điểm, điểm danh, báo cáo, thông báo.
