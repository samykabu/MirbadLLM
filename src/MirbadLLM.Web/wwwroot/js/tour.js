// The guided tour and one-time page tips. Plain DOM, no framework: the layout is statically rendered, so the tour
// lives here beside shell.js. Steps point at real elements by their data-tour name; a step whose element is not on
// the page (an unenrolled fleet has no node list, a fleet with no models has no Start button) is skipped, never
// faked. "Done" and "seen" flags are per-browser conveniences in localStorage; nothing here is required for the
// app to work, and every storage access is guarded.
//
// The tour never starts by itself (review SH-01). It starts from any element that carries data-tour-start (the Help
// menu, the first-run card of the Overview). While a banner needs an action from the operator ([data-needs-action])
// it does not start: it says so in the tip slot and starts when the banner is gone. Its card is a small dialog
// beside the element it explains; the page stays visible and usable, and the card is never placed over a banner.
(function () {
    'use strict';

    var DONE_KEY = 'mirbadllm-tour';
    var TIP_KEY = 'mirbadllm-tips';

    // A banner the card must not cover; the first selector is the contract (BUILD-PHASE1.md, contract 4), the second the
    // class every banner writes (Layout/MaintenanceBanner, TakeoverBanner, RecoveryBanner, the connection banner).
    var NEEDS_ACTION = '[data-needs-action]';
    var BANNERS = NEEDS_ACTION + ', .c-banner';

    // Nine steps that follow the five goals (review SH-02).
    // route: where the step's element lives ('' = any page). anchors: tried in order, first visible wins.
    var STEPS = [
        {
            route: '',
            anchors: ['[data-tour="goals"]'],
            title: 'Find your way by goal',
            body: 'Overview, Serve, Evaluate, Operate, Access; each goal\'s pages are in the row under it.'
        },
        {
            route: '',
            anchors: ['[data-tour="activity"]'],
            title: 'What needs you',
            body: 'The counts in the menu and the Activity panel name every failure and running job.'
        },
        {
            route: '/',
            anchors: ['[data-tour="overview-headroom"]'],
            title: 'Memory a new model can get',
            body: 'Memory is the scarce resource. Each node row splits what MirbadLLM models hold, what other programs use and what is left. "For a new model" is free memory minus the reserve: the number the fit check uses before a start.'
        },
        {
            route: '/',
            anchors: ['[data-tour="overview-service-level"]'],
            title: 'Service level at a glance',
            body: 'Availability, error budget and latency, each with a word for where it stands.'
        },
        {
            route: '/models',
            anchors: ['[data-tour="model-start"]', '[data-tour="models-list"]'],
            title: 'Run a model',
            body: 'Serve › Models: state, node, runtime and budget on every row, Start and Stop in place.'
        },
        {
            route: '/models',
            anchors: ['[data-tour="add-model"]'],
            title: 'Add a model',
            body: 'Pick the node first, then the checkpoint; the fit check says by how much it does not fit.'
        },
        {
            route: '/nodes',
            anchors: ['[data-tour="nodes-add"]'],
            title: 'Grow the fleet',
            body: 'Operate › Nodes: Add node gives a one-line install command; a new node waits for approval.'
        },
        {
            route: '/access',
            anchors: ['[data-tour="access-base-url"]'],
            title: 'One endpoint for every model',
            body: 'Access › Connect: the base URL and a ready-made client config.'
        },
        {
            route: '',
            anchors: ['[data-tour="help"]'],
            title: 'That is the tour',
            body: 'Replay it from Help. Press ? for the keyboard shortcuts.'
        }
    ];

    var TIPS = {
        tune: {
            title: 'Tune',
            text: 'New to tuning? Pick a goal: the search finds a faster setting and never applies anything without asking.'
        },
        overview: {
            title: 'Overview',
            text: 'Pick the time window (5, 15 or 60 min) and a node under Scope; press Readout on a model. History is kept for one hour.'
        }
    };

    var ICON_CLOSE = '<svg class="icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M18 6 6 18M6 6l12 12"/></svg>';
    var ICON_INFO = '<svg class="icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><circle cx="12" cy="12" r="9"/><path d="M12 16v-4.5M12 8h.01"/></svg>';

    function read(key) {
        try { return localStorage.getItem(key); } catch (e) { return null; }
    }

    function write(key, value) {
        try { localStorage.setItem(key, value); } catch (e) { /* storage unavailable: the tour still works for this view */ }
    }

    function visible(el) {
        if (!el) { return false; }
        var r = el.getBoundingClientRect();
        if (r.width === 0 && r.height === 0) { return false; }
        var style = getComputedStyle(el);
        return style.visibility !== 'hidden' && style.display !== 'none';
    }

    function firstVisible(selector) {
        var list = document.querySelectorAll(selector);
        for (var i = 0; i < list.length; i++) {
            if (visible(list[i])) { return list[i]; }
        }
        return null;
    }

    function findAnchor(step) {
        for (var i = 0; i < step.anchors.length; i++) {
            var el = firstVisible(step.anchors[i]);
            if (el) { return el; }
        }
        return null;
    }

    function currentPath() {
        var base = document.baseURI ? new URL(document.baseURI).pathname : '/';
        var path = location.pathname;
        if (base !== '/' && path.indexOf(base) === 0) { path = '/' + path.slice(base.length); }
        return path.replace(/\/+$/, '') || '/';
    }

    function navigate(route) {
        var target = route.replace(/^\//, '');
        if (window.Blazor && typeof window.Blazor.navigateTo === 'function') {
            window.Blazor.navigateTo(target);
        } else {
            location.href = target || '.';
        }
    }

    function waitFor(step, timeoutMs) {
        return new Promise(function (resolve) {
            var started = Date.now();
            (function poll() {
                var el = findAnchor(step);
                if (el) { resolve(el); return; }
                if (Date.now() - started > timeoutMs) { resolve(null); return; }
                setTimeout(poll, 120);
            })();
        });
    }

    function tourRoot() {
        return document.getElementById('tour-root') || document.body;
    }

    function tipSlot() {
        return document.getElementById('tip-slot') || tourRoot();
    }

    var layer = null;
    var index = -1;
    var restoreFocus = null;

    function card() {
        return layer ? layer.querySelector('[data-tour-card]') : null;
    }

    // The card is option C's dialog (c.css: "c-dlg"), shown without a backdrop so the page beside it stays in use. Its
    // place on the screen is set here, as inline layout; the ring marks the element the step explains.
    function build() {
        layer = document.createElement('div');
        layer.className = 'c-ui';
        layer.setAttribute('data-testid', 'tour');
        layer.innerHTML =
            '<div data-tour-ring aria-hidden="true" style="position:fixed;z-index:44;display:none;pointer-events:none;border-radius:var(--ss-radius);outline:2px solid var(--ss-accent);outline-offset:2px"></div>' +
            '<dialog class="c-dlg" data-tour-card aria-labelledby="tour-title" aria-describedby="tour-body" style="position:fixed;z-index:45;margin:0;right:auto;bottom:auto;width:min(460px,calc(100vw - 32px))">' +
            '  <header><span class="c-caps" data-tour-count data-testid="tour-count" style="white-space:nowrap"></span><h2 id="tour-title"></h2>' +
            '    <button type="button" class="c-btn c-btn--ghost c-btn--icon" data-tour-skip aria-label="Close the tour">' + ICON_CLOSE + '</button></header>' +
            '  <div class="c-db"><p id="tour-body" style="margin:0"></p></div>' +
            '  <footer style="flex-wrap:wrap"><span class="c-left"><kbd>←</kbd> <kbd>→</kbd> move · <kbd>Esc</kbd> closes</span>' +
            '    <button type="button" class="c-btn" data-tour-skip data-testid="tour-skip">Skip the tour</button>' +
            '    <button type="button" class="c-btn" data-tour-back data-testid="tour-back">Back</button>' +
            '    <button type="button" class="c-btn c-btn--primary" data-tour-next data-testid="tour-next">Next</button></footer>' +
            '</dialog>';
        tourRoot().appendChild(layer);
        layer.querySelectorAll('[data-tour-skip]').forEach(function (b) { b.addEventListener('click', function () { end(true); }); });
        layer.querySelector('[data-tour-back]').addEventListener('click', function () { go(index - 1, -1); });
        layer.querySelector('[data-tour-next]').addEventListener('click', function () { go(index + 1, 1); });
    }

    function overlaps(a, b) {
        return a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
    }

    function bannerBoxes() {
        var boxes = [];
        document.querySelectorAll(BANNERS).forEach(function (banner) {
            if (visible(banner)) { boxes.push(banner.getBoundingClientRect()); }
        });
        return boxes;
    }

    // Beside the element: right of it, else under it, above it, left of it; the first place that is inside the window
    // and covers neither the element nor a banner. With no such place the card goes to the bottom of the window, and
    // under the banners when that would still cover one.
    function place(el) {
        var ring = layer.querySelector('[data-tour-ring]');
        var box = card();
        var r = el.getBoundingClientRect();
        ring.style.display = 'block';
        ring.style.left = r.left + 'px';
        ring.style.top = r.top + 'px';
        ring.style.width = r.width + 'px';
        ring.style.height = r.height + 'px';

        var vw = document.documentElement.clientWidth;
        var vh = document.documentElement.clientHeight;
        var cw = box.offsetWidth || 460;
        var ch = box.offsetHeight || 180;
        var gap = 12;
        var edge = 16;
        var banners = bannerBoxes();

        function clampX(x) { return Math.min(Math.max(edge, x), Math.max(edge, vw - cw - edge)); }
        function clampY(y) { return Math.min(Math.max(edge, y), Math.max(edge, vh - ch - edge)); }
        function fits(spot) {
            var area = { left: spot.left, top: spot.top, right: spot.left + cw, bottom: spot.top + ch };
            if (area.left < edge || area.top < edge || area.right > vw - edge || area.bottom > vh - edge) { return false; }
            if (overlaps(area, r)) { return false; }
            return !banners.some(function (b) { return overlaps(area, b); });
        }

        var spots = [
            { left: r.right + gap, top: clampY(r.top) },
            { left: clampX(r.left), top: r.bottom + gap },
            { left: clampX(r.left), top: r.top - gap - ch },
            { left: r.left - gap - cw, top: clampY(r.top) },
            { left: vw - cw - edge, top: vh - ch - edge },
            { left: edge, top: vh - ch - edge }
        ];
        var spot = null;
        for (var i = 0; i < spots.length && !spot; i++) {
            if (fits(spots[i])) { spot = spots[i]; }
        }

        if (!spot) {
            var under = banners.reduce(function (low, b) { return Math.max(low, b.bottom); }, 0);
            spot = { left: clampX(vw - cw - edge), top: Math.max(under + gap, clampY(vh - ch - edge)) };
        }

        box.style.left = Math.round(spot.left) + 'px';
        box.style.top = Math.round(spot.top) + 'px';
    }

    function render(el) {
        var step = STEPS[index];
        var box = card();
        layer.querySelector('[data-tour-count]').textContent = 'Step ' + (index + 1) + ' of ' + STEPS.length;
        box.querySelector('#tour-title').textContent = step.title;
        box.querySelector('#tour-body').textContent = step.body;
        layer.querySelector('[data-tour-back]').disabled = index === 0;
        var next = layer.querySelector('[data-tour-next]');
        next.textContent = index === STEPS.length - 1 ? 'Finish' : 'Next';
        var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: reduce ? 'auto' : 'smooth' });
        setTimeout(function () {
            if (!layer) { return; }
            if (!box.open) { box.show(); }
            place(el);
            next.focus({ preventScroll: true });
            track(el);
        }, reduce ? 0 : 260);
    }

    // Keep the ring and the card with their element while a smooth scroll settles or a live update shifts the layout:
    // one rAF loop that re-places only when the element's box or a banner moved, stopped when the step or the tour ends.
    var tracking = 0;
    function track(el) {
        var id = ++tracking;
        var last = '';
        (function frame() {
            if (!layer || id !== tracking) { return; }
            if (!el.isConnected) {
                // Blazor replaced the element (a component's first markup when its circuit starts): follow the new one.
                var again = findAnchor(STEPS[index]);
                if (!again) { requestAnimationFrame(frame); return; }
                el = again;
            }
            var r = el.getBoundingClientRect();
            var key = Math.round(r.left) + ',' + Math.round(r.top) + ',' + Math.round(r.width) + ',' + Math.round(r.height) + ',' + bannerBoxes().length;
            if (key !== last) { last = key; place(el); }
            requestAnimationFrame(frame);
        })();
    }

    function go(next, direction) {
        if (next >= STEPS.length) { end(false); return; }
        if (next < 0) { return; }
        index = next;
        var step = STEPS[index];
        var route = step.route;
        var nav = route && currentPath() !== route ? (navigate(route), true) : false;
        tracking++;
        layer.querySelector('[data-tour-ring]').style.display = 'none';
        waitFor(step, nav ? 6000 : 400).then(function (el) {
            if (!layer || index !== next) { return; }
            if (!el) { go(next + direction, direction); return; } // not on this page or this fleet: skip, never fake
            render(el);
        });
    }

    // Another layer holds the keyboard: a dialog, Find, the Activity panel or an open menu.
    function keyboardHeld() {
        if (document.querySelector('dialog[open]:not([data-tour-card]), [data-find].c-open, [data-activity].c-open')) { return true; }
        try { return !!document.querySelector('[popover]:popover-open'); } catch (e) { return false; }
    }

    // Esc closes the tour. Enter or the right arrow is Next and the left arrow is Back while the focus is in the card
    // or nowhere; a field, a tab row or a link of the page keeps its own keys.
    function onKey(e) {
        if (!layer || e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey || keyboardHeld()) { return; }
        if (e.key === 'Escape') { e.preventDefault(); end(true); return; }
        var box = card();
        var target = e.target instanceof Element ? e.target : null;
        var free = !target || target === document.body || target === document.documentElement || (box && box.contains(target));
        if (!free) { return; }
        if (e.key === 'ArrowRight') { e.preventDefault(); go(index + 1, 1); }
        else if (e.key === 'ArrowLeft') { e.preventDefault(); go(index - 1, -1); }
        else if (e.key === 'Enter' && !(target && target.closest('button, a'))) { e.preventDefault(); go(index + 1, 1); }
    }

    function onResize() {
        if (!layer || index < 0) { return; }
        var el = findAnchor(STEPS[index]);
        if (el) { place(el); }
    }

    function start(trigger) {
        if (layer) { return; }
        stopWaiting();
        restoreFocus = trigger || document.activeElement;
        build();
        window.addEventListener('keydown', onKey, true);
        window.addEventListener('resize', onResize);
        window.addEventListener('scroll', onResize, true);
        go(0, 1);
    }

    function end(skipped) {
        write(DONE_KEY, skipped ? 'skipped' : 'done');
        window.removeEventListener('keydown', onKey, true);
        window.removeEventListener('resize', onResize);
        window.removeEventListener('scroll', onResize, true);
        tracking++;
        if (layer) { layer.remove(); layer = null; }
        index = -1;
        // What started the tour may be an entry of a menu that has closed since: then the Help button, which holds it.
        var back = visible(restoreFocus) ? restoreFocus : firstVisible('[data-tour="help"]');
        if (back && typeof back.focus === 'function') { back.focus(); }
        restoreFocus = null;
        showTips();
    }

    // Asked for while a banner needs the operator: the tour waits and says why (review SH-01: a first-run aid never
    // hides a live attention state). It starts when no such banner is left, unless "Do not start" was pressed.
    var waiting = null;
    var waitTimer = 0;

    function stopWaiting() {
        if (waitTimer) { clearInterval(waitTimer); waitTimer = 0; }
        if (waiting) { waiting.remove(); waiting = null; }
    }

    function request(trigger) {
        if (layer) { return; }
        if (!firstVisible(NEEDS_ACTION)) { start(trigger); return; }
        if (waiting) { return; }
        waiting = document.createElement('div');
        waiting.className = 'c-ui c-callout c-callout--info';
        waiting.setAttribute('role', 'status');
        waiting.setAttribute('data-testid', 'tour-waiting');
        waiting.innerHTML = ICON_INFO +
            '<div class="c-ct">The tour waits</div>' +
            '<div class="c-cb c-why">A notice on this page needs you first. The tour starts when that notice is gone.</div>' +
            '<div class="c-btns"><button type="button" class="c-btn c-btn--sm" data-tour-wait-cancel>Do not start</button></div>';
        waiting.querySelector('[data-tour-wait-cancel]').addEventListener('click', function () {
            stopWaiting();
            if (trigger && document.body.contains(trigger) && typeof trigger.focus === 'function') { trigger.focus(); }
        });
        tipSlot().appendChild(waiting);
        waitTimer = setInterval(function () {
            if (!firstVisible(NEEDS_ACTION)) { start(trigger); }
        }, 500);
    }

    // One-time tips: a page that carries an element with data-tip="<key>" shows a dismissible note the first time it
    // is opened. The note lands in the layout's tip slot, above the page and never inside Blazor-rendered markup, so
    // it cannot disturb the renderer's DOM diffing; it leaves with the page.
    var tipEl = null;

    function showTips() {
        if (layer) { return; }
        var seen = {};
        try { seen = JSON.parse(read(TIP_KEY) || '{}') || {}; } catch (e) { seen = {}; }
        var host = null;
        document.querySelectorAll('[data-tip]').forEach(function (h) {
            var k = h.getAttribute('data-tip');
            if (!host && TIPS[k] && !seen[k]) { host = h; }
        });
        var key = host ? host.getAttribute('data-tip') : null;
        if (tipEl && tipEl.getAttribute('data-key') !== key) { tipEl.remove(); tipEl = null; }
        if (!key || tipEl) { return; }
        tipEl = document.createElement('div');
        tipEl.className = 'c-ui c-callout c-callout--info';
        tipEl.setAttribute('role', 'note');
        tipEl.setAttribute('data-key', key);
        tipEl.setAttribute('data-testid', 'tip-' + key);
        tipEl.innerHTML = ICON_INFO +
            '<div class="c-ct"></div><div class="c-cb c-why"></div>' +
            '<div class="c-btns"><button type="button" class="c-btn c-btn--sm" data-tip-close>Got it</button></div>';
        tipEl.querySelector('.c-ct').textContent = TIPS[key].title;
        tipEl.querySelector('.c-why').textContent = TIPS[key].text;
        tipEl.querySelector('[data-tip-close]').addEventListener('click', function () {
            seen[key] = true;
            write(TIP_KEY, JSON.stringify(seen));
            tipEl.remove();
            tipEl = null;
        });
        tipSlot().appendChild(tipEl);
    }

    document.addEventListener('click', function (e) {
        var trigger = e.target.closest && e.target.closest('[data-tour-start]');
        if (trigger && !trigger.closest('[data-testid="tour"]')) { e.preventDefault(); request(trigger); }
    });

    // A page was opened: only the tips. The tour starts from a data-tour-start element, never from here.
    function onPage() {
        showTips();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', onPage);
    } else {
        onPage();
    }

    function hookEnhancedLoad() {
        if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
            window.Blazor.addEventListener('enhancedload', onPage);
            return true;
        }
        return false;
    }

    if (!hookEnhancedLoad()) {
        var tries = 0;
        var timer = setInterval(function () { if (hookEnhancedLoad() || ++tries > 50) { clearInterval(timer); } }, 200);
    }

    // Interactive islands render after load; pick up tip hosts that appear later.
    new MutationObserver(function () { showTips(); }).observe(document.documentElement, { childList: true, subtree: true });

    window.mirbadllmTour = { start: request, reset: function () { write(DONE_KEY, ''); } };
})();
