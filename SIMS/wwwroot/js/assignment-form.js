// xử lý form tạo/sửa bài tập: ẩn hiện phần tự luận/trắc nghiệm, thêm/xóa câu hỏi
(function () {
    // lấy form bài tập
    const form = document.getElementById('assignment-form');
    // không có form thì dừng
    if (!form) return;

    // lấy danh sách câu hỏi
    const list = document.getElementById('question-list');
    // lấy dòng "chưa có câu hỏi"
    const empty = document.getElementById('question-empty');
    // lấy khuôn mẫu câu hỏi
    const template = document.getElementById('question-template');

    // lấy loại bài tập đang chọn
    function currentType() {
        // lấy ô chọn loại bài đang được tick
        const checked = form.querySelector('[data-type-radio]:checked');
        // lấy ô ẩn chứa loại bài (khi bị khóa)
        const hidden = form.querySelector('input[type=hidden][name=Type]');
        // trả về loại bài, mặc định là tự luận
        return checked ? checked.value : (hidden ? hidden.value : 'Essay');
    }

    // ẩn hiện phần tự luận hoặc trắc nghiệm theo loại bài
    function toggleSections() {
        // kiểm tra có phải bài trắc nghiệm
        const isQuiz = currentType() === 'Quiz';
        // hiện phần câu hỏi khi là trắc nghiệm
        form.querySelectorAll('[data-quiz-only]').forEach(el => el.classList.toggle('hidden', !isQuiz));
        // hiện phần file đề khi là tự luận
        form.querySelectorAll('[data-essay-only]').forEach(el => el.classList.toggle('hidden', isQuiz));
    }

    // ẩn hiện ô đáp án theo loại câu hỏi
    function applyQuestionType(card) {
        // lấy ô chọn loại câu hỏi
        const select = card.querySelector('[data-question-type]');
        // kiểm tra có phải câu điền khuyết
        const isBlank = select && select.value === 'fill_blank';
        // ẩn 4 phương án A-D khi là câu điền khuyết
        card.querySelectorAll('[data-choice-only]').forEach(el => el.classList.toggle('hidden', isBlank));
        // hiện ô đáp án chữ khi là câu điền khuyết
        card.querySelectorAll('[data-blank-only]').forEach(el => el.classList.toggle('hidden', !isBlank));
    }

    // đánh lại số thứ tự các câu hỏi
    function renumber() {
        // không có danh sách thì dừng
        if (!list) return;
        // lấy tất cả câu hỏi
        const cards = list.querySelectorAll('[data-question]');
        // duyệt từng câu hỏi
        cards.forEach((card, index) => {
            // hiển thị số thứ tự câu hỏi
            card.querySelector('[data-question-number]').textContent = index + 1;
            // duyệt các ô nhập của câu hỏi
            card.querySelectorAll('[name^="Questions["]').forEach(input => {
                // đổi tên ô nhập theo số thứ tự mới
                input.name = input.name.replace(/^Questions\[[^\]]+\]/, `Questions[${index}]`);
            });
        });
        // hiện dòng "chưa có câu hỏi" khi danh sách trống
        if (empty) empty.classList.toggle('hidden', cards.length > 0);
    }

    // thêm câu hỏi mới
    function addQuestion(type) {
        // không có khuôn mẫu hoặc danh sách thì dừng
        if (!template || !list) return;
        // sao chép khuôn mẫu câu hỏi
        const card = template.content.firstElementChild.cloneNode(true);
        // duyệt các ô nhập của câu hỏi mới
        card.querySelectorAll('[name]').forEach(input => {
            // đặt tên tạm cho ô nhập
            input.name = input.name.replace('__i__', 'new');
        });
        // chọn loại câu hỏi
        card.querySelector('[data-question-type]').value = type;
        // thêm câu hỏi vào danh sách
        list.appendChild(card);
        // ẩn hiện ô đáp án theo loại câu hỏi
        applyQuestionType(card);
        // đánh lại số thứ tự
        renumber();
        // vẽ lại icon cho câu hỏi mới
        if (window.lucide) window.lucide.createIcons();
        // đưa con trỏ vào ô nội dung câu hỏi
        card.querySelector('textarea').focus();
    }

    // đổi loại bài thì ẩn hiện phần tương ứng
    form.querySelectorAll('[data-type-radio]').forEach(radio => radio.addEventListener('change', toggleSections));
    // bấm nút thêm câu hỏi
    form.querySelectorAll('[data-add-question]').forEach(button =>
        // thêm câu hỏi theo loại của nút
        button.addEventListener('click', () => addQuestion(button.dataset.addQuestion)));

    // có danh sách câu hỏi
    if (list) {
        // bấm nút xóa câu hỏi
        list.addEventListener('click', event => {
            // tìm nút xóa được bấm
            const remove = event.target.closest('[data-remove-question]');
            // không phải nút xóa thì dừng
            if (!remove) return;
            // xóa câu hỏi
            remove.closest('[data-question]').remove();
            // đánh lại số thứ tự
            renumber();
        });
        // đổi loại câu hỏi
        list.addEventListener('change', event => {
            // ẩn hiện ô đáp án theo loại câu hỏi mới
            if (event.target.matches('[data-question-type]')) applyQuestionType(event.target.closest('[data-question]'));
        });
        // áp dụng cho các câu hỏi có sẵn khi mở trang
        list.querySelectorAll('[data-question]').forEach(applyQuestionType);
    }

    // đánh lại số thứ tự trước khi gửi form
    form.addEventListener('submit', renumber);
    // ẩn hiện phần tự luận/trắc nghiệm khi mở trang
    toggleSections();
})();
