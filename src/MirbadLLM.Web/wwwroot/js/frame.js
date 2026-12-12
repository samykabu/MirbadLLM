// The frame of every page (Components/Layout/MainLayout.razor): what the two bars need from the browser.
//  1. The top bar gives up content before it scrolls (redesign changes.md shell item 11; review SH-09). The
//     breakpoints of c.css cover the bar as the design drew it. Status chips, a two-digit count or a long label need
//     more room, so the bar is measured after every change and data-fit names what else has to go; c.css holds the
//     rule for each name. With several rows (under 640 px) nothing overflows and nothing is given up.
//     Checked in a browser by tools/ui-check/shellwidth.py, every 10 px from 320 to 1920.
//  2. On a narrow window the second bar scrolls sideways; the current page is brought into view.
(function () {
    'use strict';

    // What the top bar gives up, first to last: the order of the design's breakpoints (Find label 1,760 px, Activity
    // words 1,580, Gen 1,500, Ctrl K and the account name 1,360, readouts 1,240, goal names 1,000, brand word 700).
    // The words on the chips go one chip at a time, the first chip first, after the readouts (a chip's message is
    // nowhere else; the readouts are on Overview) and before the goal names: the menu keeps its names down to
    // 1,000 px whatever the chips say, and a chip keeps its name in its title and for a screen reader.
    var ORDER = ['find', 'activity', 'gen', 'kbd', 'account', 'readouts', 'chip1', 'chip2', 'chip3', 'goals', 'brand', 'tight'];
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

        // The last thing given up made the room. What went before it and is not needed comes back, the later in the
        // order first (two chips at 1366 px: the readouts go, and "admin" stays).
        for (var j = given.length - 2; j >= 0; j--) {
            var kept = given.slice(0, j).concat(given.slice(j + 1));
            write(bar, kept.join(' '));
            if (overflows(bar)) {
                write(bar, given.join(' '));
            } else {
                given = kept;
            }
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

    // The second bar is an interactive island: the circuit replaces the server's markup when it attaches, and marks
    // another page a moment after an enhanced navigation. Both are followed, or the bar would stay scrolled to its start.
    var watchedNav = null;
    var navObserver = new MutationObserver(showCurrentPage);
    var appObserver = new MutationObserver(function () {
        watchNav();
        showCurrentPage();
    });

    function watchNav() {
        var nav = document.querySelector('.c-subnav');
        if (nav === watchedNav) {
            return;
        }

        navObserver.disconnect();
        appObserver.disconnect();
        watchedNav = nav;
        if (nav) {
            navObserver.observe(nav, { subtree: true, attributes: true, attributeFilter: ['aria-current'] });
            appObserver.observe(nav.parentNode, { childList: true });
        }
    }

    function refresh() {
        watch();
        watchNav();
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
