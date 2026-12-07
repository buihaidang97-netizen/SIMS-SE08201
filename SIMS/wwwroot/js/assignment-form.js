// Form tạo/sửa bài tập: ẩn hiện phần tự luận/quiz và quản lý danh sách câu hỏi động.
(function () {
    const form = document.getElementById('assignment-form');
    if (!form) return;

    const list = document.getElementById('question-list');
    const empty = document.getElementById('question-empty');
    const template = document.getElementById('question-template');

    function currentType() {
        const checked = form.querySelector('[data-type-radio]:checked');
        const hidden = form.querySelector('input[type=hidden][name=Type]');
        return checked ? checked.value : (hidden ? hidden.value : 'Essay');
    }

    // Chỉ ẩn/hiện; server tự bỏ câu hỏi của bài tự luận và file đề của bài quiz.
    function toggleSections() {
        const isQuiz = currentType() === 'Quiz';
        form.querySelectorAll('[data-quiz-only]').forEach(el => el.classList.toggle('hidden', !isQuiz));
        form.querySelectorAll('[data-essay-only]').forEach(el => el.classList.toggle('hidden', isQuiz));
    }

    // Câu điền khuyết dùng ô đáp án chữ; câu trắc nghiệm/đọc code dùng 4 phương án A-D.
    function applyQuestionType(card) {
        const select = card.querySelector('[data-question-type]');
        const isBlank = select && select.value === 'fill_blank';
        card.querySelectorAll('[data-choice-only]').forEach(el => el.classList.toggle('hidden', isBlank));
        card.querySelectorAll('[data-blank-only]').forEach(el => el.classList.toggle('hidden', !isBlank));
    }

    // Đánh lại chỉ số Questions[i] liên tục để model binding nhận đủ các câu sau khi xóa.
    function renumber() {
        if (!list) return;
        const cards = list.querySelectorAll('[data-question]');
        cards.forEach((card, index) => {
            card.querySelector('[data-question-number]').textContent = index + 1;
            card.querySelectorAll('[name^="Questions["]').forEach(input => {
                input.name = input.name.replace(/^Questions\[[^\]]+\]/, `Questions[${index}]`);
            });
        });
        if (empty) empty.classList.toggle('hidden', cards.length > 0);
    }

    function addQuestion(type) {
        if (!template || !list) return;
        const card = template.content.firstElementChild.cloneNode(true);
        card.querySelectorAll('[name]').forEach(input => {
            input.name = input.name.replace('__i__', 'new');
        });
        card.querySelector('[data-question-type]').value = type;
        list.appendChild(card);
        applyQuestionType(card);
        renumber();
        if (window.lucide) window.lucide.createIcons();
        card.querySelector('textarea').focus();
    }

    form.querySelectorAll('[data-type-radio]').forEach(radio => radio.addEventListener('change', toggleSections));
    form.querySelectorAll('[data-add-question]').forEach(button =>
        button.addEventListener('click', () => addQuestion(button.dataset.addQuestion)));

    if (list) {
        list.addEventListener('click', event => {
            const remove = event.target.closest('[data-remove-question]');
            if (!remove) return;
            remove.closest('[data-question]').remove();
            renumber();
        });
        list.addEventListener('change', event => {
            if (event.target.matches('[data-question-type]')) applyQuestionType(event.target.closest('[data-question]'));
        });
        list.querySelectorAll('[data-question]').forEach(applyQuestionType);
    }

    form.addEventListener('submit', renumber);
    toggleSections();
})();
