/*
 * VelocityCredit.Ui landing page animations.
 *
 * Exposes a `window.vcLanding` object with an `init()` method that sets up:
 *   - IntersectionObserver-based scroll reveal for elements with the `.vc-reveal` class.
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
        prefersReducedMotion: false
    };

    function setupReveal() {
        if (state.observer) {
            state.observer.disconnect();
        }

        var targets = document.querySelectorAll('.vc-reveal');
        if (!targets.length) {
            return;
        }

        if (state.prefersReducedMotion || typeof IntersectionObserver === 'undefined') {
            targets.forEach(function (el) { el.classList.add('is-visible'); });
            return;
        }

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

                if (el.hasAttribute('data-vc-count')) {
                    runCountUp(el);
                }
            });
        }, { threshold: 0.15, rootMargin: '0px 0px -40px 0px' });

        targets.forEach(function (el) { state.observer.observe(el); });
    }

    function setupNavScroll() {
        var nav = document.querySelector('.vc-landing-nav');
        if (!nav) {
            return;
        }
        state.navEl = nav;

        var update = function () {
            if (window.scrollY > 16) {
                nav.classList.add('is-scrolled');
            } else {
                nav.classList.remove('is-scrolled');
            }
        };

        if (state.onScroll) {
            window.removeEventListener('scroll', state.onScroll);
        }
        state.onScroll = update;
        window.addEventListener('scroll', update, { passive: true });
        update();
    }

    function runCountUp(el) {
        var target = parseFloat(el.getAttribute('data-vc-count'));
        if (isNaN(target)) {
            return;
        }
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
            // Fail open: make all content visible instead of trapping it behind animations.
            var targets = document.querySelectorAll('.vc-reveal');
            targets.forEach(function (el) { el.classList.add('is-visible'); });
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
        state.navEl = null;
    }

    window.vcLanding = {
        __initialized: true,
        init: init,
        dispose: dispose
    };
})();
