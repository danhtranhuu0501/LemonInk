/* ============================================
   LemonInk - Reading Bookmark
   ============================================ */
(function () {
    'use strict';

    const button = document.querySelector('[data-bookmark-save]');
    const label = document.querySelector('[data-bookmark-label]');

    if (!button) return;

    const bookId = Number(button.getAttribute('data-book-id') || 0);
    let isSaving = false;

    function setButtonState(text, isSaved) {
        if (label) {
            label.textContent = text;
        }

        button.classList.toggle('zen-btn-primary', isSaved);
        button.classList.toggle('zen-btn-ghost', !isSaved);
        button.setAttribute('aria-pressed', isSaved ? 'true' : 'false');
    }

    async function saveBookmark() {
        if (!bookId || isSaving) return;

        isSaving = true;
        button.disabled = true;
        setButtonState('Đang lưu...', false);

        try {
            const response = await fetch('/Home/SaveBookmark', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    bookId: bookId,
                    progressPercent: 0,
                    status: 'Reading'
                })
            });

            const payload = await response.json().catch(function () {
                return null;
            });

            if (response.status === 401) {
                window.location.href = '/Account/Login';
                return;
            }

            if (!response.ok || !payload || payload.success === false) {
                throw new Error(
                    (payload && payload.message) ||
                    'Khong the luu truyện luc nay. Hay thu lai sau.'
                );
            }

            setButtonState('Đã đánh dấu', true);
        } catch (error) {
            setButtonState('Thử lại', false);
            window.alert(error && error.message ? error.message : 'Khong the luu truyện luc nay.');
        } finally {
            isSaving = false;
            button.disabled = false;
        }
    }

    button.addEventListener('click', saveBookmark);
})();
