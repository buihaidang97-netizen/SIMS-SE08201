(() => {
    const clock = document.querySelector('[data-vietnam-clock]');
    if (clock) {
        const format = new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', hour12: false });
        const tick = () => { clock.textContent = format.format(new Date()); };
        tick();
        window.setInterval(tick, 30000);
    }
    const year = document.getElementById('schedule-year');
    const week = document.getElementById('schedule-week');
    if (year && week) {
        const submit = week.form.querySelector('[data-week-submit]');
        if (submit) submit.hidden = true;
        year.addEventListener('change', () => {
            const first = [...week.options].find(option => option.dataset.year === year.value);
            if (first) week.value = first.value;
            week.form.requestSubmit();
        });
        week.addEventListener('change', () => {
            year.value = week.selectedOptions[0].dataset.year;
            week.form.requestSubmit();
        });
    }
    document.querySelectorAll('[data-auto-filter]').forEach(select => {
        select.addEventListener('change', () => select.form.requestSubmit());
    });
})();
