// Lớp phụ trách – tìm kiếm tự chạy khi gõ + bộ lọc nhanh (HIẾU).
// Lọc vẫn do server (TeacherClassService) làm: gọi lại /TeacherClass?q=&major=&filter= bằng fetch rồi chỉ thay
// lưới thẻ [data-tc-results] và số đếm bộ lọc nhanh [data-tc-chips] – ô tìm kiếm giữ nguyên, không mất focus.
(function () {
    const form = document.getElementById('teacherClassFilter');
    if (!form) return;
    const search = document.getElementById('tcSearch');
    const major = document.getElementById('tcMajor');
    const filter = document.getElementById('tcFilter');
    const loading = form.querySelector('[data-tc-loading]');
    let timer = 0;
    let controller = null;

    function icons() { if (window.lucide) lucide.createIcons(); }

    function query() {
        const params = new URLSearchParams();
        const q = search.value.trim();
        if (q) params.set('q', q);
        if (major.value) params.set('major', major.value);
        if (filter.value) params.set('filter', filter.value);
        return params.toString();
    }

    async function apply() {
        clearTimeout(timer);
        if (controller) controller.abort(); // bỏ yêu cầu cũ khi người dùng gõ tiếp
        controller = new AbortController();
        const qs = query();
        const url = form.action.split('?')[0] + (qs ? '?' + qs : '');
        loading.classList.remove('hidden');
        try {
            const response = await fetch(url, { headers: { 'X-Requested-With': 'fetch' }, signal: controller.signal });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            ['[data-tc-results]', '[data-tc-chips]'].forEach(function (selector) {
                const next = doc.querySelector(selector);
                const current = document.querySelector(selector);
                if (next && current) current.replaceWith(next);
            });
            bindChips();
            icons();
            history.replaceState(null, '', url);
        } catch (error) {
            if (error.name !== 'AbortError') window.location.href = url; // lỗi mạng: tải trang thường
        } finally {
            loading.classList.add('hidden');
        }
    }

    function bindChips() {
        form.querySelectorAll('[data-tc-chip]').forEach(function (chip) {
            chip.addEventListener('click', function (event) {
                event.preventDefault();
                filter.value = chip.dataset.tcChip;
                apply();
            });
        });
    }

    search.addEventListener('input', function () {
        clearTimeout(timer);
        timer = setTimeout(apply, 300);
    });
    major.addEventListener('change', apply);
    form.addEventListener('submit', function (event) { event.preventDefault(); apply(); });
    form.querySelector('[data-tc-reset]').addEventListener('click', function (event) {
        event.preventDefault();
        search.value = '';
        major.value = '';
        filter.value = '';
        apply();
        search.focus();
    });
    bindChips();
    icons();
})();
