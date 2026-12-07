// Chấm bài tự luận bằng cách vẽ lên PDF: pdf.js vẽ từng trang, mỗi trang có một lớp canvas để giảng viên ghi chú.
// Khi lưu điểm mà có nét vẽ, mỗi trang (bài + nét chấm) được gửi lên dạng ảnh JPEG để server ghép thành PDF "bài đã chấm".
import * as pdfjsLib from 'https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.min.mjs';

pdfjsLib.GlobalWorkerOptions.workerSrc = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.worker.min.mjs';

const MAX_PAGES = 60;
const RENDER_SCALE = 1.6;

const root = document.getElementById('grading-canvas');
const form = document.getElementById('grade-form');
if (root && form) init();

function init() {
    const container = root.querySelector('[data-canvas-pages]');
    const toolbar = root.querySelector('[data-canvas-toolbar]');
    const saveStatus = form.querySelector('[data-save-status]');
    const state = { tool: 'draw', color: '#ef4444', size: 3, pages: [], history: [], base: null, drawing: null };

    // ---- Thanh công cụ ----
    function syncToolbar() {
        root.querySelectorAll('[data-tool]').forEach(b => b.dataset.active = String(b.dataset.tool === state.tool));
        root.querySelectorAll('[data-color]').forEach(b => b.dataset.active = String(b.dataset.color === state.color));
        root.querySelectorAll('[data-base]').forEach(b => b.dataset.active = String(b.dataset.base === state.base));
        state.pages.forEach(p => p.ink.style.cursor = state.tool === 'text' ? 'text' : 'crosshair');
    }
    root.querySelectorAll('[data-tool]').forEach(b => b.addEventListener('click', () => { state.tool = b.dataset.tool; syncToolbar(); }));
    root.querySelectorAll('[data-color]').forEach(b => b.addEventListener('click', () => { state.color = b.dataset.color; syncToolbar(); }));
    root.querySelector('[data-size]').addEventListener('change', e => state.size = Number(e.target.value));
    root.querySelector('[data-action="undo"]').addEventListener('click', () => {
        const page = state.history.pop();
        if (page) { page.strokes.pop(); redraw(page); }
    });
    root.querySelector('[data-action="clear"]').addEventListener('click', () => {
        if (!hasStrokes() || !confirm('Xóa toàn bộ nét vẽ chưa lưu?')) return;
        state.pages.forEach(p => { p.strokes = []; redraw(p); });
        state.history = [];
    });
    root.querySelectorAll('[data-base]').forEach(b => b.addEventListener('click', () => {
        if (b.dataset.base === state.base) return;
        if (hasStrokes() && !confirm('Đổi bản nền sẽ bỏ các nét vẽ chưa lưu. Tiếp tục?')) return;
        load(b.dataset.base);
    }));

    const hasStrokes = () => state.pages.some(p => p.strokes.length > 0);

    // ---- Tải PDF làm nền: bản đã chấm (nếu có) để vẽ tiếp, hoặc bản gốc của sinh viên ----
    async function load(base) {
        state.base = base;
        state.pages = [];
        state.history = [];
        syncToolbar();
        container.innerHTML = '<p class="py-16 text-sm text-slate-500">Đang tải bài làm...</p>';
        const url = base === 'graded' ? root.dataset.gradedUrl : root.dataset.originalUrl;
        try {
            const response = await fetch(url, { credentials: 'same-origin' });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const pdf = await pdfjsLib.getDocument({ data: await response.arrayBuffer() }).promise;
            container.innerHTML = '';
            const count = Math.min(pdf.numPages, MAX_PAGES);
            for (let number = 1; number <= count; number++) {
                state.pages.push(await renderPage(await pdf.getPage(number), number));
            }
            if (pdf.numPages > MAX_PAGES) {
                container.insertAdjacentHTML('beforeend', `<p class="text-xs text-amber-700">Chỉ hiển thị và vẽ chấm ${MAX_PAGES} trang đầu.</p>`);
            }
            toolbar.classList.remove('hidden');
            syncToolbar();
        } catch (error) {
            console.error(error);
            toolbar.classList.add('hidden');
            container.innerHTML = '<p class="py-16 text-sm text-rose-600">Không mở được file PDF để vẽ chấm. Bạn vẫn có thể tải file về và nhập điểm bình thường.</p>';
        }
    }

    async function renderPage(page, number) {
        const viewport = page.getViewport({ scale: RENDER_SCALE });
        const wrapper = document.createElement('div');
        // shrink-0: khung cha là flex dọc có max-h, thiếu nó trang bị co lại và lớp vẽ lệch tỉ lệ dọc so với trang PDF.
        wrapper.className = 'relative w-full max-w-[820px] shrink-0 overflow-hidden rounded-md bg-white shadow-lg';
        const paper = document.createElement('canvas');
        const ink = document.createElement('canvas');
        [paper, ink].forEach(c => { c.width = viewport.width; c.height = viewport.height; c.className = 'block h-auto w-full'; });
        ink.className = 'absolute inset-0 h-full w-full touch-none';
        ink.setAttribute('aria-label', `Trang ${number}: vùng vẽ chấm`);
        wrapper.append(paper, ink);
        container.appendChild(wrapper);
        await page.render({ canvasContext: paper.getContext('2d'), viewport }).promise;

        const entry = { paper, ink, strokes: [] };
        attachPointer(entry);
        return entry;
    }

    // ---- Vẽ bằng chuột / bút cảm ứng ----
    function attachPointer(page) {
        const { ink } = page;
        const pos = e => {
            const r = ink.getBoundingClientRect();
            return { x: (e.clientX - r.left) * (ink.width / r.width), y: (e.clientY - r.top) * (ink.height / r.height) };
        };
        // Nét vẽ lưu theo pixel canvas (đã nhân RENDER_SCALE) nên độ dày cũng nhân theo.
        const width = () => (state.tool === 'highlight' ? 16 : state.size) * RENDER_SCALE;

        ink.addEventListener('pointerdown', e => {
            const p = pos(e);
            if (state.tool === 'text') {
                const text = prompt('Nhập nhận xét ghi lên bài:', '');
                if (text && text.trim()) addStroke(page, { tool: 'text', color: state.color, size: state.size * RENDER_SCALE, x1: p.x, y1: p.y, text: text.trim() });
                return;
            }
            state.drawing = { tool: state.tool, color: state.color, size: width(), pts: [p], x1: p.x, y1: p.y, x2: p.x, y2: p.y };
            ink.setPointerCapture(e.pointerId);
        });
        ink.addEventListener('pointermove', e => {
            const s = state.drawing;
            if (!s) return;
            const p = pos(e);
            s.x2 = p.x; s.y2 = p.y;
            if (s.tool === 'draw' || s.tool === 'highlight') s.pts.push(p);
            redraw(page, s);
        });
        const finish = () => {
            const s = state.drawing;
            state.drawing = null;
            if (!s) return;
            const moved = Math.abs(s.x2 - s.x1) + Math.abs(s.y2 - s.y1) > 2 || s.pts.length > 2;
            if (moved) addStroke(page, s); else redraw(page);
        };
        ink.addEventListener('pointerup', finish);
        ink.addEventListener('pointercancel', finish);
    }

    function addStroke(page, stroke) {
        page.strokes.push(stroke);
        state.history.push(page);
        redraw(page);
    }

    function redraw(page, preview) {
        const ctx = page.ink.getContext('2d');
        ctx.clearRect(0, 0, page.ink.width, page.ink.height);
        [...page.strokes, ...(preview ? [preview] : [])].forEach(s => paint(ctx, s));
    }

    function paint(ctx, s) {
        ctx.save();
        ctx.strokeStyle = s.color; ctx.fillStyle = s.color; ctx.lineWidth = s.size;
        ctx.lineCap = 'round'; ctx.lineJoin = 'round';
        if (s.tool === 'highlight') ctx.globalAlpha = 0.28;
        if (s.tool === 'draw' || s.tool === 'highlight') {
            ctx.beginPath();
            s.pts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y));
            ctx.stroke();
        } else if (s.tool === 'line' || s.tool === 'arrow') {
            ctx.beginPath(); ctx.moveTo(s.x1, s.y1); ctx.lineTo(s.x2, s.y2); ctx.stroke();
            if (s.tool === 'arrow') {
                const angle = Math.atan2(s.y2 - s.y1, s.x2 - s.x1), head = 6 * s.size;
                ctx.beginPath();
                ctx.moveTo(s.x2, s.y2);
                ctx.lineTo(s.x2 - head * Math.cos(angle - Math.PI / 6), s.y2 - head * Math.sin(angle - Math.PI / 6));
                ctx.lineTo(s.x2 - head * Math.cos(angle + Math.PI / 6), s.y2 - head * Math.sin(angle + Math.PI / 6));
                ctx.closePath(); ctx.fill();
            }
        } else if (s.tool === 'rect') {
            ctx.strokeRect(s.x1, s.y1, s.x2 - s.x1, s.y2 - s.y1);
        } else if (s.tool === 'text') {
            const fontSize = 14 * RENDER_SCALE;
            ctx.font = `700 ${fontSize}px Inter, Arial, sans-serif`;
            const w = ctx.measureText(s.text).width, pad = 6;
            ctx.fillStyle = 'rgba(255,255,255,0.92)';
            ctx.fillRect(s.x1 - pad, s.y1 - fontSize - pad / 2, w + pad * 2, fontSize + pad * 1.5);
            ctx.lineWidth = 1.5; ctx.strokeRect(s.x1 - pad, s.y1 - fontSize - pad / 2, w + pad * 2, fontSize + pad * 1.5);
            ctx.fillStyle = s.color; ctx.fillText(s.text, s.x1, s.y1);
        }
        ctx.restore();
    }

    // ---- Lưu: có nét vẽ thì gửi kèm mọi trang (bài + nét chấm) dạng JPEG; không có thì gửi form bình thường ----
    form.addEventListener('submit', async event => {
        if (!hasStrokes()) return;
        event.preventDefault();
        if (!form.reportValidity()) return;
        const button = form.querySelector('button:not([type=button])');
        button.disabled = true;
        showStatus('Đang ghép bài đã chấm...');
        try {
            const data = new FormData(form);
            data.delete('RemoveAnnotation');
            for (let i = 0; i < state.pages.length; i++) {
                data.append('annotatedPages', await pageImage(state.pages[i]), `trang-${i + 1}.jpg`);
            }
            const response = await fetch(form.action, { method: 'POST', body: data, credentials: 'same-origin' });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            form.dataset.submitting = '1';
            window.location.href = response.url;
        } catch (error) {
            console.error(error);
            button.disabled = false;
            showStatus('Không lưu được bài đã chấm, hãy thử lại.', true);
        }
    });

    function pageImage(page) {
        const merged = document.createElement('canvas');
        merged.width = page.paper.width;
        merged.height = page.paper.height;
        const ctx = merged.getContext('2d');
        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, merged.width, merged.height);
        ctx.drawImage(page.paper, 0, 0);
        ctx.drawImage(page.ink, 0, 0);
        return new Promise((resolve, reject) =>
            merged.toBlob(blob => blob ? resolve(blob) : reject(new Error('toBlob')), 'image/jpeg', 0.85));
    }

    function showStatus(text, isError) {
        saveStatus.textContent = text;
        saveStatus.classList.remove('hidden');
        saveStatus.classList.toggle('text-rose-600', !!isError);
    }

    window.addEventListener('beforeunload', e => {
        if (hasStrokes() && !form.dataset.submitting) { e.preventDefault(); }
    });

    load(root.dataset.gradedUrl ? 'graded' : 'original');
}
