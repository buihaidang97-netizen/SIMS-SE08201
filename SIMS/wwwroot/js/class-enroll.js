// Khối "Xếp sinh viên vào lớp" trên trang Chi tiết lớp (HIẾU).
// - Gõ từ khóa → tự tìm sau 300ms; đổi ngành → lọc ngay. Gọi lại chính trang chi tiết (?q=&major=) bằng fetch rồi
//   chỉ thay danh sách SV [data-enroll-list] và "N SV khả dụng" – không tải lại trang, ô tìm không mất focus.
// - SV đã tick được nhớ qua các lần tìm: SV không còn trong kết quả vẫn được gửi bằng input ẩn khi bấm "Xếp vào lớp".
(function () {
    const filter = document.getElementById('enrollFilter');
    const form = document.getElementById('enrollForm');
    if (!filter || !form) return;
    const search = document.getElementById('enrollSearch');
    const major = document.getElementById('enrollMajor');
    const all = document.getElementById('enrollSelectAll');
    const kept = form.querySelector('[data-enroll-kept]');
    const selectedLabel = form.querySelector('[data-enroll-selected]');
    const loading = filter.querySelector('[data-enroll-loading]');
    const selected = new Set();
    let timer = 0;
    let controller = null;

    function boxes() { return [...form.querySelectorAll('.enroll-chk')]; }

    // Đồng bộ ô tick, "Chọn tất cả", input ẩn cho SV đã chọn nằm ngoài kết quả và dòng "Đã chọn N SV".
    function sync() {
        const visible = boxes();
        visible.forEach(function (b) { b.checked = selected.has(b.value); });
        all.disabled = visible.length === 0;
        all.checked = visible.length > 0 && visible.every(function (b) { return b.checked; });
        const shown = new Set(visible.map(function (b) { return b.value; }));
        kept.replaceChildren(...[...selected].filter(function (id) { return !shown.has(id); }).map(function (id) {
            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = 'userIds';
            input.value = id;
            return input;
        }));
        selectedLabel.textContent = 'Đã chọn ' + selected.size + ' SV';
        selectedLabel.classList.toggle('hidden', selected.size === 0);
    }

    function bindBoxes() {
        boxes().forEach(function (b) {
            b.addEventListener('change', function () {
                if (b.checked) selected.add(b.value); else selected.delete(b.value);
                sync();
            });
        });
    }

    async function apply() {
        clearTimeout(timer);
        if (!window.fetch || !window.DOMParser) { filter.submit(); return; }
        if (controller) controller.abort(); // bỏ yêu cầu cũ khi người dùng gõ tiếp
        controller = new AbortController();
        const params = new URLSearchParams();
        const q = search.value.trim();
        if (q) params.set('q', q);
        params.set('major', major.value);
        const url = filter.action.split('?')[0] + '?' + params.toString();
        loading.classList.remove('hidden');
        try {
            const response = await fetch(url, { headers: { 'X-Requested-With': 'fetch' }, signal: controller.signal });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            ['[data-enroll-list]', '[data-enroll-total]'].forEach(function (selector) {
                const next = doc.querySelector(selector);
                const current = document.querySelector(selector);
                if (next && current) current.replaceWith(next);
            });
            // Sau khi xếp lớp, server quay về trang với đúng bộ lọc này.
            form.querySelector('input[type=hidden][name=q]').value = q;
            form.querySelector('input[type=hidden][name=major]').value = major.value;
            bindBoxes();
            sync();
            history.replaceState(null, '', url);
        } catch (error) {
            if (error.name !== 'AbortError') window.location.href = url; // lỗi mạng: tải trang thường
        } finally {
            loading.classList.add('hidden');
        }
    }

    search.addEventListener('input', function () {
        clearTimeout(timer);
        timer = setTimeout(apply, 300);
    });
    major.addEventListener('change', apply);
    filter.addEventListener('submit', function (e) { e.preventDefault(); apply(); });

    all.addEventListener('change', function () {
        boxes().forEach(function (b) { if (all.checked) selected.add(b.value); else selected.delete(b.value); });
        sync();
    });
    form.addEventListener('submit', function (e) {
        if (selected.size === 0) {
            e.preventDefault();
            alert('Chọn ít nhất 1 sinh viên để xếp vào lớp');
        }
    });

    boxes().forEach(function (b) { if (b.checked) selected.add(b.value); }); // trình duyệt khôi phục ô đã tick
    bindBoxes();
    sync();
})();
