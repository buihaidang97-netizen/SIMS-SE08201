(() => {
    const form = document.getElementById('student-attendance-filter');
    if (!form) return;

    const classroom = form.querySelector('#history-class');
    const submit = form.querySelector('button[type="submit"]');

    // Gửi cả lớp và từ khóa hiện tại để bảng, thống kê và URL cùng một bộ lọc.
    classroom.addEventListener('change', () => form.requestSubmit());
    form.addEventListener('submit', () => {
        form.setAttribute('aria-busy', 'true');
        submit.disabled = true;
    });

    window.addEventListener('pageshow', event => {
        // Trình duyệt có thể phục hồi lựa chọn chưa gửi khi quay lại trang cũ.
        // Khôi phục giá trị render từ server để không lệch với kết quả đang hiển thị.
        if (event.persisted) form.reset();
        form.removeAttribute('aria-busy');
        submit.disabled = false;
    });
})();
