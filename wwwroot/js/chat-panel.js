/* ============================================
   LemonInk - Chat Panel
   ============================================ */
(function () {
    'use strict';

    const panel = document.getElementById('zenChatPanel');
    const chatFab = document.getElementById('zenChatFab');
    const closeBtn = document.getElementById('zenChatClose');
    const chatForm = document.getElementById('zenChatForm');
    const chatInput = document.getElementById('zenChatInput');
    const sendButton = document.getElementById('zenChatSend');
    const messagesContainer = document.getElementById('zenChatMessages');
    const suggestedButtons = document.querySelectorAll('[data-chat-suggest]');
    const aiContext = document.getElementById('zenAiContext');
    const bookId = aiContext ? Number(aiContext.dataset.bookId || 0) : 0;

    if (!panel || !messagesContainer) return;

    const MAX_HISTORY_MESSAGES = 6;
    const MAX_HISTORY_MESSAGE_CHARS = 280;
    const MAX_STORED_MESSAGES = 12;

    const conversationHistory = [];
    let typingNode = null;
    let isSending = false;
    let missingContextNoticeShown = false;

    function openPanel() {
        panel.classList.add('is-open');
        if (chatFab) chatFab.classList.add('is-active');
        scrollMessagesToBottom();

        window.setTimeout(function () {
            if (chatInput) chatInput.focus();
        }, 180);
    }

    function closePanel() {
        panel.classList.remove('is-open');
        if (chatFab) chatFab.classList.remove('is-active');
    }

    function togglePanel() {
        if (panel.classList.contains('is-open')) {
            closePanel();
            return;
        }

        openPanel();
    }

    function scrollMessagesToBottom() {
        window.requestAnimationFrame(function () {
            messagesContainer.scrollTop = messagesContainer.scrollHeight;
        });
    }

    function setSendingState(value) {
        isSending = value;
        if (chatInput) chatInput.disabled = value;
        if (sendButton) sendButton.disabled = value;
    }

    function appendMessage(text, type, isError) {
        const message = document.createElement('div');
        message.className = 'zen-chat-message ' + (type === 'user' ? 'user' : 'ai');
        if (isError) {
            message.classList.add('is-error');
        }

        const bubble = document.createElement('div');
        bubble.className = 'zen-chat-bubble';

        if (type === 'ai') {
            const avatar = document.createElement('div');
            avatar.className = 'zen-chat-avatar';
            avatar.textContent = 'L';

            const label = document.createElement('div');
            label.className = 'zen-chat-bubble-label';
            label.textContent = isError ? 'LemonAI • Loi' : 'LemonAI';

            const body = document.createElement('div');
            body.className = 'zen-chat-bubble-text';
            body.textContent = text;

            bubble.appendChild(label);
            bubble.appendChild(body);
            message.appendChild(avatar);
            message.appendChild(bubble);
        } else {
            bubble.textContent = text;
            message.appendChild(bubble);
        }

        messagesContainer.appendChild(message);
        scrollMessagesToBottom();
    }

    function showTypingIndicator() {
        const message = document.createElement('div');
        message.className = 'zen-chat-message ai is-typing';
        message.innerHTML = '<div class="zen-chat-avatar">L</div><div class="zen-chat-bubble"><div class="zen-chat-bubble-label">LemonAI</div><div class="zen-chat-typing"><span></span><span></span><span></span></div></div>';
        messagesContainer.appendChild(message);
        scrollMessagesToBottom();
        return message;
    }

    function clearTypingIndicator() {
        if (typingNode && typingNode.parentNode) {
            typingNode.parentNode.removeChild(typingNode);
        }

        typingNode = null;
    }

    function normalizeHistoryContent(text) {
        return String(text || '')
            .replace(/\s+/g, ' ')
            .trim()
            .slice(0, MAX_HISTORY_MESSAGE_CHARS);
    }

    function pruneConversationHistory() {
        if (conversationHistory.length <= MAX_STORED_MESSAGES) {
            return;
        }

        conversationHistory.splice(0, conversationHistory.length - MAX_STORED_MESSAGES);
    }

    function getHistoryPayload() {
        return conversationHistory
            .slice(-MAX_HISTORY_MESSAGES)
            .map(function (message) {
                return {
                    role: message.role,
                    content: normalizeHistoryContent(message.content)
                };
            })
            .filter(function (message) {
                return message.content.length > 0;
            });
    }

    async function requestAiReply(question, historyPayload) {
        const response = await fetch('/api/ai/chat', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                bookId: bookId,
                question: question,
                history: historyPayload
            })
        });

        const payload = await response.json().catch(function () {
            return null;
        });

        if (!response.ok || !payload || payload.success === false || !payload.data || !payload.data.answer) {
            throw new Error(
                (payload && payload.message) ||
                'Khong the ket noi AI luc nay. Hay thu lai sau.'
            );
        }

        return payload.data.answer;
    }

    function showMissingContextNotice() {
        if (missingContextNoticeShown) return;

        appendMessage('Hay mo mot trang truyen cu the de chat voi AI ve noi dung cua truyen do.', 'ai', true);
        missingContextNoticeShown = true;
    }

    async function sendMessage(textOverride) {
        const text = typeof textOverride === 'string'
            ? textOverride.trim()
            : (chatInput ? chatInput.value.trim() : '');

        if (!text || isSending) return;

        if (!bookId) {
            openPanel();
            showMissingContextNotice();
            return;
        }

        const historyPayload = getHistoryPayload();

        appendMessage(text, 'user');
        conversationHistory.push({
            role: 'user',
            content: text
        });
        pruneConversationHistory();

        if (chatInput) {
            chatInput.value = '';
        }

        setSendingState(true);
        clearTypingIndicator();
        typingNode = showTypingIndicator();

        try {
            const answer = await requestAiReply(text, historyPayload);
            clearTypingIndicator();
            appendMessage(answer, 'ai');
            conversationHistory.push({
                role: 'assistant',
                content: answer
            });
            pruneConversationHistory();
        } catch (error) {
            clearTypingIndicator();
            appendMessage(
                error && error.message ? error.message : 'Khong the ket noi AI luc nay. Hay thu lai sau.',
                'ai',
                true
            );
        } finally {
            setSendingState(false);
            if (chatInput) chatInput.focus();
        }
    }

    if (chatFab) chatFab.addEventListener('click', togglePanel);
    if (closeBtn) closeBtn.addEventListener('click', closePanel);

    document.querySelectorAll('[data-chat-open]').forEach(function (trigger) {
        trigger.addEventListener('click', openPanel);
    });

    if (chatForm) {
        chatForm.addEventListener('submit', function (event) {
            event.preventDefault();
            sendMessage();
        });
    }

    suggestedButtons.forEach(function (button) {
        button.addEventListener('click', function () {
            openPanel();
            sendMessage(button.getAttribute('data-chat-suggest') || '');
        });
    });

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape' && panel.classList.contains('is-open')) {
            closePanel();
        }
    });
})();
