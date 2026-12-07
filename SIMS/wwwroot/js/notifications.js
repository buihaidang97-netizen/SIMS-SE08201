(function () {
    'use strict';
    document.querySelectorAll('.notification-read-form').forEach(function (form) {
        form.addEventListener('submit', function () {
            var button = form.querySelector('button[type="submit"]');
            button.disabled = true;
            button.querySelector('[data-button-label]').textContent = button.dataset.busyLabel;
        });
    });
    window.addEventListener('pageshow', function (event) {
        if (event.persisted) window.location.reload();
        else document.querySelector('.notification-search-form')?.reset();
    });
}());
