/* ============================================
   LemonInk Library Interactions
   ============================================ */
(function () {
    'use strict';

    const grid = document.querySelector('[data-library-grid]');
    if (!grid) return;

    const cards = Array.from(document.querySelectorAll('[data-library-card]'));
    const searchInputs = Array.from(document.querySelectorAll('[data-library-search]'));
    const categoryButtons = Array.from(document.querySelectorAll('[data-library-category]'));
    const sortSelect = document.querySelector('[data-library-sort]');
    const resetButton = document.querySelector('[data-library-reset]');
    const countEl = document.querySelector('[data-library-count]');
    const emptyEl = document.querySelector('[data-library-empty]');

    const allCategory =
        categoryButtons.find(function (button) {
            return (button.dataset.libraryCategory || '').trim() === 'Tất cả';
        })?.dataset.libraryCategory || categoryButtons[0]?.dataset.libraryCategory || 'Tất cả';

    const initialCategory =
        (categoryButtons.find(function (button) {
            return button.classList.contains('is-active');
        }) || categoryButtons[0])?.dataset.libraryCategory || allCategory;

    let activeCategory = initialCategory;

    function normalize(value) {
        return (value || '')
            .toString()
            .trim()
            .toLocaleLowerCase('vi-VN');
    }

    function getSearchTerm() {
        const focusedInput = searchInputs.find(function (input) {
            return input === document.activeElement;
        });
        const input = focusedInput || searchInputs.find(function (item) {
            return item.value.trim();
        }) || searchInputs[0];

        return normalize(input ? input.value : '');
    }

    function syncSearchInputs(source) {
        searchInputs.forEach(function (input) {
            if (input !== source) input.value = source.value;
        });
    }

    function syncCategoryState() {
        categoryButtons.forEach(function (button) {
            button.classList.toggle('is-active', (button.dataset.libraryCategory || allCategory) === activeCategory);
        });
    }

    function matchesCard(card, searchTerm) {
        const haystack = normalize([
            card.dataset.title,
            card.dataset.author,
            card.dataset.category
        ].join(' '));
        const matchesSearch = !searchTerm || haystack.includes(searchTerm);
        const matchesCategory = activeCategory === allCategory || card.dataset.category === activeCategory;
        return matchesSearch && matchesCategory;
    }

    function sortCards(visibleCards) {
        const sortValue = sortSelect ? sortSelect.value : 'default';

        return visibleCards.sort(function (a, b) {
            if (sortValue === 'rating-desc') {
                return Number(b.dataset.rating) - Number(a.dataset.rating);
            }
            if (sortValue === 'time-asc') {
                return Number(a.dataset.readingTime) - Number(b.dataset.readingTime);
            }
            if (sortValue === 'title-asc') {
                return a.dataset.title.localeCompare(b.dataset.title, 'vi');
            }
            return Number(a.dataset.index) - Number(b.dataset.index);
        });
    }

    function renderLibrary() {
        const searchTerm = getSearchTerm();
        const visibleCards = sortCards(cards.filter(function (card) {
            return matchesCard(card, searchTerm);
        }));

        cards.forEach(function (card) {
            card.hidden = true;
        });

        visibleCards.forEach(function (card) {
            card.hidden = false;
            grid.appendChild(card);
        });

        if (countEl) {
            countEl.textContent = visibleCards.length + ' cuốn sách';
        }

        if (emptyEl) {
            emptyEl.hidden = visibleCards.length > 0;
        }
    }

    function resetLibrary() {
        activeCategory = allCategory;
        syncCategoryState();

        searchInputs.forEach(function (input) {
            input.value = '';
        });

        if (sortSelect) {
            sortSelect.value = 'default';
        }

        renderLibrary();
    }

    searchInputs.forEach(function (input) {
        input.addEventListener('input', function () {
            syncSearchInputs(input);
            renderLibrary();
        });
    });

    categoryButtons.forEach(function (button) {
        button.addEventListener('click', function () {
            activeCategory = button.dataset.libraryCategory || allCategory;
            syncCategoryState();
            renderLibrary();
        });
    });

    if (sortSelect) {
        sortSelect.addEventListener('change', renderLibrary);
    }

    if (resetButton) {
        resetButton.addEventListener('click', resetLibrary);
    }

    syncCategoryState();
    renderLibrary();
})();
