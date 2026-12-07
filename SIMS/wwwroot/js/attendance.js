(function () {
    'use strict';
    var selection = document.getElementById('attendance-selection');
    if (selection) window.addEventListener('pageshow', function () { selection.reset(); });
    var form = document.getElementById('attendance-form');
    if (!form) return;

    var groups = Array.from(form.querySelectorAll('.attendance-status-group'));
    var submit = form.querySelector('button[type="submit"]');
    var submitLabel = submit.querySelector('[data-submit-label]');
    var markAll = form.querySelector('[data-mark-all]');
    var unsaved = form.querySelector('.attendance-unsaved');
    var dirty = false;

    function markDirty() {
        dirty = true;
        unsaved.hidden = false;
        var feedback = form.querySelector('.attendance-feedback');
        if (feedback) feedback.hidden = true;
    }

    function updateTotals() {
        var counts = { P: 0, A: 0, L: 0, unmarked: 0 };
        groups.forEach(function (group) {
            var selected = group.querySelector('.attendance-status:checked');
            counts[selected ? selected.value : 'unmarked']++;
        });
        form.querySelectorAll('[data-total]').forEach(function (item) {
            item.textContent = counts[item.dataset.total];
        });
        document.getElementById('attendance-progress').textContent = counts.unmarked
            ? 'Còn ' + counts.unmarked + ' sinh viên chưa chọn trạng thái.'
            : 'Đã chọn đủ trạng thái cho ' + groups.length + ' sinh viên.';
    }

    form.querySelectorAll('.attendance-status').forEach(function (radio) {
        radio.addEventListener('change', function () {
            markDirty();
            updateTotals();
        });
    });
    form.querySelectorAll('.attendance-note').forEach(function (note) {
        note.addEventListener('input', markDirty);
    });
    markAll.hidden = false;
    markAll.addEventListener('click', function () {
        groups.forEach(function (group) {
            group.querySelector('.attendance-status[value="P"]').checked = true;
        });
        markDirty();
        updateTotals();
    });

    document.querySelectorAll('[data-attendance-navigation]').forEach(function (link) {
        link.addEventListener('click', function (event) {
            if (dirty && !window.confirm('Bạn có thay đổi chưa lưu. Chuyển trang sẽ bỏ các lựa chọn này.')) {
                event.preventDefault();
            } else {
                dirty = false;
            }
        });
    });
    form.addEventListener('submit', function () {
        dirty = false;
        submit.disabled = true;
        markAll.disabled = true;
        submitLabel.textContent = submit.dataset.busyLabel;
    });
    window.addEventListener('beforeunload', function (event) {
        if (!dirty) return;
        event.preventDefault();
        event.returnValue = '';
    });
    window.addEventListener('pageshow', function () {
        submit.disabled = false;
        markAll.disabled = false;
        submitLabel.textContent = submit.dataset.idleLabel;
        unsaved.hidden = !dirty;
        updateTotals();
    });
    updateTotals();
}());
