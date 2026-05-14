/* ============================================
   ZenRead - Admin Dashboard JS
   ============================================ */
(function () {
    'use strict';

    function formatDecimals() {
        document.querySelectorAll('[data-decimal]').forEach(function (el) {
            var val = parseFloat(el.textContent);
            if (!isNaN(val)) {
                el.textContent = val.toFixed(2);
            }
        });
    }

    function fetchLatest(url, options) {
        var separator = url.indexOf('?') !== -1 ? '&' : '?';
        var bustUrl = url + separator + 'v=' + Date.now();
        return fetch(bustUrl, options);
    }

    function showNotification(message, type) {
        type = type || 'info';

        var iconSvgs = {
            info: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><circle cx="12" cy="12" r="10"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/></svg>',
            success: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/></svg>',
            warning: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/></svg>',
            error: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><circle cx="12" cy="12" r="10"/><line x1="15" y1="9" x2="9" y2="15"/><line x1="9" y1="9" x2="15" y2="15"/></svg>'
        };

        var colors = {
            info: 'var(--zen-info)',
            success: 'var(--zen-success)',
            warning: 'var(--zen-warning)',
            error: 'var(--zen-error)'
        };

        var toast = document.createElement('div');
        toast.className = 'zen-toast ' + type;
        toast.innerHTML =
            '<div class="zen-toast-icon" style="color:' + colors[type] + '">' + iconSvgs[type] + '</div>' +
            '<div class="zen-toast-message">' + message + '</div>';

        document.body.appendChild(toast);

        setTimeout(function () {
            toast.style.opacity = '0';
            toast.style.transform = 'translateX(30px)';
            toast.style.transition = 'all 0.4s ease';
            setTimeout(function () { toast.remove(); }, 400);
        }, type === 'error' ? 8000 : 5000);
    }

    function refreshDashboardData() {
        fetchLatest('/api/admin/stats')
            .then(function () { })
            .catch(function () {
                showNotification('Khong the tai du lieu moi nhat luc nay.', 'warning');
            });
    }

    function initQuickActions() {
        document.querySelectorAll('[data-action]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var action = this.getAttribute('data-action');

                switch (action) {
                    case 'add-book':
                        showNotification('Tinh nang them sach moi dang duoc phat trien.', 'info');
                        break;
                    case 'export':
                        showNotification('Dang chuan bi file xuat du lieu...', 'info');
                        setTimeout(function () {
                            showNotification('Du lieu da duoc xuat thanh cong.', 'success');
                        }, 2000);
                        break;
                    case 'refresh':
                        refreshDashboardData();
                        showNotification('Dang cap nhat du lieu moi nhat...', 'info');
                        break;
                    default:
                        break;
                }
            });
        });
    }

    function initRelativeTime() {
        document.querySelectorAll('[data-timestamp]').forEach(function (el) {
            var ts = el.getAttribute('data-timestamp');
            if (ts) {
                var diff = Date.now() - new Date(ts).getTime();
                var mins = Math.floor(diff / 60000);
                var hours = Math.floor(mins / 60);
                var days = Math.floor(hours / 24);

                var text = '';
                if (mins < 1) text = 'Vua xong';
                else if (mins < 60) text = mins + ' phut truoc';
                else if (hours < 24) text = hours + ' gio truoc';
                else text = days + ' ngay truoc';

                el.textContent = text;
            }
        });
    }

    function initUploadForms() {
        document.querySelectorAll('[data-admin-upload-form]').forEach(function (form) {
            var status = form.querySelector('[data-upload-status]');
            var statusTitle = form.querySelector('[data-upload-status-title]');
            var statusText = form.querySelector('[data-upload-status-text]');
            var progressBar = form.querySelector('[data-upload-progress-bar]');
            var progressLabel = form.querySelector('[data-upload-progress-label]');
            var submitBtn = form.querySelector('[data-upload-submit]');

            function setProgress(percent, title, text) {
                var safePercent = Math.max(0, Math.min(100, percent || 0));
                if (status) status.hidden = false;
                if (progressBar) progressBar.style.width = safePercent + '%';
                if (progressLabel) progressLabel.textContent = Math.round(safePercent) + '%';
                if (statusTitle && title) statusTitle.textContent = title;
                if (statusText && text) statusText.textContent = text;
            }

            function setSubmitting(isSubmitting) {
                if (submitBtn) {
                    submitBtn.disabled = isSubmitting;
                    submitBtn.classList.toggle('is-loading', isSubmitting);
                }
                form.classList.toggle('is-uploading', isSubmitting);
            }

            form.addEventListener('submit', function (event) {
                event.preventDefault();

                var formData = new FormData(form);
                
                // Debug: Log form data keys
                console.log('[Admin JS] FormData keys:');
                for (var pair of formData.entries()) {
                    console.log('  ', pair[0], ':', pair[1] instanceof File ? pair[1].name : pair[1]);
                }
                
                var xhr = new XMLHttpRequest();
                var actionUrl = form.action;
                console.log('[Admin JS] Opening XHR to:', actionUrl);
                xhr.open(form.method || 'POST', actionUrl, true);
                xhr.setRequestHeader('X-Requested-With', 'XMLHttpRequest');

                var tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
                if (tokenInput) {
                    // Add token to header for ASP.NET Core
                    xhr.setRequestHeader('X-XSRF-TOKEN', tokenInput.value);
                    console.log('[Admin JS] Added token:', tokenInput.value.substring(0, 20) + '...');
                }
                
                // Read and log cookie
                var csrfCookie = document.cookie.split(';').find(c => c.trim().startsWith('XSRF-TOKEN'));
                if (csrfCookie) {
                    console.log('[Admin JS] Found XSRF-TOKEN cookie');
                } else {
                    console.log('[Admin JS] No XSRF-TOKEN cookie found');
                }
                
                console.log('[Admin JS] Form action:', form.action);
                console.log('[Admin JS] Form method:', form.method);

                setSubmitting(true);
                setProgress(0, 'Dang tai file len...', 'He thong dang gui PDF va anh bia len server.');

                xhr.upload.addEventListener('progress', function (progressEvent) {
                    if (progressEvent.lengthComputable) {
                        var percent = progressEvent.loaded / progressEvent.total * 100;
                        setProgress(percent, 'Dang tai file len...', 'File dang duoc upload. He thong se tu dong trich xuat noi dung sau khi tai xong.');
                    } else {
                        setProgress(35, 'Dang tai file len...', 'Dang gui du lieu len server...');
                    }
                });

                xhr.addEventListener('readystatechange', function () {
                    if (xhr.readyState !== 4) {
                        return;
                    }

                    console.log('[Admin JS] Response status:', xhr.status);
                    console.log('[Admin JS] Response:', xhr.responseText.substring(0, 500));

                    if (xhr.status >= 200 && xhr.status < 300) {
                        var response = {};

                        try {
                            response = JSON.parse(xhr.responseText || '{}');
                        } catch (error) {
                            response = {};
                        }

                        setProgress(100, 'Upload hoan tat', 'Noi dung sach da duoc tao tu dong. Dang mo trang doc...');
                        showNotification('Upload thanh cong. Noi dung sach da duoc cap nhat.', 'success');

                        var redirectUrl = response.redirectUrl || response.RedirectUrl || '/Admin';
                        setTimeout(function () {
                            window.location.href = redirectUrl;
                        }, 500);
                        return;
                    }

                    var message = 'Upload that bai. Vui long thu lai.';
                    try {
                        var errorResponse = JSON.parse(xhr.responseText || '{}');
                        if (errorResponse && errorResponse.message) {
                            message = errorResponse.message;
                        }
                    } catch (error) {
                        if (xhr.responseText) {
                            message = xhr.responseText.substring(0, 200);
                        }
                    }

                    setSubmitting(false);
                    setProgress(0, 'Upload khong thanh cong', message);
                    showNotification(message, 'error');
                });

                xhr.addEventListener('error', function () {
                    setSubmitting(false);
                    setProgress(0, 'Upload khong thanh cong', 'Khong the ket noi toi server.');
                    showNotification('Khong the ket noi toi server.', 'error');
                });

                xhr.addEventListener('loadstart', function () {
                    setProgress(5, 'Dang tai file len...', 'Khoi tao tien trinh upload.');
                });

                xhr.addEventListener('load', function () {
                    if (xhr.status >= 200 && xhr.status < 300) {
                        setProgress(100, 'Dang xu ly noi dung sach...', 'File da tai len thanh cong, he thong dang cap nhat.');
                    } else {
                        setSubmitting(false);
                    }
                });

                xhr.send(formData);
            });
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        formatDecimals();
        initQuickActions();
        initRelativeTime();
        initUploadForms();
    });

    window.ZenAdmin = {
        showNotification: showNotification,
        fetchLatest: fetchLatest,
        formatDecimals: formatDecimals
    };
})();
