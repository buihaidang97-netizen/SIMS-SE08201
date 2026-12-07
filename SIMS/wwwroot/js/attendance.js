(function () {
    'use strict';
    var selection = document.getElementById('attendance-selection');
    if (selection) window.addEventListener('pageshow', function () { selection.reset(); });

    // Trạng thái dùng chung giữa các lần thay phiếu (sau khi lưu bằng fetch).
    var state = { dirty: false };

    window.addEventListener('beforeunload', function (event) {
        if (!state.dirty) return;
        event.preventDefault();
        event.returnValue = '';
    });

    // Phiếu vừa 1 màn hình: chiều cao phiếu = cửa sổ trừ phần phía trên phiếu; nếu cửa sổ vẫn cuộn (lề khung ngoài)
    // thì trừ thêm đúng phần dư. Đo lại sau hiệu ứng vào trang vì transform làm lệch vị trí lúc đang chạy.
    function fitToScreen() {
        var page = document.querySelector('[data-attendance-sheet]');
        if (!page) return;
        var main = page.closest('main');
        var bottom = main ? parseFloat(getComputedStyle(main).paddingBottom) || 0 : 0;
        var top = Math.ceil(page.getBoundingClientRect().top + window.scrollY + Math.min(bottom, 24));
        page.style.setProperty('--attendance-fit-top', top + 'px');
        var overflow = document.scrollingElement.scrollHeight - window.innerHeight;
        if (overflow > 0) page.style.setProperty('--attendance-fit-top', (top + overflow) + 'px');
    }
    document.addEventListener('animationend', fitToScreen, true);
    window.addEventListener('resize', fitToScreen);

    function init() {
        var form = document.getElementById('attendance-form');
        fitToScreen();
        bindNavigation();
        if (!form) return;

        if (form.dataset.locked === 'true') {
            // Buổi chưa tới giờ bắt đầu ca: chỉ xem, không có nút Lưu; chặn cả Enter gửi form.
            state.dirty = false;
            form.addEventListener('submit', function (event) { event.preventDefault(); });
            var progress = document.getElementById('attendance-progress');
            if (progress) progress.textContent = 'Chưa tới giờ học — chỉ xem.';
            return;
        }

        var groups = Array.from(form.querySelectorAll('.attendance-status-group'));
        var submit = document.querySelector('[data-attendance-submit]') || form.querySelector('button[type="submit"]');
        var submitLabel = submit.querySelector('[data-submit-label]');
        var markAll = form.querySelector('[data-mark-all]');
        var unsaved = form.querySelector('.attendance-unsaved');
        var rows = Array.from(form.querySelectorAll('.attendance-table tbody tr'));
        state.dirty = false;

        // Ghi nhớ giá trị đang lưu để biết dòng nào đã đổi (gom các thay đổi tới khi bấm Lưu).
        rows.forEach(function (row) {
            var checked = row.querySelector('.attendance-status:checked');
            var note = row.querySelector('.attendance-note');
            row.dataset.originalStatus = checked ? checked.value : '';
            row.dataset.originalNote = note ? note.value.trim() : '';
        });

        function refresh() {
            var counts = { P: 0, A: 0, L: 0, unmarked: 0 };
            groups.forEach(function (group) {
                var selected = group.querySelector('.attendance-status:checked');
                counts[selected ? selected.value : 'unmarked']++;
            });
            form.querySelectorAll('[data-total]').forEach(function (item) {
                item.textContent = counts[item.dataset.total];
            });
            var changed = 0;
            rows.forEach(function (row) {
                var checked = row.querySelector('.attendance-status:checked');
                var note = row.querySelector('.attendance-note');
                var isChanged = (checked ? checked.value : '') !== row.dataset.originalStatus
                    || (note ? note.value.trim() : '') !== row.dataset.originalNote;
                row.classList.toggle('attendance-row-dirty', isChanged);
                if (isChanged) changed++;
            });
            state.dirty = changed > 0;
            unsaved.hidden = !state.dirty;
            unsaved.textContent = changed + ' thay đổi chưa lưu';
            document.getElementById('attendance-progress').textContent = counts.unmarked
                ? 'Còn ' + counts.unmarked + ' sinh viên chưa chọn trạng thái.'
                : 'Đã chọn đủ trạng thái cho ' + groups.length + ' sinh viên.';
            if (state.dirty) {
                var feedback = form.querySelector('.attendance-feedback');
                if (feedback) feedback.hidden = true;
            }
        }

        form.addEventListener('change', refresh);
        form.addEventListener('input', refresh);
        markAll.hidden = false;
        markAll.addEventListener('click', function () {
            groups.forEach(function (group) {
                group.querySelector('.attendance-status[value="P"]').checked = true;
            });
            refresh();
        });

        function setBusy(busy) {
            submit.disabled = busy;
            markAll.disabled = busy;
            submitLabel.textContent = busy ? submit.dataset.busyLabel : submit.dataset.idleLabel;
        }

        // Buổi đã điểm danh trước đó: hỏi xác nhận trước khi lưu (lần sửa được ghi nhật ký cho Admin).
        var editMessage = 'Buổi này đã được điểm danh trước đó. Lần chỉnh sửa này sẽ được báo cáo lên Admin. Bạn có đồng ý lưu?';
        var hasSaved = form.dataset.hasSaved === 'true';
        var confirmBox = form.querySelector('[data-edit-confirm]');
        if (confirmBox) {
            confirmBox.querySelector('[data-edit-cancel]').addEventListener('click', function () { confirmBox.close(); });
            confirmBox.querySelector('[data-edit-accept]').addEventListener('click', function () {
                confirmBox.close();
                send();
            });
        }

        form.addEventListener('submit', function (event) {
            if (!window.fetch || !window.DOMParser) { // trình duyệt cũ: gửi form thường
                if (hasSaved && !window.confirm(editMessage)) { event.preventDefault(); return; }
                state.dirty = false; setBusy(true); return;
            }
            event.preventDefault();
            if (!form.reportValidity()) return;
            if (hasSaved) {
                if (confirmBox && typeof confirmBox.showModal === 'function') confirmBox.showModal();
                else if (window.confirm(editMessage)) send();
                return;
            }
            send();
        });

        function send() {
            setBusy(true);
            showError('');
            fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin', headers: { 'X-Requested-With': 'fetch' } })
                .then(function (response) {
                    var type = response.headers.get('Content-Type') || '';
                    if (type.indexOf('text/html') === -1) {
                        return response.json().catch(function () { return {}; }).then(function (problem) {
                            throw new Error(problem.title || 'Không thể lưu điểm danh (HTTP ' + response.status + ').');
                        });
                    }
                    return response.text();
                })
                .then(function (html) {
                    // Thành công (sau redirect) hoặc lỗi kiểm tra: server trả trang mới — thay riêng phiếu, không tải lại trang.
                    var next = new DOMParser().parseFromString(html, 'text/html').querySelector('[data-attendance-sheet]');
                    if (!next) throw new Error('Không đọc được phiếu điểm danh mới. Hãy tải lại trang.');
                    var current = document.querySelector('[data-attendance-sheet]');
                    current.replaceWith(next);
                    if (window.lucide) window.lucide.createIcons();
                    init();
                })
                .catch(function (error) {
                    setBusy(false);
                    showError(error.message || 'Không thể kết nối máy chủ. Các lựa chọn vẫn được giữ, hãy thử lưu lại.');
                });
        }

        window.addEventListener('pageshow', function () {
            setBusy(false);
            refresh();
        });
        setBusy(false);
        refresh();
    }

    function showError(message) {
        var page = document.querySelector('[data-attendance-sheet]');
        if (!page) return;
        var box = page.querySelector('.attendance-sheet-error');
        if (!message) { if (box) box.remove(); return; }
        if (!box) {
            box = document.createElement('div');
            box.className = 'attendance-sheet-error';
            box.setAttribute('role', 'alert');
            page.querySelector('.attendance-heading').insertAdjacentElement('afterend', box);
        }
        box.textContent = message;
    }

    function bindNavigation() {
        document.querySelectorAll('[data-attendance-navigation]').forEach(function (link) {
            if (link.dataset.navigationBound) return;
            link.dataset.navigationBound = 'true';
            link.addEventListener('click', function (event) {
                if (state.dirty && !window.confirm('Bạn có thay đổi chưa lưu. Chuyển trang sẽ bỏ các lựa chọn này.')) {
                    event.preventDefault();
                } else {
                    state.dirty = false;
                }
            });
        });
    }

    init();
}());
