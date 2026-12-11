// The frame of every page (Components/Layout/MainLayout.razor): what the two bars need from the browser.
//  1. The top bar gives up content before it scrolls (redesign changes.md shell item 11; review SH-09). The
//     breakpoints of c.css cover the bar as the design drew it. Status chips, a two-digit count or a long label need
//     more room, so the bar is measured after every change and data-fit names what else has to go; c.css holds the
//     rule for each name. With several rows (under 640 px) nothing overflows and nothing is given up.
//  2. On a narrow window the second bar scrolls sideways; the current page is brought into view.
(function () {
    'use strict';

    // What the top bar gives up, first to last (the same order as the rules in c.css).
    var ORDER = ['gen', 'find', 'readouts', 'kbd', 'activity', 'account', 'goals', 'brand', 'chips'];
    var fitted = '';
    var frame = 0;

    function topbar() {
        return document.querySelector('[data-topbar]');
    }

    function overflows(bar) {
        var limit = bar.getBoundingClientRect().right - (parseFloat(getComputedStyle(bar).paddingRight) || 0) + 0.5;
        for (var i = 0; i < bar.children.length; i++) {
            var box = bar.children[i].getBoundingClientRect();
            if (box.width > 0 && box.right > limit) {
                return true;
            }
        }

        return false;
    }

    function write(bar, value) {
        fitted = value;
        if (value) {
            if (bar.getAttribute('data-fit') !== value) {
                bar.setAttribute('data-fit', value);
            }
        } else if (bar.hasAttribute('data-fit')) {
            bar.removeAttribute('data-fit');
        }
    }

    function fit() {
        var bar = topbar();
        if (!bar) {
            return;
        }

        var given = [];
        write(bar, '');
        for (var i = 0; i < ORDER.length && overflows(bar); i++) {
            given.push(ORDER[i]);
            write(bar, given.join(' '));
        }
    }

    function schedule() {
        if (frame) {
            return;
        }

        frame = requestAnimationFrame(function () {
            frame = 0;
            fit();
        });
    }

    function showCurrentPage() {
        var nav = document.querySelector('.c-subnav');
        var current = nav ? nav.querySelector('a[aria-current=page]') : null;
        if (!current || nav.scrollWidth <= nav.clientWidth) {
            return;
        }

        var left = current.offsetLeft - nav.offsetLeft;
        if (left < nav.scrollLeft || left + current.offsetWidth > nav.scrollLeft + nav.clientWidth) {
            nav.scrollLeft = Math.max(0, left - 16);
        }
    }

    var watched = null;
    var observer = new MutationObserver(function (records) {
        var bar = topbar();
        for (var i = 0; i < records.length; i++) {
            var record = records[i];
            if (record.type === 'attributes') {
                // Enhanced navigation writes the server's markup back, which has no data-fit: put it back before the
                // next paint. A change this script made itself reads as equal and is left alone.
                if (bar && record.target === bar && (bar.getAttribute('data-fit') || '') !== fitted) {
                    write(bar, fitted);
                    schedule();
                }
            } else {
                schedule();
            }
        }
    });

    function watch() {
        var bar = topbar();
        if (bar === watched) {
            return;
        }

        observer.disconnect();
        watched = bar;
        if (bar) {
            observer.observe(bar, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['data-fit'] });
        }
    }

    function refresh() {
        watch();
        fit();
        showCurrentPage();
    }

    refresh();
    window.addEventListener('resize', schedule);
    window.addEventListener('load', refresh);
    if (document.fonts && document.fonts.ready && typeof document.fonts.ready.then === 'function') {
        document.fonts.ready.then(schedule);
    }

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', refresh);
    }
})();
