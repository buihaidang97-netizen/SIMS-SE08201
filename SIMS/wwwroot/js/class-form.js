// Form lớp học (HIẾU): lọc Môn theo Ngành và thời khóa biểu chọn lịch.
// Trình duyệt chỉ XEM TRƯỚC lịch; server sinh lại buổi từ các ô đã chọn (ClassScheduleGenerator) và kiểm tra trùng.
(function () {
    'use strict';
    const form = document.getElementById('classForm');
    if (!form) return;
    const $ = (sel) => form.querySelector(sel);

    // ---------- 1. Chọn Ngành trước, Môn chỉ hiện các môn của ngành đó ----------
    const major = $('#MajorId');
    const subject = $('#SubjectId');

    function filterSubjects() {
        const majorId = major.value;
        let keepSelected = false;
        for (const option of subject.options) {
            if (!option.dataset.major) continue; // dòng "— Chọn môn học —"
            const match = option.dataset.major === majorId;
            option.hidden = !match;
            option.disabled = !match;
            if (match && option.selected) keepSelected = true;
        }
        if (!keepSelected) subject.value = '0';
        subject.disabled = !majorId || majorId === '0';
    }
    if (major && subject) {
        major.addEventListener('change', filterSubjects);
        filterSubjects();
        // Ô bị khóa không được gửi đi: mở lại ngay trước khi submit.
        form.addEventListener('submit', () => { subject.disabled = false; });
    }

    const room = $('#RoomId');

    // ---------- 2. Thời khóa biểu ----------
    const tt = document.getElementById('timetable');
    if (!tt) return;

    const DAY_MS = 864e5;
    const COLUMN_DAYS = [1, 2, 3, 4, 5, 6, 0];            // Thứ 2 → Chủ nhật (giá trị = DayOfWeek của C#)
    const COLUMN_LABELS = ['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'CN'];
    const MAX_BUSY_WEEKS = 57;                              // server giới hạn 400 ngày

    const slots = JSON.parse(tt.dataset.slots || '[]');
    const busyUrl = tt.dataset.busyUrl;
    const startInput = $('#StartDate');
    const totalInput = $('#TotalSessions');
    const teacher = $('#TeacherId');
    const submit = document.getElementById('classSubmit');
    const ui = {
        head: tt.querySelector('[data-tt-head]'),
        body: tt.querySelector('[data-tt-body]'),
        week: tt.querySelector('[data-tt-week]'),
        prev: tt.querySelector('[data-tt-prev]'),
        next: tt.querySelector('[data-tt-next]'),
        summary: tt.querySelector('[data-tt-summary]'),
        conflict: tt.querySelector('[data-tt-conflict]'),
        list: tt.querySelector('[data-tt-list]'),
        inputs: tt.querySelector('[data-tt-inputs]'),
        wrap: tt.querySelector('[data-tt-wrap]'),
        mask: tt.querySelector('[data-tt-mask]'),
        maskLabel: tt.querySelector('[data-tt-mask-label]')
    };

    const picks = new Set(JSON.parse(tt.dataset.picks || '[]').map((p) => `${p.day}-${p.slot}`));
    let busy = new Map();   // "yyyy-MM-dd|ca" → { classCode, reason }
    let conflictCount = 0;  // số buổi đang trùng lịch (để hỏi xác nhận khi bấm Mở lớp học)
    let week = 0;
    let busyRequest = 0;

    const pad = (n) => String(n).padStart(2, '0');
    const iso = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
    const vn = (d) => `${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`;
    const addDays = (d, n) => { const r = new Date(d); r.setDate(r.getDate() + n); return r; };
    const mondayOf = (d) => addDays(d, -((d.getDay() + 6) % 7));
    const parseDate = (v) => { if (!v) return null; const [y, m, d] = v.split('-').map(Number); return new Date(y, m - 1, d); };
    const total = () => Number(totalInput?.value || 0);
    const slotOf = (n) => slots.find((s) => s.n === n);

    // Cùng thuật toán với ClassScheduleGenerator.Generate (C#).
    function generate(start, count) {
        if (!start || !(count >= 1) || picks.size === 0) return [];
        const byDay = new Map();
        for (const key of picks) {
            const [day, slot] = key.split('-').map(Number);
            if (!byDay.has(day)) byDay.set(day, []);
            byDay.get(day).push(slot);
        }
        byDay.forEach((list) => list.sort((a, b) => a - b));

        const sessions = [];
        for (let d = new Date(start), guard = 0; sessions.length < count && guard < 3000; d = addDays(d, 1), guard++) {
            for (const slot of byDay.get(d.getDay()) || []) {
                sessions.push({ date: new Date(d), slot });
                if (sessions.length === count) break;
            }
        }
        return sessions;
    }

    async function loadBusy() {
        const start = parseDate(startInput?.value);
        const roomId = room?.value;
        const teacherId = teacher?.value;
        const request = ++busyRequest;
        if (!start || !(total() >= 1) || (!roomId && !teacherId)) {
            busy = new Map();
            render();
            return;
        }
        const from = mondayOf(start);
        const to = addDays(from, Math.min(total(), MAX_BUSY_WEEKS) * 7 - 1);
        const query = new URLSearchParams({ from: iso(from), to: iso(to) });
        if (roomId) query.set('roomId', roomId);
        if (teacherId) query.set('teacherId', teacherId);
        try {
            const response = await fetch(`${busyUrl}?${query}`, { headers: { Accept: 'application/json' } });
            if (!response.ok || request !== busyRequest) return;
            const data = await response.json();
            busy = new Map(data.map((b) => [`${b.date}|${b.slot}`, b]));
        } catch {
            busy = new Map(); // không tải được thì vẫn cho xếp, server sẽ kiểm tra trùng khi lưu
        }
        render();
    }

    function render() {
        const start = parseDate(startInput?.value);
        const count = total();
        writeInputs();
        if (!start || !(count >= 1)) {
            ui.head.innerHTML = '';
            ui.body.innerHTML = '<tr><td class="p-6 text-center text-slate-400">Nhập ngày bắt đầu và tổng số buổi để hiện thời khóa biểu.</td></tr>';
            ui.week.textContent = 'Tuần –';
            ui.prev.disabled = ui.next.disabled = true;
            updateSummary([], count, 0);
            return;
        }

        const sessions = generate(start, count);
        const sessionNumber = new Map(sessions.map((s, i) => [`${iso(s.date)}|${s.slot}`, i + 1]));
        const firstMonday = mondayOf(start);
        const last = sessions.length ? sessions[sessions.length - 1].date : start;
        const weekCount = Math.max(1, Math.round((mondayOf(last) - firstMonday) / (7 * DAY_MS)) + 1);
        week = Math.min(Math.max(week, 0), weekCount - 1);
        const weekStart = addDays(firstMonday, week * 7);

        ui.week.textContent = `Tuần ${week + 1}/${weekCount}`;
        ui.prev.disabled = week === 0;
        ui.next.disabled = week >= weekCount - 1;

        ui.head.innerHTML = '<tr><th class="w-20 p-1 text-left text-slate-400">Ca</th>' + COLUMN_LABELS.map((label, i) =>
            `<th class="p-1 text-center font-semibold text-slate-600">${label}<div class="font-normal text-slate-400">${vn(addDays(weekStart, i)).slice(0, 5)}</div></th>`).join('') + '</tr>';

        ui.body.innerHTML = slots.map((slot) => {
            const cells = COLUMN_DAYS.map((day, i) => {
                const date = addDays(weekStart, i);
                const key = `${iso(date)}|${slot.n}`;
                const taken = busy.get(key);
                const number = sessionNumber.get(key);
                const picked = picks.has(`${day}-${slot.n}`);
                const beforeStart = date < start;
                let css = 'h-10 rounded-lg border text-center align-middle text-[11px] leading-tight ';
                let text = '';
                let clickable = !taken && !beforeStart;
                if (beforeStart) {
                    css += 'border-slate-100 bg-slate-50';
                } else if (taken && number) {
                    css += 'border-rose-500 bg-rose-500 font-semibold text-white';
                    text = `Buổi ${number}<br>trùng ${taken.classCode}`;
                    clickable = true; // cho phép bấm để bỏ chọn ô gây trùng
                } else if (taken) {
                    css += 'border-slate-300 bg-slate-200 text-slate-600';
                    text = `${taken.classCode}<br><span class="text-[10px]">${taken.reason.toLowerCase()}</span>`;
                } else if (number) {
                    css += 'border-emerald-500 bg-emerald-500 font-semibold text-white cursor-pointer';
                    text = `Buổi ${number}`;
                } else if (picked) {
                    css += 'border-dashed border-emerald-400 bg-emerald-50 cursor-pointer';
                } else {
                    css += 'border-dashed border-slate-200 bg-white cursor-pointer hover:bg-emerald-50';
                }
                const data = clickable ? `data-day="${day}" data-slot="${slot.n}"` : '';
                return `<td class="${css}" ${data} title="${COLUMN_LABELS[i]} ${vn(date)} · ${slot.label}">${text}</td>`;
            }).join('');
            return `<tr><th class="p-1 text-left font-semibold text-slate-600">${slot.label}<div class="font-normal text-slate-400">${slot.start}</div></th>${cells}</tr>`;
        }).join('');

        drawStartMarker(weekStart, start);
        const conflicts = sessions.filter((s) => busy.has(`${iso(s.date)}|${s.slot}`)).length;
        updateSummary(sessions, count, conflicts);
    }

    // Màn xám mờ phủ các cột ngày trước ngày bắt đầu + vạch đỏ dọc liền mạch ở mép cột ngày bắt đầu.
    function drawStartMarker(weekStart, start) {
        const column = start ? Math.round((start - weekStart) / DAY_MS) : -1; // 0 = Thứ 2 … 6 = CN
        const headCells = ui.head.querySelectorAll('th');
        if (column <= 0 || column > 6 || headCells.length < 8) {
            ui.mask.classList.add('hidden');
            return;
        }
        const wrapRect = ui.wrap.getBoundingClientRect();
        const firstDay = headCells[1].getBoundingClientRect();
        const startDay = headCells[1 + column].getBoundingClientRect();
        const tableRect = ui.body.closest('table').getBoundingClientRect();
        const left = firstDay.left - wrapRect.left + ui.wrap.scrollLeft;
        ui.mask.style.left = `${left}px`;
        ui.mask.style.width = `${startDay.left - firstDay.left - 2}px`;
        ui.mask.style.top = `${tableRect.top - wrapRect.top}px`;
        ui.mask.style.height = `${tableRect.height}px`;
        ui.maskLabel.textContent = `Bắt đầu ${vn(start).slice(0, 5)}`;
        ui.mask.classList.remove('hidden');
    }

    function updateSummary(sessions, count, conflicts) {
        if (sessions.length === 0) {
            ui.summary.textContent = picks.size === 0 ? 'Chưa chọn ô nào.' : 'Chưa xếp được buổi nào.';
            ui.list.innerHTML = '';
        } else {
            const end = sessions[sessions.length - 1].date;
            ui.summary.textContent = `Đã xếp ${sessions.length}/${count} buổi · Kết thúc ${vn(end)}`;
            const roomName = room?.selectedOptions[0]?.value ? room.selectedOptions[0].textContent.split(' · ')[0] : '—';
            ui.list.innerHTML = sessions.map((s, i) => {
                const slot = slotOf(s.slot);
                const conflict = busy.has(`${iso(s.date)}|${s.slot}`);
                return `<tr class="${conflict ? 'bg-rose-50 text-rose-700' : ''}">`
                    + `<td class="px-3 py-1.5 font-semibold">${i + 1}</td>`
                    + `<td class="px-3 py-1.5">${COLUMN_LABELS[COLUMN_DAYS.indexOf(s.date.getDay())]}</td>`
                    + `<td class="px-3 py-1.5">${vn(s.date)}</td>`
                    + `<td class="px-3 py-1.5">Ca ${s.slot}</td>`
                    + `<td class="px-3 py-1.5">${slot ? `${slot.start}–${slot.end}` : ''}</td>`
                    + `<td class="px-3 py-1.5">${roomName}</td></tr>`;
            }).join('');
        }
        conflictCount = conflicts;
        ui.conflict.classList.toggle('hidden', conflicts === 0);
        ui.conflict.textContent = conflicts ? `Có ${conflicts} buổi trùng lịch – vẫn tạo được sau khi xác nhận, hoặc bấm lại ô đỏ / đổi phòng, giảng viên.` : '';
        if (submit) submit.disabled = sessions.length < count || count < 1;
    }

    function writeInputs() {
        ui.inputs.innerHTML = [...picks].map((key, i) => {
            const [day, slot] = key.split('-');
            return `<input type="hidden" name="Picks[${i}].Day" value="${day}"><input type="hidden" name="Picks[${i}].SlotNumber" value="${slot}">`;
        }).join('');
    }

    ui.body.addEventListener('click', (event) => {
        const cell = event.target.closest('td[data-day]');
        if (!cell) return;
        const key = `${cell.dataset.day}-${cell.dataset.slot}`;
        if (picks.has(key)) picks.delete(key); else picks.add(key);
        render();
    });
    // Trùng lịch không chặn: hỏi người dùng xác nhận vẫn tạo lớp (server ghi nhận qua ConfirmConflicts).
    form.addEventListener('submit', (event) => {
        if (conflictCount === 0 || event.submitter?.name === 'ConfirmConflicts' || form.querySelector('input[name="ConfirmConflicts"]')) return;
        event.preventDefault();
        if (!window.confirm(`Lịch có ${conflictCount} buổi trùng phòng hoặc trùng giảng viên.\nBạn vẫn muốn tạo lớp?`)) return;
        form.insertAdjacentHTML('beforeend', '<input type="hidden" name="ConfirmConflicts" value="true">');
        if (subject) subject.disabled = false;
        form.submit();
    });

    window.addEventListener('resize', () => render());
    ui.prev.addEventListener('click', () => { week--; render(); });
    ui.next.addEventListener('click', () => { week++; render(); });
    startInput?.addEventListener('change', () => { week = 0; loadBusy(); });
    totalInput?.addEventListener('input', () => { loadBusy(); });
    room?.addEventListener('change', loadBusy);
    teacher?.addEventListener('change', loadBusy);

    loadBusy();
})();
