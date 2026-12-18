// Chấm bài tự luận bằng cách vẽ lên PDF: pdf.js vẽ từng trang, mỗi trang có một lớp canvas để giảng viên ghi chú.
// Khi lưu điểm mà có nét vẽ, mỗi trang (bài + nét chấm) được gửi lên dạng ảnh JPEG để server ghép thành PDF "bài đã chấm".
// =====================================================================================
// [JS VẼ CHẤM BÀI TỰ LUẬN]  dùng ở Views/Grading/Submission.cshtml (nạp dạng type="module").
// LUỒNG HOẠT ĐỘNG:
//   1) load(): tải file PDF (bản gốc hoặc bản đã chấm) bằng fetch -> pdf.js đọc.
//   2) renderPage(): mỗi trang tạo 2 canvas chồng lên nhau: "paper" (nền PDF) + "ink" (lớp vẽ trong suốt).
//   3) attachPointer(): bắt sự kiện chuột/bút (pointerdown/move/up) để vẽ nét.
//   4) Nét vẽ lưu trong mảng page.strokes -> redraw()/paint() vẽ lại -> hỗ trợ HOÀN TÁC (undo).
//   5) Bấm "Lưu điểm": nếu có nét vẽ -> ghép paper + ink thành JPEG từng trang (pageImage),
//      gửi kèm form bằng fetch với tên field "annotatedPages" -> GradingController.Grade
//      -> AnnotatedPdfBuilder (QuestPDF) ghép các ảnh thành 1 file PDF "bài đã chấm".
// =====================================================================================
// Nạp thư viện pdf.js (Mozilla) từ CDN dạng ES module.
import * as pdfjsLib from 'https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.min.mjs';

// Web worker của pdf.js: giải mã PDF ở luồng riêng, không làm đơ trang.
pdfjsLib.GlobalWorkerOptions.workerSrc = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.worker.min.mjs';

// Giới hạn tối đa 60 trang (tránh tốn bộ nhớ); RENDER_SCALE = 1.6 để ảnh nét, đọc rõ chữ.
const MAX_PAGES = 60;
// tỉ lệ phóng to khi vẽ trang PDF
const RENDER_SCALE = 1.6;

// Lấy khung vẽ và form chấm điểm; chỉ khởi động khi trang có đủ cả 2.
const root = document.getElementById('grading-canvas');
// form nhập điểm + nhận xét
const form = document.getElementById('grade-form');
// có đủ khung vẽ và form thì mới chạy (bài quiz không có khung vẽ)
if (root && form) init();

// hàm khởi động toàn bộ tính năng vẽ chấm
function init() {
    // vùng chứa các trang PDF
    const container = root.querySelector('[data-canvas-pages]');
    // thanh công cụ vẽ
    const toolbar = root.querySelector('[data-canvas-toolbar]');
    // dòng chữ trạng thái dưới nút Lưu
    const saveStatus = form.querySelector('[data-save-status]');
    // TRẠNG THÁI: công cụ đang chọn, màu, độ dày, danh sách trang, lịch sử (để undo), bản nền, nét đang vẽ dở.
    const state = { tool: 'draw', color: '#ef4444', size: 3, pages: [], history: [], base: null, drawing: null };

    // ---- Thanh công cụ ----
    // Đánh dấu nút đang chọn (data-active=true -> CSS tô xanh) và đổi con trỏ chuột.
    function syncToolbar() {
        // đánh dấu nút công cụ đang chọn
        root.querySelectorAll('[data-tool]').forEach(b => b.dataset.active = String(b.dataset.tool === state.tool));
        // đánh dấu nút màu đang chọn
        root.querySelectorAll('[data-color]').forEach(b => b.dataset.active = String(b.dataset.color === state.color));
        // đánh dấu bản nền đang xem (bản gốc / bản đã chấm)
        root.querySelectorAll('[data-base]').forEach(b => b.dataset.active = String(b.dataset.base === state.base));
        // công cụ viết chữ thì con trỏ hình chữ I, công cụ khác thì hình dấu cộng
        state.pages.forEach(p => p.ink.style.cursor = state.tool === 'text' ? 'text' : 'crosshair');
    }
    // Bấm nút công cụ / màu / độ dày -> cập nhật state.
    root.querySelectorAll('[data-tool]').forEach(b => b.addEventListener('click', () => { state.tool = b.dataset.tool; syncToolbar(); }));
    // bấm nút màu -> đổi màu bút
    root.querySelectorAll('[data-color]').forEach(b => b.addEventListener('click', () => { state.color = b.dataset.color; syncToolbar(); }));
    // chọn độ dày -> đổi độ dày nét
    root.querySelector('[data-size]').addEventListener('change', e => state.size = Number(e.target.value));
    // HOÀN TÁC: lấy trang có nét vẽ gần nhất trong history, bỏ nét cuối của trang đó rồi vẽ lại.
    root.querySelector('[data-action="undo"]').addEventListener('click', () => {
        // lấy trang vừa vẽ gần nhất
        const page = state.history.pop();
        // bỏ nét cuối cùng của trang đó rồi vẽ lại trang
        if (page) { page.strokes.pop(); redraw(page); }
    });
    // XÓA HẾT: hỏi xác nhận rồi xóa mọi nét ở mọi trang.
    root.querySelector('[data-action="clear"]').addEventListener('click', () => {
        // không có nét nào hoặc người dùng bấm Hủy thì dừng
        if (!hasStrokes() || !confirm('Xóa toàn bộ nét vẽ chưa lưu?')) return;
        // xóa nét ở từng trang và vẽ lại
        state.pages.forEach(p => { p.strokes = []; redraw(p); });
        // xóa lịch sử hoàn tác
        state.history = [];
    });
    // ĐỔI BẢN NỀN (bản gốc <-> bản đã chấm): cảnh báo mất nét chưa lưu.
    root.querySelectorAll('[data-base]').forEach(b => b.addEventListener('click', () => {
        // bấm lại đúng bản đang xem thì không làm gì
        if (b.dataset.base === state.base) return;
        // còn nét chưa lưu mà người dùng bấm Hủy thì dừng
        if (hasStrokes() && !confirm('Đổi bản nền sẽ bỏ các nét vẽ chưa lưu. Tiếp tục?')) return;
        // tải bản nền mới
        load(b.dataset.base);
    }));

    // Có ít nhất 1 nét vẽ ở bất kỳ trang nào?
    const hasStrokes = () => state.pages.some(p => p.strokes.length > 0);

    // ---- Tải PDF làm nền: bản đã chấm (nếu có) để vẽ tiếp, hoặc bản gốc của sinh viên ----
    async function load(base) {
        // ghi nhớ bản nền đang dùng
        state.base = base;
        // xóa danh sách trang cũ
        state.pages = [];
        // xóa lịch sử hoàn tác
        state.history = [];
        // cập nhật thanh công cụ
        syncToolbar();
        // hiện chữ "đang tải" trong lúc chờ
        container.innerHTML = '<p class="py-16 text-sm text-slate-500">Đang tải bài làm...</p>';
        // URL lấy từ thuộc tính data-graded-url / data-original-url trên view.
        const url = base === 'graded' ? root.dataset.gradedUrl : root.dataset.originalUrl;
        try {
            // credentials 'same-origin': gửi kèm cookie đăng nhập -> server kiểm tra quyền GV.
            const response = await fetch(url, { credentials: 'same-origin' });
            // server trả lỗi thì ném lỗi
            if (!response.ok) throw new Error('HTTP ' + response.status);
            // pdf.js đọc nội dung file PDF
            const pdf = await pdfjsLib.getDocument({ data: await response.arrayBuffer() }).promise;
            // xóa chữ "đang tải"
            container.innerHTML = '';
            // Vẽ lần lượt từng trang (tối đa MAX_PAGES).
            const count = Math.min(pdf.numPages, MAX_PAGES);
            // duyệt từ trang 1 đến trang cuối
            for (let number = 1; number <= count; number++) {
                // vẽ trang và lưu vào danh sách
                state.pages.push(await renderPage(await pdf.getPage(number), number));
            }
            // PDF dài hơn 60 trang thì báo chỉ hiện 60 trang đầu
            if (pdf.numPages > MAX_PAGES) {
                // thêm dòng cảnh báo màu vàng ở cuối
                container.insertAdjacentHTML('beforeend', `<p class="text-xs text-amber-700">Chỉ hiển thị và vẽ chấm ${MAX_PAGES} trang đầu.</p>`);
            }
            // hiện thanh công cụ vẽ
            toolbar.classList.remove('hidden');
            // cập nhật trạng thái các nút
            syncToolbar();
        } catch (error) {
            // Lỗi đọc PDF -> ẩn thanh công cụ, GV vẫn tải file về và nhập điểm bình thường.
            console.error(error);
            // ẩn thanh công cụ
            toolbar.classList.add('hidden');
            // hiện câu báo lỗi màu đỏ
            container.innerHTML = '<p class="py-16 text-sm text-rose-600">Không mở được file PDF để vẽ chấm. Bạn vẫn có thể tải file về và nhập điểm bình thường.</p>';
        }
    }

    // Tạo khung 1 trang: canvas "paper" (nền PDF) + canvas "ink" (lớp vẽ) phủ đúng lên trên (absolute inset-0).
    async function renderPage(page, number) {
        // kích thước trang sau khi phóng to
        const viewport = page.getViewport({ scale: RENDER_SCALE });
        // khung bao ngoài của 1 trang
        const wrapper = document.createElement('div');
        // shrink-0: khung cha là flex dọc có max-h, thiếu nó trang bị co lại và lớp vẽ lệch tỉ lệ dọc so với trang PDF.
        wrapper.className = 'relative w-full max-w-[820px] shrink-0 overflow-hidden rounded-md bg-white shadow-lg';
        // canvas nền: hiển thị nội dung trang PDF
        const paper = document.createElement('canvas');
        // canvas vẽ: lớp trong suốt để giảng viên vẽ lên
        const ink = document.createElement('canvas');
        // cho 2 canvas cùng kích thước với trang PDF
        [paper, ink].forEach(c => { c.width = viewport.width; c.height = viewport.height; c.className = 'block h-auto w-full'; });
        // touch-none: chặn cuộn trang khi vẽ bằng ngón tay/bút trên màn hình cảm ứng.
        ink.className = 'absolute inset-0 h-full w-full touch-none';
        // nhãn cho trình đọc màn hình (hỗ trợ người khiếm thị)
        ink.setAttribute('aria-label', `Trang ${number}: vùng vẽ chấm`);
        // gắn 2 canvas vào khung trang
        wrapper.append(paper, ink);
        // gắn khung trang vào vùng chứa
        container.appendChild(wrapper);
        // pdf.js vẽ nội dung trang PDF lên canvas "paper".
        await page.render({ canvasContext: paper.getContext('2d'), viewport }).promise;

        // thông tin 1 trang: canvas nền, canvas vẽ, danh sách nét vẽ
        const entry = { paper, ink, strokes: [] };
        // gắn sự kiện chuột để vẽ trên trang này
        attachPointer(entry);
        // trả thông tin trang
        return entry;
    }

    // ---- Vẽ bằng chuột / bút cảm ứng ----
    function attachPointer(page) {
        // lấy canvas vẽ của trang
        const { ink } = page;
        // Đổi toạ độ chuột trên màn hình -> toạ độ pixel thật của canvas (canvas bị co giãn theo CSS).
        const pos = e => {
            // vị trí và kích thước canvas trên màn hình
            const r = ink.getBoundingClientRect();
            // quy đổi theo tỉ lệ giữa kích thước thật và kích thước hiển thị
            return { x: (e.clientX - r.left) * (ink.width / r.width), y: (e.clientY - r.top) * (ink.height / r.height) };
        };
        // Nét vẽ lưu theo pixel canvas (đã nhân RENDER_SCALE) nên độ dày cũng nhân theo.
        const width = () => (state.tool === 'highlight' ? 16 : state.size) * RENDER_SCALE;

        // Nhấn chuột: công cụ "Viết chữ" -> hỏi nội dung rồi thêm ngay; công cụ khác -> bắt đầu 1 nét mới.
        ink.addEventListener('pointerdown', e => {
            // vị trí nhấn chuột
            const p = pos(e);
            // công cụ viết chữ
            if (state.tool === 'text') {
                // hỏi giảng viên nội dung cần ghi
                const text = prompt('Nhập nhận xét ghi lên bài:', '');
                // có nội dung thì thêm chữ vào trang
                if (text && text.trim()) addStroke(page, { tool: 'text', color: state.color, size: state.size * RENDER_SCALE, x1: p.x, y1: p.y, text: text.trim() });
                // viết chữ xong thì dừng
                return;
            }
            // bắt đầu nét mới: lưu công cụ, màu, độ dày, điểm đầu
            state.drawing = { tool: state.tool, color: state.color, size: width(), pts: [p], x1: p.x, y1: p.y, x2: p.x, y2: p.y };
            // Giữ sự kiện chuột cho canvas này dù chuột kéo ra ngoài.
            ink.setPointerCapture(e.pointerId);
        });
        // Di chuột: cập nhật điểm cuối; bút tự do/đánh dấu thì lưu thêm điểm; vẽ xem trước.
        ink.addEventListener('pointermove', e => {
            // nét đang vẽ dở
            const s = state.drawing;
            // chưa nhấn chuột thì không làm gì
            if (!s) return;
            // vị trí chuột hiện tại
            const p = pos(e);
            // cập nhật điểm cuối của nét
            s.x2 = p.x; s.y2 = p.y;
            // bút tự do và bút đánh dấu thì lưu thêm từng điểm đi qua
            if (s.tool === 'draw' || s.tool === 'highlight') s.pts.push(p);
            // vẽ lại trang kèm nét đang vẽ dở để xem trước
            redraw(page, s);
        });
        // Nhả chuột: chỉ lưu nét nếu có di chuyển thật (> 2px), tránh lưu các cú bấm nhầm.
        const finish = () => {
            // lấy nét đang vẽ dở
            const s = state.drawing;
            // kết thúc trạng thái đang vẽ
            state.drawing = null;
            // không có nét nào thì dừng
            if (!s) return;
            // kiểm tra chuột có thật sự di chuyển không
            const moved = Math.abs(s.x2 - s.x1) + Math.abs(s.y2 - s.y1) > 2 || s.pts.length > 2;
            // có di chuyển thì lưu nét, không thì xóa phần xem trước
            if (moved) addStroke(page, s); else redraw(page);
        };
        // nhả chuột thì kết thúc nét
        ink.addEventListener('pointerup', finish);
        // thao tác bị hủy (vd mất cảm ứng) cũng kết thúc nét
        ink.addEventListener('pointercancel', finish);
    }

    // Thêm 1 nét vào trang + ghi lịch sử (phục vụ hoàn tác).
    function addStroke(page, stroke) {
        // lưu nét vào trang
        page.strokes.push(stroke);
        // ghi trang vào lịch sử để hoàn tác
        state.history.push(page);
        // vẽ lại trang
        redraw(page);
    }

    // Xóa lớp ink rồi vẽ lại tất cả nét đã lưu (+ nét đang vẽ dở nếu có).
    function redraw(page, preview) {
        // lấy bút vẽ 2D của canvas
        const ctx = page.ink.getContext('2d');
        // xóa sạch lớp vẽ
        ctx.clearRect(0, 0, page.ink.width, page.ink.height);
        // vẽ lại từng nét đã lưu, thêm nét xem trước nếu có
        [...page.strokes, ...(preview ? [preview] : [])].forEach(s => paint(ctx, s));
    }

    // Vẽ 1 nét theo loại công cụ bằng Canvas 2D API.
    function paint(ctx, s) {
        // lưu cài đặt bút hiện tại để khôi phục sau
        ctx.save();
        // đặt màu viền, màu tô và độ dày nét
        ctx.strokeStyle = s.color; ctx.fillStyle = s.color; ctx.lineWidth = s.size;
        // bo tròn đầu nét và chỗ nối nét
        ctx.lineCap = 'round'; ctx.lineJoin = 'round';
        // Bút đánh dấu: trong suốt 28% (như bút dạ quang).
        if (s.tool === 'highlight') ctx.globalAlpha = 0.28;
        // bút tự do hoặc bút đánh dấu
        if (s.tool === 'draw' || s.tool === 'highlight') {
            // Bút tự do: nối các điểm đã lưu.
            ctx.beginPath();
            // điểm đầu thì di chuyển tới, các điểm sau thì kẻ đường nối
            s.pts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y));
            // vẽ đường ra canvas
            ctx.stroke();
        // đường thẳng hoặc mũi tên
        } else if (s.tool === 'line' || s.tool === 'arrow') {
            // Đường thẳng từ điểm đầu đến điểm cuối.
            ctx.beginPath(); ctx.moveTo(s.x1, s.y1); ctx.lineTo(s.x2, s.y2); ctx.stroke();
            // nếu là mũi tên thì vẽ thêm đầu mũi tên
            if (s.tool === 'arrow') {
                // Mũi tên: thêm tam giác ở đầu, lệch ±30 độ (PI/6) so với hướng đường thẳng.
                const angle = Math.atan2(s.y2 - s.y1, s.x2 - s.x1), head = 6 * s.size;
                // bắt đầu vẽ tam giác
                ctx.beginPath();
                // đỉnh tam giác tại điểm cuối
                ctx.moveTo(s.x2, s.y2);
                // cạnh bên thứ nhất
                ctx.lineTo(s.x2 - head * Math.cos(angle - Math.PI / 6), s.y2 - head * Math.sin(angle - Math.PI / 6));
                // cạnh bên thứ hai
                ctx.lineTo(s.x2 - head * Math.cos(angle + Math.PI / 6), s.y2 - head * Math.sin(angle + Math.PI / 6));
                // đóng tam giác và tô màu
                ctx.closePath(); ctx.fill();
            }
        // công cụ ô vuông
        } else if (s.tool === 'rect') {
            // Ô vuông khoanh vùng.
            ctx.strokeRect(s.x1, s.y1, s.x2 - s.x1, s.y2 - s.y1);
        // công cụ viết chữ
        } else if (s.tool === 'text') {
            // Chữ nhận xét: nền trắng mờ + viền + chữ đậm theo màu chọn.
            const fontSize = 14 * RENDER_SCALE;
            // đặt font chữ đậm
            ctx.font = `700 ${fontSize}px Inter, Arial, sans-serif`;
            // đo chiều rộng chữ, pad = khoảng đệm quanh chữ
            const w = ctx.measureText(s.text).width, pad = 6;
            // màu nền trắng hơi trong
            ctx.fillStyle = 'rgba(255,255,255,0.92)';
            // vẽ nền trắng sau chữ
            ctx.fillRect(s.x1 - pad, s.y1 - fontSize - pad / 2, w + pad * 2, fontSize + pad * 1.5);
            // vẽ viền khung quanh chữ
            ctx.lineWidth = 1.5; ctx.strokeRect(s.x1 - pad, s.y1 - fontSize - pad / 2, w + pad * 2, fontSize + pad * 1.5);
            // viết chữ theo màu đã chọn
            ctx.fillStyle = s.color; ctx.fillText(s.text, s.x1, s.y1);
        }
        // khôi phục cài đặt bút ban đầu
        ctx.restore();
    }

    // ---- Lưu: có nét vẽ thì gửi kèm mọi trang (bài + nét chấm) dạng JPEG; không có thì gửi form bình thường ----
    form.addEventListener('submit', async event => {
        // Không vẽ gì -> để form submit kiểu thường (POST /Grading/Grade).
        if (!hasStrokes()) return;
        // có nét vẽ thì chặn cách gửi form mặc định, tự gửi bằng fetch
        event.preventDefault();
        // Kiểm tra ô điểm hợp lệ (required, min, max) trước khi gửi.
        if (!form.reportValidity()) return;
        // lấy nút Lưu
        const button = form.querySelector('button:not([type=button])');
        // Khóa nút để tránh bấm 2 lần.
        button.disabled = true;
        // hiện trạng thái đang xử lý
        showStatus('Đang ghép bài đã chấm...');
        try {
            // FormData lấy toàn bộ field của form (gồm SubmissionId, Score, Feedback, token CSRF).
            const data = new FormData(form);
            // bỏ ô "gỡ bản đã chấm" vì đang gửi bản chấm mới
            data.delete('RemoveAnnotation');
            // Gắn ảnh JPEG từng trang vào field "annotatedPages" (controller nhận List<IFormFile>).
            for (let i = 0; i < state.pages.length; i++) {
                // ghép trang thành ảnh rồi thêm vào dữ liệu gửi đi
                data.append('annotatedPages', await pageImage(state.pages[i]), `trang-${i + 1}.jpg`);
            }
            // gửi dữ liệu lên server (POST /Grading/Grade)
            const response = await fetch(form.action, { method: 'POST', body: data, credentials: 'same-origin' });
            // server trả lỗi thì ném lỗi
            if (!response.ok) throw new Error('HTTP ' + response.status);
            // Đánh dấu đang lưu để không bật cảnh báo rời trang; chuyển tới trang server redirect về.
            form.dataset.submitting = '1';
            // chuyển sang trang server trả về (trang chấm kèm banner kết quả)
            window.location.href = response.url;
        } catch (error) {
            // ghi lỗi ra console để dễ tìm nguyên nhân
            console.error(error);
            // mở lại nút Lưu
            button.disabled = false;
            // báo lỗi màu đỏ
            showStatus('Không lưu được bài đã chấm, hãy thử lại.', true);
        }
    });

    // Ghép nền PDF + lớp vẽ thành 1 ảnh JPEG (chất lượng 0.85) cho 1 trang.
    function pageImage(page) {
        // tạo canvas tạm để ghép
        const merged = document.createElement('canvas');
        // cùng chiều rộng với trang
        merged.width = page.paper.width;
        // cùng chiều cao với trang
        merged.height = page.paper.height;
        // lấy bút vẽ 2D
        const ctx = merged.getContext('2d');
        // tô nền trắng (JPEG không có nền trong suốt)
        ctx.fillStyle = '#fff';
        // phủ nền trắng toàn trang
        ctx.fillRect(0, 0, merged.width, merged.height);
        // vẽ nội dung PDF lên trước
        ctx.drawImage(page.paper, 0, 0);
        // vẽ các nét chấm đè lên trên
        ctx.drawImage(page.ink, 0, 0);
        // đổi canvas thành file ảnh JPEG chất lượng 85%
        return new Promise((resolve, reject) =>
            merged.toBlob(blob => blob ? resolve(blob) : reject(new Error('toBlob')), 'image/jpeg', 0.85));
    }

    // Hiện dòng trạng thái dưới nút Lưu (đỏ nếu lỗi).
    function showStatus(text, isError) {
        // đặt nội dung chữ
        saveStatus.textContent = text;
        // hiện dòng trạng thái
        saveStatus.classList.remove('hidden');
        // lỗi thì tô chữ đỏ
        saveStatus.classList.toggle('text-rose-600', !!isError);
    }

    // Cảnh báo khi rời trang mà còn nét vẽ chưa lưu.
    window.addEventListener('beforeunload', e => {
        // còn nét chưa lưu và không phải đang lưu thì trình duyệt hỏi xác nhận
        if (hasStrokes() && !form.dataset.submitting) { e.preventDefault(); }
    });

    // Khởi động: có bản đã chấm thì mở bản đó để vẽ tiếp, không thì mở bản gốc.
    load(root.dataset.gradedUrl ? 'graded' : 'original');
}
