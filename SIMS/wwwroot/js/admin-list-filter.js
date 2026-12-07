// Trang danh sách Admin (Chuyên ngành / Môn học / Lớp học) – tìm tự chạy khi gõ, select + bộ lọc nhanh lọc ngay (HIẾU).
// Lọc do Service làm: gọi lại chính trang với query của form bằng fetch rồi chỉ thay các vùng [data-list-results],
// [data-list-chips], [data-list-total] – ô tìm giữ nguyên, không mất focus. Không có JS thì form GET + link chip vẫn chạy.
(function () {
    const form = document.querySelector('form[data-list-filter]');
    if (!form || !window.fetch || !window.DOMParser) return;
    const search = form.querySelector('input[type=search]');
    const filter = form.querySelector('[data-list-filter-value]');
    const loading = form.querySelector('[data-list-loading]');
    let timer = 0;
    let controller = null;

    function icons() { if (window.lucide) lucide.createIcons(); }

    function url() {
        const params = new URLSearchParams();
        new FormData(form).forEach(function (value, key) {
            value = String(value).trim();
            if (value && key !== '__RequestVerificationToken') params.set(key, value);
        });
        const qs = params.toString();
        return form.action.split('?')[0] + (qs ? '?' + qs : '');
    }

    async function apply() {
        clearTimeout(timer);
        if (controller) controller.abort(); // bỏ yêu cầu cũ khi người dùng gõ tiếp
        controller = new AbortController();
        const target = url();
        if (loading) loading.classList.remove('hidden');
        try {
            const response = await fetch(target, { headers: { 'X-Requested-With': 'fetch' }, signal: controller.signal });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            ['[data-list-results]', '[data-list-chips]', '[data-list-total]'].forEach(function (selector) {
                const next = doc.querySelector(selector);
                const current = document.querySelector(selector);
                if (next && current) current.replaceWith(next);
            });
            bindChips();
            icons();
            history.replaceState(null, '', target);
        } catch (error) {
            if (error.name !== 'AbortError') window.location.href = target; // lỗi mạng: tải trang thường
        } finally {
            if (loading) loading.classList.add('hidden');
        }
    }

    function bindChips() {
        form.querySelectorAll('[data-list-chip]').forEach(function (chip) {
            chip.addEventListener('click', function (event) {
                event.preventDefault();
                filter.value = chip.dataset.listChip;
                apply();
            });
        });
    }

    if (search) search.addEventListener('input', function () {
        clearTimeout(timer);
        timer = setTimeout(apply, 300);
    });
    form.querySelectorAll('select').forEach(function (select) { select.addEventListener('change', apply); });
    form.addEventListener('submit', function (event) { event.preventDefault(); apply(); });
    const reset = form.querySelector('[data-list-reset]');
    if (reset) reset.addEventListener('click', function (event) {
        event.preventDefault();
        if (search) search.value = '';
        form.querySelectorAll('select').forEach(function (select) { select.selectedIndex = 0; });
        filter.value = '';
        apply();
        if (search) search.focus();
    });
    bindChips();
})();
