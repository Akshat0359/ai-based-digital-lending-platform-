/*
 * VelocityCredit.Ui landing page animations.
 *
 * Exposes a `window.vcLanding` object with an `init()` method that sets up:
 *   - IntersectionObserver-based scroll reveal for elements with the `.vc-landing-reveal` class.
 *   - Sticky nav background toggle once the user scrolls past a threshold.
 *   - Count-up animation for numeric stats tagged with `[data-vc-count]`.
 *
 * The init method is idempotent and safe to call every time the landing page
 * is rendered (Blazor navigation re-runs `OnAfterRender`). All listeners and
 * observers are tracked and disposed by `dispose()` when leaving the page.
 */
(function () {
    'use strict';

    if (window.vcLanding && window.vcLanding.__initialized) {
        return;
    }

    var state = {
        observer: null,
        navEl: null,
        onScroll: null,
        scrollTicking: false,
        navIsScrolled: false,
        prefersReducedMotion: false
    };

    function setupReveal() {
        var all = document.querySelectorAll('.vc-landing-reveal');
        if (!all.length) {
            return;
        }

        // If the user prefers reduced motion, or the browser has no
        // IntersectionObserver, make every reveal visible immediately and
        // jump each count-up target straight to its final value. We never
        // want a stats grid stuck on placeholder zeros for these users.
        if (state.prefersReducedMotion || typeof IntersectionObserver === 'undefined') {
            all.forEach(function (el) {
                el.classList.add('is-visible');
                if (el.hasAttribute('data-vc-count')) {
                    finalizeCount(el);
                }
            });
            return;
        }

        // Only observe reveal targets that haven't already been revealed.
        // This keeps re-running init() idempotent without restarting
        // animations or count-ups that have already played.
        var targets = [];
        all.forEach(function (el) {
            if (!el.classList.contains('is-visible')) {
                targets.push(el);
            }
        });
        if (!targets.length) {
            return;
        }

        if (!state.observer) {
            state.observer = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    if (!entry.isIntersecting) {
                        return;
                    }
                    var el = entry.target;
                    var delay = parseInt(el.getAttribute('data-reveal-delay') || '0', 10);
                    if (delay > 0) {
                        setTimeout(function () { el.classList.add('is-visible'); }, delay);
                    } else {
                        el.classList.add('is-visible');
                    }
                    state.observer.unobserve(el);

                    if (el.hasAttribute('data-vc-count') && !el.hasAttribute('data-vc-count-done')) {
                        runCountUp(el);
                    }
                });
            }, { threshold: 0.15, rootMargin: '0px 0px -40px 0px' });
        }

        targets.forEach(function (el) { state.observer.observe(el); });
    }

    function setupNavScroll() {
        var nav = document.querySelector('.vc-landing-nav');
        if (!nav) {
            return;
        }
        state.navEl = nav;

        // Compute the desired scrolled state cheaply, then only touch the DOM
        // (className) when it actually transitions. The raw `scroll` event can
        // fire dozens of times per frame on a fast trackpad and toggling a
        // class that drives `backdrop-filter` on every event was a major
        // source of scroll jank near the top of the page.
        var applyScrolled = function () {
            state.scrollTicking = false;
            var shouldBeScrolled = window.scrollY > 16;
            if (shouldBeScrolled === state.navIsScrolled) {
                return;
            }
            state.navIsScrolled = shouldBeScrolled;
            if (shouldBeScrolled) {
                nav.classList.add('is-scrolled');
            } else {
                nav.classList.remove('is-scrolled');
            }
        };

        var onScroll = function () {
            if (state.scrollTicking) {
                return;
            }
            state.scrollTicking = true;
            requestAnimationFrame(applyScrolled);
        };

        if (state.onScroll) {
            window.removeEventListener('scroll', state.onScroll);
        }
        state.onScroll = onScroll;
        window.addEventListener('scroll', onScroll, { passive: true });

        // Sync the cached state with the DOM and apply the correct class on
        // first render. We seed `navIsScrolled` from the current class list
        // (rather than from window.scrollY) so re-running init() after a
        // dispose+re-render doesn't see a stale value, and applyScrolled
        // will only touch the DOM if the actual scroll position disagrees.
        state.navIsScrolled = nav.classList.contains('is-scrolled');
        applyScrolled();
    }

    function runCountUp(el) {
        var target = parseFloat(el.getAttribute('data-vc-count'));
        if (isNaN(target)) {
            return;
        }
        // Guard against double-runs when init() is called repeatedly.
        el.setAttribute('data-vc-count-done', '1');

        var duration = parseInt(el.getAttribute('data-vc-count-duration') || '1600', 10);
        var decimals = parseInt(el.getAttribute('data-vc-count-decimals') || '0', 10);
        var prefix = el.getAttribute('data-vc-count-prefix') || '';
        var suffix = el.getAttribute('data-vc-count-suffix') || '';

        if (state.prefersReducedMotion) {
            el.textContent = prefix + formatNumber(target, decimals) + suffix;
            return;
        }

        var start = performance.now();
        var step = function (now) {
            var progress = Math.min(1, (now - start) / duration);
            // easeOutCubic
            var eased = 1 - Math.pow(1 - progress, 3);
            var value = target * eased;
            el.textContent = prefix + formatNumber(value, decimals) + suffix;
            if (progress < 1) {
                requestAnimationFrame(step);
            } else {
                el.textContent = prefix + formatNumber(target, decimals) + suffix;
            }
        };
        requestAnimationFrame(step);
    }

    // Jump a count-up element straight to its final formatted value without
    // animation. Used by the reduced-motion / no-IntersectionObserver path
    // and by the init() error handler so stats never stay at their
    // placeholder zeros.
    function finalizeCount(el) {
        if (el.hasAttribute('data-vc-count-done')) {
            return;
        }
        var target = parseFloat(el.getAttribute('data-vc-count'));
        if (isNaN(target)) {
            return;
        }
        var decimals = parseInt(el.getAttribute('data-vc-count-decimals') || '0', 10);
        var prefix = el.getAttribute('data-vc-count-prefix') || '';
        var suffix = el.getAttribute('data-vc-count-suffix') || '';
        el.textContent = prefix + formatNumber(target, decimals) + suffix;
        el.setAttribute('data-vc-count-done', '1');
    }

    function formatNumber(value, decimals) {
        if (decimals > 0) {
            return value.toFixed(decimals);
        }
        return Math.round(value).toLocaleString();
    }

    function init() {
        try {
            state.prefersReducedMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
            setupReveal();
            setupNavScroll();
        } catch (err) {
            // Fail open: make all content visible and finalize any count-up
            // stats so nothing is trapped behind a broken animation path.
            var targets = document.querySelectorAll('.vc-landing-reveal');
            targets.forEach(function (el) {
                el.classList.add('is-visible');
                if (el.hasAttribute('data-vc-count')) {
                    finalizeCount(el);
                }
            });
            if (window.console && console.warn) {
                console.warn('vcLanding.init failed:', err);
            }
        }
    }

    function dispose() {
        if (state.observer) {
            state.observer.disconnect();
            state.observer = null;
        }
        if (state.onScroll) {
            window.removeEventListener('scroll', state.onScroll);
            state.onScroll = null;
        }
        state.scrollTicking = false;
        state.navIsScrolled = false;
        state.navEl = null;
    }

    window.vcLanding = {
        __initialized: true,
        init: init,
        dispose: dispose
    };
})();
