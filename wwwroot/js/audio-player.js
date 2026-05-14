/* ============================================
   LemonInk Audio Player - Speech Mode
   ============================================ */
(function () {
    'use strict';

    const player = document.getElementById('zenAudioPlayer');
    const toggleBtn = document.getElementById('zenAudioFab');
    const inlineToggles = document.querySelectorAll('[data-audio-toggle]');
    const playBtn = document.getElementById('zenAudioPlayBtn');
    const rewindBtn = document.getElementById('zenAudioRewind');
    const forwardBtn = document.getElementById('zenAudioForward');
    const progressFill = document.getElementById('zenAudioProgressFill');
    const currentTimeEl = document.getElementById('zenAudioCurrentTime');
    const totalTimeEl = document.getElementById('zenAudioTotalTime');
    const statusEl = document.getElementById('zenAudioStatus');
    const miniPill = document.getElementById('zenAudioMiniPill');
    const minimizeBtn = document.getElementById('zenAudioMinimize');
    const closeBtn = document.getElementById('zenAudioClose');
    const voiceSelect = document.getElementById('zenAudioVoiceSelect');
    const rateSelect = document.getElementById('zenAudioRateSelect');
    const seekInput = document.getElementById('zenAudioSeek');
    const fullReadingContent = document.getElementById('zenFullReadingContent');
    const aiReadingContent = document.getElementById('zenAiReadingContent');

    if (!player || !playBtn) {
        return;
    }

    const synth = window.speechSynthesis;
    const supportsSpeech = !!synth && typeof window.SpeechSynthesisUtterance !== 'undefined';
    const storage = window.localStorage;
    const voiceStorageKey = 'zen_audio_voice';
    const rateStorageKey = 'zen_audio_rate';

    let isPlaying = false;
    let currentUtterance = null;
    let currentSegments = [];
    let segmentDurations = [];
    let segmentOffsets = [];
    let currentSegmentIndex = 0;
    let currentSegmentProgress = 0;
    let currentSegmentStartedAt = 0;
    let totalDuration = 0;
    let elapsedSeconds = 0;
    let progressTimer = null;
    let currentMode = 'full';
    let availableVoices = [];
    let selectedVoiceName = '';
    let selectedRate = 1;
    let isSeeking = false;
    let queuedStartSeconds = 0;
    let playbackSessionId = 0;

    const playPath = 'M6 3l14 9-14 9V3z';
    const pausePath = 'M6 4h4v16H6V4zm8 0h4v16h-4V4z';

    function togglePlayer() {
        player.classList.toggle('is-visible');
        if (toggleBtn) {
            toggleBtn.classList.toggle('is-active');
        }
    }

    function showPlayer() {
        player.classList.add('is-visible');
        player.classList.remove('is-minimized');
        if (miniPill) {
            miniPill.classList.remove('is-visible');
        }
        if (toggleBtn) {
            toggleBtn.classList.add('is-active');
        }
    }

    function hidePlayer() {
        player.classList.remove('is-visible');
        player.classList.remove('is-minimized');
        if (miniPill) {
            miniPill.classList.remove('is-visible');
        }
        if (toggleBtn) {
            toggleBtn.classList.remove('is-active');
        }
    }

    function minimizePlayer() {
        player.classList.add('is-visible');
        player.classList.add('is-minimized');
        if (miniPill) {
            miniPill.classList.add('is-visible');
        }
        if (toggleBtn) {
            toggleBtn.classList.add('is-active');
        }
    }

    function getActiveMode() {
        const active = document.querySelector('[data-reading-mode-trigger].is-active');
        return active ? (active.getAttribute('data-reading-mode-trigger') || 'full') : 'full';
    }

    function getReadableText() {
        currentMode = getActiveMode();

        let source = '';
        if (currentMode === 'ai' && aiReadingContent) {
            const audioText = aiReadingContent.dataset.audioText || '';
            const summarySection = aiReadingContent.querySelector('[data-ai-audio-source="summary"]');

            if (audioText) {
                source = audioText;
            } else if (summarySection && summarySection.textContent) {
                source = summarySection.textContent;
            } else if (aiReadingContent.textContent) {
                source = aiReadingContent.textContent;
            }
        } else if (fullReadingContent && fullReadingContent.textContent) {
            source = fullReadingContent.textContent;
        }

        return String(source || '')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function splitTextIntoSegments(text) {
        if (!text) {
            return [];
        }

        return text
            .split(/(?<=[.!?])\s+/)
            .map(function (segment) {
                return segment.trim();
            })
            .filter(function (segment) {
                return segment.length > 0;
            });
    }

    function countWords(text) {
        return (String(text || '').match(/\b[\p{L}\p{N}_'-]+\b/gu) || []).length;
    }

    function estimateDurationSeconds(text, minimumSeconds) {
        const wordCount = countWords(text);
        const wordsPerMinute = 170 * selectedRate;
        const seconds = wordCount / Math.max(wordsPerMinute, 1) * 60;
        return Math.max(minimumSeconds, seconds || 0);
    }

    function estimateSegmentDurationSeconds(text) {
        return estimateDurationSeconds(text, 0.8);
    }

    function formatTime(seconds) {
        const safeSeconds = Math.max(0, Math.floor(Number(seconds) || 0));
        const minutes = Math.floor(safeSeconds / 60);
        const remainder = safeSeconds % 60;

        return (minutes < 10 ? '0' + minutes : String(minutes)) +
            ':' +
            (remainder < 10 ? '0' + remainder : String(remainder));
    }

    function updateStatus(message) {
        if (statusEl) {
            statusEl.textContent = message;
        }
    }

    function updateSeekUI() {
        if (!seekInput) {
            return;
        }

        const percent = totalDuration > 0
            ? Math.round((elapsedSeconds / totalDuration) * 100)
            : 0;

        seekInput.value = String(Math.max(0, Math.min(100, percent)));
    }

    function updatePlayerUI() {
        const progressPercent = totalDuration > 0
            ? Math.max(0, Math.min(100, (elapsedSeconds / totalDuration) * 100))
            : 0;

        if (progressFill) {
            progressFill.style.width = progressPercent + '%';
        }

        if (currentTimeEl) {
            currentTimeEl.textContent = formatTime(elapsedSeconds);
        }

        if (totalTimeEl) {
            totalTimeEl.textContent = formatTime(totalDuration);
        }

        if (!isSeeking) {
            updateSeekUI();
        }
    }

    function setPlayVisual(playing) {
        const iconPath = playBtn.querySelector('path');
        if (iconPath) {
            iconPath.setAttribute('d', playing ? pausePath : playPath);
        }

        playBtn.classList.toggle('play-btn', !playing);
    }

    function clearProgressTimer() {
        if (progressTimer) {
            clearInterval(progressTimer);
            progressTimer = null;
        }
    }

    function getSegmentOffset(index) {
        return segmentOffsets[index] || 0;
    }

    function getSegmentDuration(index) {
        return segmentDurations[index] || 0;
    }

    function syncElapsedToCurrentSegment() {
        if (currentSegmentIndex >= currentSegments.length) {
            elapsedSeconds = totalDuration;
            updatePlayerUI();
            return;
        }

        const segmentOffset = getSegmentOffset(currentSegmentIndex);
        const segmentDuration = getSegmentDuration(currentSegmentIndex);
        const segmentProgress = Math.max(0, Math.min(1, currentSegmentProgress));

        elapsedSeconds = Math.max(0, Math.min(
            totalDuration,
            segmentOffset + (segmentDuration * segmentProgress)
        ));

        updatePlayerUI();
    }

    function startProgressTimer() {
        clearProgressTimer();

        progressTimer = setInterval(function () {
            if (!isPlaying || currentSegmentIndex >= currentSegments.length) {
                return;
            }

            const segmentDuration = getSegmentDuration(currentSegmentIndex);
            if (segmentDuration <= 0 || currentSegmentStartedAt <= 0) {
                return;
            }

            const elapsedInSegment = Math.max(0, (Date.now() - currentSegmentStartedAt) / 1000);
            const fallbackProgress = Math.min(0.98, elapsedInSegment / segmentDuration);

            if (fallbackProgress > currentSegmentProgress) {
                currentSegmentProgress = fallbackProgress;
                syncElapsedToCurrentSegment();
            }
        }, 250);
    }

    function stopPlayback(resetVisual) {
        isPlaying = false;
        playbackSessionId += 1;
        clearProgressTimer();
        currentSegmentStartedAt = 0;

        if (supportsSpeech) {
            synth.cancel();
        }

        currentUtterance = null;

        if (resetVisual !== false) {
            setPlayVisual(false);
        }
    }

    function resolveStartIndexFromSeconds(seconds) {
        if (!currentSegments.length) {
            return 0;
        }

        for (let i = 0; i < currentSegments.length; i++) {
            const segmentEnd = getSegmentOffset(i) + getSegmentDuration(i);
            if (seconds < segmentEnd) {
                return i;
            }
        }

        return Math.max(0, currentSegments.length - 1);
    }

    function getPreferredVoice() {
        if (!availableVoices.length) {
            return null;
        }

        if (selectedVoiceName) {
            const exactMatch = availableVoices.find(function (voice) {
                return voice.name === selectedVoiceName;
            });

            if (exactMatch) {
                return exactMatch;
            }
        }

        const vietnameseVoice = availableVoices.find(function (voice) {
            return String(voice.lang || '').toLowerCase().startsWith('vi');
        });

        return vietnameseVoice || availableVoices[0] || null;
    }

    function populateVoiceOptions() {
        if (!voiceSelect || !supportsSpeech) {
            return;
        }

        availableVoices = synth.getVoices().slice().sort(function (a, b) {
            return a.name.localeCompare(b.name);
        });

        voiceSelect.innerHTML = '<option value="">Tự động chọn</option>';

        availableVoices.forEach(function (voice) {
            const option = document.createElement('option');
            option.value = voice.name;
            option.textContent = voice.name + ' • ' + (voice.lang || '');
            voiceSelect.appendChild(option);
        });

        const storedVoice = storage ? storage.getItem(voiceStorageKey) || '' : '';
        if (storedVoice) {
            selectedVoiceName = storedVoice;
            voiceSelect.value = storedVoice;
        }
    }

    function applyStoredRate() {
        if (!rateSelect) {
            return;
        }

        const storedRate = storage ? storage.getItem(rateStorageKey) : null;
        if (storedRate && rateSelect.querySelector('option[value="' + storedRate + '"]')) {
            rateSelect.value = storedRate;
        }

        selectedRate = Number(rateSelect.value || 1) || 1;
    }

    function prepareSegments(text) {
        currentSegments = splitTextIntoSegments(text);
        segmentDurations = currentSegments.map(function (segment) {
            return estimateSegmentDurationSeconds(segment);
        });

        segmentOffsets = [];
        let accumulated = 0;

        segmentDurations.forEach(function (duration) {
            segmentOffsets.push(accumulated);
            accumulated += duration;
        });

        totalDuration = accumulated;
    }

    function alignPlaybackToOffset(requestedOffsetSeconds) {
        if (!currentSegments.length) {
            currentSegmentIndex = 0;
            currentSegmentProgress = 0;
            elapsedSeconds = 0;
            queuedStartSeconds = 0;
            return;
        }

        currentSegmentIndex = resolveStartIndexFromSeconds(requestedOffsetSeconds);
        currentSegmentProgress = 0;
        elapsedSeconds = getSegmentOffset(currentSegmentIndex);
        queuedStartSeconds = elapsedSeconds;
    }

    function speakSegment(index) {
        if (!supportsSpeech) {
            updateStatus('Trình duyệt này chưa hỗ trợ đọc bằng giọng nói.');
            return;
        }

        if (index >= currentSegments.length) {
            stopPlayback(true);
            elapsedSeconds = totalDuration;
            updatePlayerUI();
            updateStatus('Đã đọc xong.');
            return;
        }

        currentSegmentIndex = index;
        currentSegmentProgress = 0;
        currentSegmentStartedAt = Date.now();
        syncElapsedToCurrentSegment();

        const sessionId = playbackSessionId;
        const utterance = new SpeechSynthesisUtterance(currentSegments[index]);
        currentUtterance = utterance;
        utterance.lang = 'vi-VN';
        utterance.rate = selectedRate;
        utterance.pitch = 1;

        const preferredVoice = getPreferredVoice();
        if (preferredVoice) {
            utterance.voice = preferredVoice;
            utterance.lang = preferredVoice.lang || utterance.lang;
        }

        utterance.onboundary = function (event) {
            if (!isPlaying || sessionId !== playbackSessionId || currentSegmentIndex !== index) {
                return;
            }

            if (typeof event.charIndex !== 'number') {
                return;
            }

            const segmentLength = currentSegments[index] ? currentSegments[index].length : 0;
            if (segmentLength <= 0) {
                return;
            }

            const boundaryProgress = Math.min(0.99, Math.max(0, event.charIndex / segmentLength));
            if (boundaryProgress > currentSegmentProgress) {
                currentSegmentProgress = boundaryProgress;
                syncElapsedToCurrentSegment();
            }
        };

        utterance.onend = function () {
            if (!isPlaying || sessionId !== playbackSessionId || currentSegmentIndex !== index) {
                return;
            }

            currentSegmentProgress = 1;
            syncElapsedToCurrentSegment();
            speakSegment(index + 1);
        };

        utterance.onerror = function () {
            if (sessionId !== playbackSessionId) {
                return;
            }

            stopPlayback(true);
            updateStatus('Không thể phát audio lúc này.');
        };

        synth.speak(utterance);

        const modeLabel = currentMode === 'ai'
            ? 'Đang đọc bản AI tóm tắt'
            : 'Đang đọc bản đầy đủ';

        const voiceLabel = preferredVoice ? preferredVoice.name : 'Giọng mặc định';
        updateStatus(modeLabel + ' • ' + voiceLabel + ' • ' + selectedRate.toFixed(2).replace(/\.00$/, '') + 'x');
    }

    function startPlaybackFromCurrentMode() {
        const text = getReadableText();
        if (!text) {
            updateStatus('Chưa có nội dung để đọc.');
            return;
        }

        if (!supportsSpeech) {
            updateStatus('Trình duyệt này chưa hỗ trợ đọc bằng giọng nói.');
            return;
        }

        prepareSegments(text);
        if (!currentSegments.length) {
            updateStatus('Chưa có nội dung để đọc.');
            return;
        }

        const requestedOffset = Math.max(0, Math.min(totalDuration, queuedStartSeconds || elapsedSeconds || 0));
        alignPlaybackToOffset(requestedOffset);

        stopPlayback(false);
        isPlaying = true;
        setPlayVisual(true);
        startProgressTimer();
        updatePlayerUI();
        speakSegment(currentSegmentIndex);
    }

    function restartPlaybackAtOffset(secondsOffset) {
        const text = getReadableText();
        if (!text || !supportsSpeech) {
            return;
        }

        prepareSegments(text);
        if (!currentSegments.length) {
            return;
        }

        const requestedOffset = Math.max(0, Math.min(totalDuration, secondsOffset));
        alignPlaybackToOffset(requestedOffset);

        stopPlayback(false);
        isPlaying = true;
        setPlayVisual(true);
        startProgressTimer();
        updatePlayerUI();
        speakSegment(currentSegmentIndex);
    }

    function seekToPercent(percent) {
        if (totalDuration <= 0) {
            const text = getReadableText();
            if (text) {
                prepareSegments(text);
            }
        }

        if (totalDuration <= 0) {
            return;
        }

        const clampedPercent = Math.max(0, Math.min(100, percent));
        const targetSeconds = Math.round(totalDuration * clampedPercent / 100);

        if (isPlaying) {
            restartPlaybackAtOffset(targetSeconds);
            return;
        }

        alignPlaybackToOffset(targetSeconds);
        updatePlayerUI();
        updateStatus('Đã chọn vị trí nghe mới.');
    }

    if (toggleBtn) {
        toggleBtn.addEventListener('click', togglePlayer);
    }

    inlineToggles.forEach(function (button) {
        button.addEventListener('click', function () {
            showPlayer();

            if (!isPlaying) {
                playBtn.click();
            }
        });
    });

    if (voiceSelect) {
        voiceSelect.addEventListener('change', function () {
            selectedVoiceName = voiceSelect.value || '';

            if (storage) {
                storage.setItem(voiceStorageKey, selectedVoiceName);
            }

            if (isPlaying) {
                restartPlaybackAtOffset(elapsedSeconds);
            } else {
                updateStatus('Đã cập nhật giọng đọc.');
            }
        });
    }

    if (rateSelect) {
        rateSelect.addEventListener('change', function () {
            selectedRate = Number(rateSelect.value || 1) || 1;

            if (storage) {
                storage.setItem(rateStorageKey, String(selectedRate));
            }

            if (isPlaying) {
                restartPlaybackAtOffset(elapsedSeconds);
            } else {
                updateStatus('Đã cập nhật tốc độ đọc.');
                updatePlayerUI();
            }
        });
    }

    if (seekInput) {
        seekInput.addEventListener('input', function () {
            isSeeking = true;

            if (totalDuration <= 0) {
                return;
            }

            const previewSeconds = Math.round(totalDuration * Number(seekInput.value || 0) / 100);
            if (currentTimeEl) {
                currentTimeEl.textContent = formatTime(previewSeconds);
            }
        });

        seekInput.addEventListener('change', function () {
            isSeeking = false;
            seekToPercent(Number(seekInput.value || 0));
        });
    }

    if (minimizeBtn) {
        minimizeBtn.addEventListener('click', function () {
            minimizePlayer();
            updateStatus(isPlaying ? 'Đang phát ở chế độ thu gọn.' : 'Đã thu gọn audio player.');
        });
    }

    if (miniPill) {
        miniPill.addEventListener('click', function () {
            showPlayer();
            updateStatus(isPlaying ? 'Đã mở lại audio player.' : 'Audio player đã sẵn sàng.');
        });
    }

    if (closeBtn) {
        closeBtn.addEventListener('click', function () {
            stopPlayback(true);
            currentSegments = [];
            segmentDurations = [];
            segmentOffsets = [];
            currentSegmentIndex = 0;
            currentSegmentProgress = 0;
            elapsedSeconds = 0;
            totalDuration = 0;
            queuedStartSeconds = 0;
            updatePlayerUI();
            updateStatus('Sẵn sàng để nghe');
            hidePlayer();
        });
    }

    playBtn.addEventListener('click', function () {
        if (!supportsSpeech) {
            updateStatus('Thiết bị này chưa hỗ trợ audio đọc sách.');
            return;
        }

        if (!isPlaying) {
            startPlaybackFromCurrentMode();
            return;
        }

        queuedStartSeconds = elapsedSeconds;
        stopPlayback(true);
        updateStatus('Đã tạm dừng.');
    });

    if (rewindBtn) {
        rewindBtn.addEventListener('click', function () {
            if (!supportsSpeech || totalDuration <= 0) {
                return;
            }

            restartPlaybackAtOffset(elapsedSeconds - 15);
        });
    }

    if (forwardBtn) {
        forwardBtn.addEventListener('click', function () {
            if (!supportsSpeech || totalDuration <= 0) {
                return;
            }

            restartPlaybackAtOffset(elapsedSeconds + 15);
        });
    }

    document.addEventListener('click', function (event) {
        const trigger = event.target.closest('[data-reading-mode-trigger]');
        if (!trigger) {
            return;
        }

        stopPlayback(true);
        currentSegments = [];
        segmentDurations = [];
        segmentOffsets = [];
        currentSegmentIndex = 0;
        currentSegmentProgress = 0;
        elapsedSeconds = 0;
        totalDuration = 0;
        queuedStartSeconds = 0;
        updatePlayerUI();
        updateStatus('Sẵn sàng để nghe');
    });

    if (supportsSpeech) {
        populateVoiceOptions();
        applyStoredRate();

        if (typeof synth.onvoiceschanged !== 'undefined') {
            synth.onvoiceschanged = function () {
                populateVoiceOptions();
            };
        }
    }

    updatePlayerUI();
    if (!supportsSpeech) {
        updateStatus('Thiết bị này chưa hỗ trợ audio đọc sách.');
    }
})();
