/* ============================================
   LemonInk - AI Summary + AI Reading Mode
   ============================================ */
(function () {
    'use strict';

    const aiContext = document.getElementById('zenAiContext');
    const openButton = document.querySelector('[data-ai-summary-open]');
    const closeButton = document.querySelector('[data-ai-summary-close]');
    const summaryShell = document.getElementById('zenAiSummaryShell');
    const summaryState = document.getElementById('zenAiSummaryState');
    const summaryContent = document.getElementById('zenAiSummaryContent');
    const readingShell = document.getElementById('zenAiReadingShell');
    const readingContent = document.getElementById('zenAiReadingContent');
    const readingCloseButton = document.querySelector('[data-ai-reading-close]');
    const prefetchedSummaryNode = document.getElementById('zenAiSummaryPrefetch');
    const fullReadingContent = document.getElementById('zenFullReadingContent');
    const modeTriggers = document.querySelectorAll('[data-reading-mode-trigger]');

    if (!aiContext || !openButton || !summaryShell || !summaryState || !summaryContent || !readingShell || !readingContent || !fullReadingContent || !modeTriggers.length) {
        return;
    }

    const bookId = Number(aiContext.dataset.bookId || 0);
    const bookTitle = aiContext.dataset.bookTitle || '';
    const bookAuthor = aiContext.dataset.bookAuthor || '';
    const bookCategory = aiContext.dataset.bookCategory || '';
    const prefetchedSummary = readPrefetchedSummary();

    let hasLoadedSummary = false;
    let isLoading = false;
    let currentMode = 'full';

    function setMode(mode) {
        currentMode = mode;

        modeTriggers.forEach(function (button) {
            const isActive = button.getAttribute('data-reading-mode-trigger') === mode;
            button.classList.toggle('is-active', isActive);
            button.setAttribute('aria-pressed', isActive ? 'true' : 'false');
        });

        if (mode === 'ai') {
            fullReadingContent.hidden = true;
            summaryShell.hidden = true;
            readingShell.hidden = false;
            readingShell.scrollIntoView({ behavior: 'smooth', block: 'start' });
            return;
        }

        fullReadingContent.hidden = false;
        summaryShell.hidden = true;
        readingShell.hidden = true;
    }

    function showSummaryShell() {
        summaryShell.hidden = false;
    }

    function hideSummaryShell() {
        summaryShell.hidden = true;
    }

    function showReadingShell() {
        readingShell.hidden = false;
    }

    function hideReadingShell() {
        if (currentMode !== 'ai') {
            readingShell.hidden = true;
        }
    }

    function renderLoading() {
        summaryState.hidden = false;
        summaryContent.hidden = true;
        summaryState.innerHTML = [
            '<div class="zen-ai-summary-loading">',
            '<div class="zen-skeleton-line zen-skeleton-line--lg"></div>',
            '<div class="zen-skeleton-line zen-skeleton-line--md"></div>',
            '<div class="zen-skeleton-line zen-skeleton-line--sm"></div>',
            '</div>'
        ].join('');
    }

    function renderError(message) {
        summaryState.hidden = false;
        summaryContent.hidden = true;
        summaryState.innerHTML = '<div class="zen-ai-summary-error">' + escapeHtml(message) + '</div>';
        readingContent.dataset.audioText = '';
        readingContent.innerHTML = '<div class="zen-ai-summary-error">' + escapeHtml(message) + '</div>';
        showSummaryShell();
        showReadingShell();
    }

    function renderSummary(data) {
        summaryState.hidden = true;
        summaryContent.hidden = false;

        const characters = (data.mainCharacters || []).map(function (item) {
            return '<span class="zen-ai-summary-chip">' + escapeHtml(item) + '</span>';
        }).join('');

        const highlights = (data.highlights || []).map(function (item) {
            return '<li>' + escapeHtml(item) + '</li>';
        }).join('');

        summaryContent.innerHTML = [
            '<div class="zen-ai-summary-grid">',
            '<section class="zen-ai-summary-block zen-ai-summary-block-wide">',
            '<h3>T\u00f3m t\u1eaft ng\u1eafn</h3>',
            '<p>' + escapeHtml(data.shortSummary || 'Ch\u01b0a c\u00f3 d\u1eef li\u1ec7u.') + '</p>',
            '</section>',
            '<section class="zen-ai-summary-block">',
            '<h3>Nh\u00e2n v\u1eadt ch\u00ednh</h3>',
            '<div class="zen-ai-summary-chip-list">' + (characters || '<span class="zen-ai-summary-chip">Ch\u01b0a r\u00f5</span>') + '</div>',
            '</section>',
            '<section class="zen-ai-summary-block">',
            '<h3>Th\u1ec3 lo\u1ea1i</h3>',
            '<p>' + escapeHtml(data.genre || 'Ch\u01b0a r\u00f5') + '</p>',
            '</section>',
            '<section class="zen-ai-summary-block zen-ai-summary-block-wide">',
            '<h3>Nh\u1eefng \u0111i\u1ec3m ch\u00ednh</h3>',
            '<ul class="zen-ai-summary-list">' + (highlights || '<li>Ch\u01b0a c\u00f3 d\u1eef li\u1ec7u.</li>') + '</ul>',
            '</section>',
            '</div>'
        ].join('');
    }

    function renderReadingMode(data) {
        const title = escapeHtml(bookTitle || 'B\u1ea3n AI t\u00f3m t\u1eaft');
        const author = escapeHtml(bookAuthor || 'LemonAI');
        const category = escapeHtml(data.genre || bookCategory || 'T\u1ed5ng quan');
        const intro = escapeHtml(data.shortSummary || 'Ch\u01b0a c\u00f3 d\u1eef li\u1ec7u \u0111\u1ec3 hi\u1ec3n th\u1ecb.');
        const fullSummaryMarkup = buildParagraphMarkup(data.fullSummary || data.shortSummary || '');
        const audioText = buildAiAudioText(data);

        const keyPoints = (data.highlights || []).map(function (item) {
            return '<li>' + escapeHtml(item) + '</li>';
        }).join('');

        const characterPoints = (data.mainCharacters || []).map(function (item) {
            return '<li>' + escapeHtml(item) + '</li>';
        }).join('');

        const articleSections = [
            '<header class="zen-ai-reading-hero">',
            '<div class="zen-ai-reading-meta">' + category + '</div>',
            '<h3 class="zen-ai-reading-article-title">' + title + '</h3>',
            '<div class="zen-ai-reading-author">B\u1ea3n \u0111\u1ecdc r\u00fat g\u1ecdn theo AI &bull; ' + author + '</div>',
            '<p class="zen-ai-reading-lead">' + intro + '</p>',
            '</header>'
        ];

        if (fullSummaryMarkup) {
            articleSections.push(
                '<section class="zen-ai-reading-section" data-ai-audio-source="summary">',
                '<h4>T\u00f3m t\u1eaft s\u00e1ch</h4>',
                fullSummaryMarkup,
                '</section>'
            );
        }

        if (data.mainCharacters && data.mainCharacters.length) {
            articleSections.push(
                '<section class="zen-ai-reading-section">',
                '<h4>Nh\u00e2n v\u1eadt ho\u1eb7c ch\u1ee7 th\u1ec3 n\u1ed5i b\u1eadt</h4>',
                '<ul class="zen-ai-reading-list">' + characterPoints + '</ul>',
                '</section>'
            );
        }

        if (data.highlights && data.highlights.length) {
            articleSections.push(
                '<section class="zen-ai-reading-section">',
                '<h4>Nh\u1eefng \u0111i\u1ec3m ch\u00ednh</h4>',
                '<ol class="zen-ai-reading-list">' + keyPoints + '</ol>',
                '</section>'
            );
        }

        articleSections.push(
            '<section class="zen-ai-reading-section">',
            '<h4>C\u00e1ch n\u00ean \u0111\u1ecdc b\u1ea3n t\u00f3m t\u1eaft n\u00e0y</h4>',
            '<p>H\u00e3y xem \u0111\u00e2y l\u00e0 phi\u00ean b\u1ea3n c\u00f4 \u0111\u1ecdng c\u1ee7a cu\u1ed1n s\u00e1ch: n\u1eafm \u00fd l\u1edbn tr\u01b0\u1edbc, ghi ch\u00fa l\u1ea1i c\u00e1c \u0111i\u1ec3m n\u1ed5i b\u1eadt, r\u1ed3i quay l\u1ea1i ph\u1ea7n PDF ho\u1eb7c c\u00e1c ch\u01b0\u01a1ng \u0111\u1ea7y \u0111\u1ee7 khi b\u1ea1n mu\u1ed1n \u0111\u00e0o s\u00e2u th\u00eam.</p>',
            '</section>'
        );

        readingContent.dataset.audioText = audioText;
        readingContent.innerHTML = articleSections.join('');
    }

    function buildParagraphMarkup(text) {
        return String(text || '')
            .replace(/\r\n/g, '\n')
            .split(/\n\s*\n/)
            .map(function (paragraph) {
                return paragraph.trim();
            })
            .filter(Boolean)
            .map(function (paragraph) {
                return '<p>' + escapeHtml(paragraph) + '</p>';
            })
            .join('');
    }

    function buildAiAudioText(data) {
        return String(data.fullSummary || data.shortSummary || '')
            .replace(/\r\n/g, '\n')
            .split(/\n\s*\n/)
            .map(function (paragraph) {
                return paragraph.trim();
            })
            .filter(Boolean)
            .join('\n\n');
    }

    function readPrefetchedSummary() {
        if (!prefetchedSummaryNode || !prefetchedSummaryNode.textContent) {
            return null;
        }

        try {
            return JSON.parse(prefetchedSummaryNode.textContent);
        } catch (error) {
            return null;
        }
    }

    async function fetchSummary() {
        if (!bookId || isLoading) return false;

        isLoading = true;
        showReadingShell();
        renderLoading();

        try {
            const response = await fetch('/api/ai/summarize', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    bookId: bookId
                })
            });

            const payload = await response.json().catch(function () {
                return null;
            });

            if (!response.ok || !payload || payload.success === false || !payload.data) {
                throw new Error(
                    (payload && payload.message) ||
                    'Kh\u00f4ng th\u1ec3 t\u00f3m t\u1eaft truy\u1ec7n l\u00fac n\u00e0y. H\u00e3y th\u1eed l\u1ea1i sau.'
                );
            }

            renderSummary(payload.data);
            renderReadingMode(payload.data);
            hasLoadedSummary = true;
            return true;
        } catch (error) {
            renderError(error && error.message ? error.message : 'Kh\u00f4ng th\u1ec3 t\u00f3m t\u1eaft truy\u1ec7n l\u00fac n\u00e0y.');
            return false;
        } finally {
            isLoading = false;
        }
    }

    async function ensureAiMode() {
        if (!hasLoadedSummary && prefetchedSummary) {
            renderSummary(prefetchedSummary);
            renderReadingMode(prefetchedSummary);
            hasLoadedSummary = true;
            setMode('ai');
            return;
        }

        if (!hasLoadedSummary) {
            const success = await fetchSummary();
            if (!success) {
                return;
            }
        }

        setMode('ai');
    }

    function escapeHtml(text) {
        return String(text || '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    openButton.addEventListener('click', function () {
        ensureAiMode();
    });

    modeTriggers.forEach(function (button) {
        button.addEventListener('click', function () {
            const targetMode = button.getAttribute('data-reading-mode-trigger');
            if (targetMode === 'ai') {
                ensureAiMode();
                return;
            }

            setMode('full');
        });
    });

    if (closeButton) {
        closeButton.addEventListener('click', function () {
            hideSummaryShell();
        });
    }

    if (readingCloseButton) {
        readingCloseButton.addEventListener('click', function () {
            hideReadingShell();
            if (currentMode === 'ai') {
                setMode('full');
            }
        });
    }
})();
