(() => {
    const form = document.querySelector('[data-announcement-form]');
    if (!form) return;
    const audience = form.querySelector('[data-audience]');
    const target = form.querySelector('[data-target]');
    function updateScope() {
        const scope = audience ? audience.value : 'Class';
        target.disabled = scope === 'School';
        target.required = scope !== 'School';
        form.querySelector('[data-target-container]').hidden = scope === 'School';
        [...target.options].forEach(option => {
            if (!option.dataset.scope) return;
            option.hidden = option.dataset.scope !== scope;
            option.disabled = option.hidden;
            if (option.hidden && option.selected) target.value = '';
        });
    }
    audience?.addEventListener('change', updateScope);
    updateScope();
    form.addEventListener('submit', () => {
        const button = form.querySelector('button[type="submit"]');
        button.disabled = true;
        form.querySelector('[data-send-label]').textContent = 'Đang gửi…';
    });
    document.querySelectorAll('[data-delete-announcement]').forEach(deleteForm => {
        deleteForm.addEventListener('submit', event => {
            if (!confirm('Xóa thông báo khỏi danh sách và hộp thư của người nhận?')) event.preventDefault();
        });
    });
    window.addEventListener('pageshow', event => {
        if (event.persisted) location.reload();
        else document.querySelector('.announcement-filter')?.reset();
    });
})();
