// Lớp phụ trách – điểm danh ngay trong trang chi tiết (HIẾU).
// Chọn Có mặt/Muộn/Vắng + ghi chú chỉ đổi trên trình duyệt (không tải lại trang); mọi thay đổi được gom lại
// và chỉ gửi 1 lần khi bấm "Lưu điểm danh". Server lưu qua IAttendanceService của Ngọc rồi trả lại partial
// _Board đã làm mới để thay vào trang. Đổi buổi cũng nạp _Board bằng fetch.
(function () {
    const board = document.getElementById('board');
    const saveButton = document.getElementById('saveAttendance');
    const saveLabel = saveButton && saveButton.querySelector('[data-save-label]');
    const errorBox = document.getElementById('boardError');
    if (!board || !saveButton) return;

    let dirtyCount = 0;

    function showError(message) {
        errorBox.textContent = message;
        errorBox.classList.remove('hidden');
        errorBox.classList.add('flex');
    }

    function clearError() {
        errorBox.textContent = '';
        errorBox.classList.add('hidden');
        errorBox.classList.remove('flex');
    }

    function rows() { return board.querySelectorAll('tr[data-row]'); }

    function currentStatus(row) {
        const checked = row.querySelector('input.attendance-status:checked');
        return checked ? checked.value : '';
    }

    function currentNote(row) {
        const note = row.querySelector('input[name$=".Note"]');
        return note ? note.value.trim() : '';
    }

    // Đếm dòng đã đổi so với dữ liệu đang lưu; bật/tắt nút Lưu.
    function refreshState() {
        const root = board.querySelector('[data-board]');
        const canEdit = root && root.dataset.canEdit === 'true';
        let dirty = 0, missing = 0;
        rows().forEach(function (row) {
            const status = currentStatus(row);
            const changed = status !== (row.dataset.originalStatus || '') || currentNote(row) !== (row.dataset.originalNote || '').trim();
            row.classList.toggle('tc-dirty', changed);
            if (changed) dirty++;
            if (!status) missing++;
        });
        dirtyCount = dirty;

        const badge = board.querySelector('[data-dirty-count]');
        if (badge) {
            badge.textContent = dirty > 0 ? dirty + ' thay đổi chưa lưu' + (missing > 0 ? ' · còn ' + missing + ' SV chưa chọn' : '')
                : (missing > 0 ? 'Còn ' + missing + ' SV chưa chọn' : '');
            badge.classList.toggle('hidden', badge.textContent === '');
        }
        saveButton.disabled = !canEdit || dirty === 0 || missing > 0 || rows().length === 0;
        saveButton.title = !canEdit ? 'Buổi này chưa thể điểm danh'
            : missing > 0 ? 'Chọn trạng thái cho tất cả sinh viên trước khi lưu'
            : dirty === 0 ? 'Chưa có thay đổi' : '';
    }

    function scrollToFocus() {
        const list = board.querySelector('[data-session-list]');
        if (!list) return;
        const id = list.dataset.focusId || (board.querySelector('[data-board]') || {}).dataset?.sessionId;
        const row = id && list.querySelector('[data-session-row="' + id + '"]');
        if (row) list.scrollTop = row.offsetTop - (list.clientHeight - row.offsetHeight) / 2; // list là offsetParent (relative)
    }

    function bind() {
        if (window.lucide) lucide.createIcons();
        const form = board.querySelector('#attendanceForm');
        if (form) {
            form.addEventListener('change', refreshState);
            form.addEventListener('input', refreshState);
            form.addEventListener('submit', save);
        }
        const allPresent = board.querySelector('[data-all-present]');
        if (allPresent) allPresent.addEventListener('click', function () {
            rows().forEach(function (row) {
                const p = row.querySelector('input.attendance-status[value="P"]');
                if (p && !p.disabled) p.checked = true;
            });
            refreshState();
        });
        board.querySelectorAll('[data-open-session]').forEach(function (button) {
            button.addEventListener('click', function () { openSession(button.dataset.openSession); });
        });
        refreshState();
        scrollToFocus();
    }

    function replaceBoard(html) {
        board.innerHTML = html;
        bind();
    }

    async function readError(response) {
        try { return (await response.json()).message; } catch { return 'Không thể kết nối máy chủ. Hãy thử lại.'; }
    }

    async function openSession(sessionId) {
        if (dirtyCount > 0 && !confirm('Có ' + dirtyCount + ' thay đổi chưa lưu. Bỏ các thay đổi này và mở buổi khác?')) return;
        clearError();
        const response = await fetch(board.dataset.boardUrl + '?session=' + encodeURIComponent(sessionId), { headers: { 'X-Requested-With': 'fetch' } });
        if (!response.ok) { showError(await readError(response)); return; }
        replaceBoard(await response.text());
        const url = new URL(window.location.href);
        url.searchParams.set('session', sessionId);
        history.replaceState(null, '', url);
    }

    async function save(event) {
        event.preventDefault();
        const form = event.currentTarget;
        if (saveButton.disabled) return;
        clearError();
        saveButton.disabled = true;
        saveLabel.textContent = 'Đang lưu…';
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'fetch' } });
            if (!response.ok) {
                showError(await readError(response));
                refreshState();
                return;
            }
            replaceBoard(await response.text());
        } catch {
            showError('Không thể kết nối máy chủ. Các lựa chọn vẫn được giữ, hãy thử lưu lại.');
            refreshState();
        } finally {
            saveLabel.textContent = 'Lưu điểm danh';
        }
    }

    window.addEventListener('beforeunload', function (event) {
        if (dirtyCount > 0) { event.preventDefault(); event.returnValue = ''; }
    });

    bind();
})();
