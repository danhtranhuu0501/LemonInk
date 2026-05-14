(function () {
    'use strict';

    // ══════════════════════════════════════
    // TOC LINKS & SCROLL SPY
    // ══════════════════════════════════════
    const links = Array.from(document.querySelectorAll('[data-reading-toc-link]'));
    if (links.length) {
        const sections = links
            .map((link) => {
                const href = link.getAttribute('href') || '';
                return href.startsWith('#') ? document.querySelector(href) : null;
            })
            .filter(Boolean);

        if (sections.length) {
            const setActive = (id) => {
                links.forEach((link) => {
                    link.classList.toggle('is-active', link.getAttribute('href') === `#${id}`);
                });
            };

            const rail = document.querySelector('.zen-reading-toc-rail');
            const fab = document.getElementById('zenReadingTocFab');

            const setPanelOpen = (isOpen) => {
                if (!rail) return;
                rail.classList.toggle('is-open', isOpen);
            };

            if (fab) {
                fab.addEventListener('click', (e) => {
                    e.stopPropagation();
                    const isOpen = rail.classList.contains('is-open');
                    setPanelOpen(!isOpen);
                });
            }

            document.addEventListener('click', (e) => {
                if (rail && rail.classList.contains('is-open')) {
                    const clickedFab = fab ? fab.contains(e.target) : false;
                    if (!rail.contains(e.target) && !clickedFab) {
                        setPanelOpen(false);
                    }
                }
            });

            // Smooth scroll on link click
            links.forEach(link => {
                link.addEventListener('click', (e) => {
                    e.preventDefault();
                    const href = link.getAttribute('href');
                    const target = document.querySelector(href);
                    if (target) {
                        target.scrollIntoView({
                            behavior: 'smooth',
                            block: 'start'
                        });
                        setPanelOpen(false);
                    }
                });
            });

            if ('IntersectionObserver' in window) {
                const sectionObserver = new IntersectionObserver((entries) => {
                    const visible = entries
                        .filter((entry) => entry.isIntersecting)
                        .sort((a, b) => b.intersectionRatio - a.intersectionRatio)[0];

                    if (visible) setActive(visible.target.id);
                }, {
                    rootMargin: '-20% 0px -60% 0px',
                    threshold: [0.1]
                });

                sections.forEach((section) => sectionObserver.observe(section));

                const footer = document.querySelector('.zen-footer');
                if (footer && rail) {
                    const footerObserver = new IntersectionObserver((entries) => {
                        const isFooterVisible = entries[0].isIntersecting;
                        rail.classList.toggle('is-hidden', isFooterVisible);
                    }, {
                        rootMargin: '100px 0px 0px 0px',
                        threshold: 0
                    });
                    footerObserver.observe(footer);
                }
            }
        }
    }

    // ══════════════════════════════════════
    // PDF VIEWER CONTROLS
    // ══════════════════════════════════════
    const pdfFrame = document.querySelector('.zen-pdf-viewer-frame');
    if (pdfFrame) {
        const zoomInBtn = document.querySelector('[data-pdf-zoom="in"]');
        const zoomOutBtn = document.querySelector('[data-pdf-zoom="out"]');

        let currentZoom = 100;

        const getPdfUrl = () => {
            const src = pdfFrame.getAttribute('src') || '';
            return src.split('#')[0];
        };

        const updateZoom = (newZoom) => {
            currentZoom = Math.max(50, Math.min(200, newZoom));
            const baseUrl = getPdfUrl();
            const newSrc = `${baseUrl}#toolbar=0&navpanes=0&view=FitH&zoom=${currentZoom}`;
            pdfFrame.setAttribute('src', newSrc);
        };

        if (zoomInBtn) {
            zoomInBtn.addEventListener('click', () => updateZoom(currentZoom + 25));
        }

        if (zoomOutBtn) {
            zoomOutBtn.addEventListener('click', () => updateZoom(currentZoom - 25));
        }

        // Keyboard shortcuts for PDF
        document.addEventListener('keydown', (e) => {
            if (document.activeElement === pdfFrame) {
                if (e.key === '+' || e.key === '=') {
                    e.preventDefault();
                    updateZoom(currentZoom + 25);
                } else if (e.key === '-') {
                    e.preventDefault();
                    updateZoom(currentZoom - 25);
                }
            }
        });
    }

    // ══════════════════════════════════════
    // SMOOTH SCROLL ENHANCEMENT
    // ══════════════════════════════════════
    document.querySelectorAll('a[href^="#"]').forEach(anchor => {
        anchor.addEventListener('click', function (e) {
            const href = this.getAttribute('href');
            if (href === '#' || href.length <= 1) return;
            
            const target = document.querySelector(href);
            if (target) {
                e.preventDefault();
                target.scrollIntoView({
                    behavior: 'smooth',
                    block: 'start'
                });
                
                // Update URL without jumping
                history.pushState(null, null, href);
            }
        });
    });

    // ══════════════════════════════════════
    // STICKY HEADER ON SCROLL
    // ══════════════════════════════════════
    const readingContainer = document.querySelector('.zen-reading-container');
    const tocRail = document.querySelector('.zen-reading-toc-rail');
    
    if (readingContainer && tocRail) {
        let lastScrollY = window.scrollY;
        let ticking = false;

        const updateTocVisibility = () => {
            const scrollY = window.scrollY;
            const heroHeight = document.querySelector('.zen-reading-hero')?.offsetHeight || 0;
            
            if (scrollY > heroHeight + 200) {
                tocRail.classList.add('is-scrolled');
            } else {
                tocRail.classList.remove('is-scrolled');
            }
            
            lastScrollY = scrollY;
            ticking = false;
        };

        window.addEventListener('scroll', () => {
            if (!ticking) {
                requestAnimationFrame(updateTocVisibility);
                ticking = true;
            }
        }, { passive: true });
    }
})();
