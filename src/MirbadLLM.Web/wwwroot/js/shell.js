// App shell behaviour that must work in the statically rendered layout (no Blazor events there):
// theme toggle, keeping the theme across Blazor enhanced navigation, the skip link, keyboard focus for tabs
// (no server round trip), row menus, the client-side clocks behind "Updated Xs ago" stamps, and the shell's
// layers and keys: the Activity panel, Find, the shortcuts list and the keyboard shortcuts, and the hold on leaving a
// page that has unsaved changes.
//
// Hooks a page or a banner may put on its own buttons and links (BUILD-PHASE1.md, contract 3):
//   data-activity-open   opens the Activity panel
//   data-find-open       opens Find
//   data-shortcuts-open  opens the shortcuts list
//   data-tour-start      starts the tour (js/tour.js)
//   data-leave-guard     "dirty" holds Back, Forward, links and shortcuts while a page has unsaved changes
//                        (drawn by Ui/LeaveGuard only; see "Leaving a page with unsaved changes" below)
// No address is written in this file: a key that leads somewhere reads its address from the shortcuts list
// (Layout/ShortcutsDialog.razor writes data-key and data-href from NavMap and ObjectLinks).
(function () {
    'use strict';

    var THEME_KEY = 'mirbadllm-theme';
    var root = document.documentElement;

    function storedTheme() {
        try {
            return localStorage.getItem(THEME_KEY);
        } catch (e) {
            return null;
        }
    }

    function preferredTheme() {
        var stored = storedTheme();
        if (stored === 'light' || stored === 'dark') {
            return stored;
        }

        return window.matchMedia && window.matchMedia('(prefers-color-scheme: light)').matches ? 'light' : 'dark';
    }

    // The theme in force for this document; survives storage being unavailable.
    var current = preferredTheme();

    function syncThemeButtons() {
        var dark = root.getAttribute('data-bs-theme') === 'dark';
        document.querySelectorAll('[data-theme-toggle]').forEach(function (button) {
            button.setAttribute('aria-pressed', dark ? 'true' : 'false');
        });
    }

    function applyTheme(theme) {
        current = theme;
        if (root.getAttribute('data-bs-theme') !== theme) {
            root.setAttribute('data-bs-theme', theme);
        }

        syncThemeButtons();
    }

    function toggleTheme() {
        var next = current === 'dark' ? 'light' : 'dark';
        try {
            localStorage.setItem(THEME_KEY, next);
        } catch (e) {
            // Storage unavailable: the theme still switches for this page view.
        }

        applyTheme(next);
    }

    // Enhanced navigation patches <html> to the server's markup, which has no theme attribute. Put it back
    // before the next paint (mutation observers run as microtasks), and again on 'enhancedload'.
    new MutationObserver(function () {
        if (root.getAttribute('data-bs-theme') !== current) {
            root.setAttribute('data-bs-theme', current);
        }
    }).observe(root, { attributes: true, attributeFilter: ['data-bs-theme'] });

    document.addEventListener('click', function (event) {
        var target = event.target instanceof Element ? event.target : null;
        if (target && target.closest('[data-theme-toggle]')) {
            toggleTheme();
        }
    });

    function afterNavigation() {
        applyTheme(current);
        closeActivity(false);
        closeFind(false);
        ['shortcuts-dialog', 'newchat-dialog'].forEach(function (id) {
            var dialog = document.getElementById(id);
            if (dialog && dialog.open) {
                dialog.close();
            }
        });
    }

    applyTheme(current);

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', afterNavigation);
    }

    // ---- Client-local time ----
    // The controller always renders "until ~HH:MM" instants in UTC (see UiFormat.IsoUtc/ClockTimeUtc and
    // Maintenance.Describe): any <time data-fmt="hm" datetime="...Z"> gets its text replaced here with the
    // viewer's own local HH:MM, read from the UTC instant in `datetime`. This runs for the initial paint,
    // after every enhanced (static) navigation, and via a MutationObserver so it also catches interactive
    // Blazor Server components (the maintenance banner, job progress) that patch the DOM over SignalR
    // rather than navigating.
    function formatLocalTimes(root) {
        (root || document).querySelectorAll('time[data-fmt="hm"]').forEach(function (el) {
            var iso = el.getAttribute('datetime');
            if (!iso || el.dataset.fmtDone === iso) {
                return;
            }

            var date = new Date(iso);
            if (isNaN(date.getTime())) {
                return;
            }

            el.textContent = date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false });
            el.dataset.fmtDone = iso;
        });
    }

    formatLocalTimes(document);

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', function () {
            formatLocalTimes(document);
        });
    }

    if (document.body) {
        new MutationObserver(function () {
            formatLocalTimes(document.body);
        }).observe(document.body, { childList: true, subtree: true, characterData: true });
    }

    // ---- Skip link ----
    // A hash link only scrolls (and Blazor's enhanced navigation intercepts it), so move focus explicitly: the
    // next Tab then continues from the page content, not from the top of the shell. Capture phase, so this
    // runs before Blazor's own link handling.
    document.addEventListener('click', function (event) {
        var link = event.target instanceof Element ? event.target.closest('[data-skip-link]') : null;
        if (!link) {
            return;
        }

        var main = document.getElementById('main');
        if (main) {
            event.preventDefault();
            main.focus();
            main.scrollIntoView({ block: 'start' });
        }
    }, true);

    // ---- A link to a tab of this page ----
    // A link to this page with only a new #name scrolls and the server never hears of it. When #name is a tab
    // that is not shown (a failed model keeps Placement in a tab), open the tab; the page does it on arrival.
    document.addEventListener('click', function (event) {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        var link = event.target instanceof Element ? event.target.closest('a[href*="#"]') : null;
        if (!link || link.hash.length < 2 || link.href.split('#')[0] !== location.href.split('#')[0]) return;
        var tab = document.getElementById('tab-' + link.hash.slice(1));
        if (tab && tab.getAttribute('role') === 'tab' && tab.getAttribute('aria-selected') !== 'true') tab.click();
    });

    // ---- Leaving a page with unsaved changes ----
    // A page with a form mounts Ui/LeaveGuard, which draws <span hidden data-leave-guard="dirty|clean"> holding a
    // <button data-leave-ask> (phase5/answers.md section 2). While one says "dirty":
    // - Back and Forward to another page: enhanced navigation would load it without NavigationLock hearing of it, so the
    //   step is held here and the page is asked (its button). When the page lets go it calls mirbadllmLeave.go(), which
    //   takes the step again and lets Blazor follow it. The step is held by the Navigation API (its navigate event comes
    //   before the address changes); when the browser does not let it be cancelled, the address is put back after the
    //   fact (popstate; Blazor then loads the page again and keeps its live form). Without the Navigation API (it gives
    //   the size of a step: enhanced navigation leaves history.state empty) Back and Forward are not held.
    // - A link, or a shortcut that leads somewhere: enhanced navigation is off for it, so the page loads in full and the
    //   browser asks (beforeunload, which the guard's NavigationLock sets), as for a reload or closing the tab.
    function dirtyGuard() {
        return document.querySelector('[data-leave-guard="dirty"]');
    }

    function pageOf(href) {
        return href.split('#')[0];
    }

    function entryIndex() {
        return window.navigation && navigation.currentEntry ? navigation.currentEntry.index : -1;
    }

    var shown = { index: entryIndex(), href: location.href };
    var held = null;     // the step the page is asked about: { key } (not taken yet) or { step } (taken and undone)
    var quietSteps = 0;  // our own steps back to the page: they are not a leave
    var letGo = false;   // the held step, taken again after the page said yes

    function askBeforeLeaving(guard, step) {
        held = step;
        var ask = guard.querySelector('[data-leave-ask]');
        if (ask) ask.click();
    }

    if (window.navigation) {
        navigation.addEventListener('navigate', function (event) {
            if (event.navigationType !== 'traverse' || letGo || quietSteps > 0 || !event.cancelable) return;
            var guard = dirtyGuard();
            if (!guard || pageOf(event.destination.url) === pageOf(location.href)) return;
            event.preventDefault();
            askBeforeLeaving(guard, { key: event.destination.key });
        });
    }

    window.addEventListener('popstate', function () {
        if (quietSteps > 0) {
            quietSteps--;
            return;
        }

        var guard = letGo ? null : dirtyGuard();
        letGo = false;
        var index = entryIndex();
        if (guard && pageOf(location.href) !== pageOf(shown.href) && index >= 0 && shown.index >= 0 && index !== shown.index) {
            quietSteps++;
            history.go(shown.index - index);
            askBeforeLeaving(guard, { step: index - shown.index });
            return;
        }

        shown = { index: index, href: location.href };
    });

    function remember() {
        shown = { index: entryIndex(), href: location.href };
    }

    window.addEventListener('hashchange', remember);
    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', remember);
    }

    window.addEventListener('click', function (event) {
        if (!(event.target instanceof Element) || !event.target.closest('a[href]')) return;
        if (dirtyGuard()) {
            document.body.setAttribute('data-enhance-nav', 'false');
        } else if (document.body.getAttribute('data-enhance-nav') === 'false') {
            document.body.removeAttribute('data-enhance-nav');
        }
    }, true);

    window.mirbadllmLeave = {
        go: function () {
            var step = held;
            held = null;
            if (!step) return;
            letGo = true;
            if (step.key) {
                navigation.traverseTo(step.key);
            } else {
                history.go(step.step);
            }
        }
    };

    // ---- Tabs: roving focus in the browser ----
    // Arrow keys / Home / End on a tab in any [data-roving-tabs] list move focus immediately, update the
    // roving tabindex and selection state for an instant visual, then click the tab so Blazor syncs the
    // selection (and the panel) from the server without focus waiting on that round trip.
    function rovingTabs(event) {
        if (event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }

        var tab = event.target instanceof Element ? event.target.closest('[role=tab]') : null;
        var list = tab ? tab.closest('[data-roving-tabs]') : null;
        if (!list) {
            return;
        }

        var tabs = Array.prototype.filter.call(list.querySelectorAll('[role=tab]'), function (t) {
            return !t.disabled && t.closest('[data-roving-tabs]') === list;
        });
        var index = tabs.indexOf(tab);
        if (index < 0 || tabs.length === 0) {
            return;
        }

        var next;
        switch (event.key) {
            case 'ArrowRight':
            case 'ArrowDown':
                next = tabs[(index + 1) % tabs.length];
                break;
            case 'ArrowLeft':
            case 'ArrowUp':
                next = tabs[(index - 1 + tabs.length) % tabs.length];
                break;
            case 'Home':
                next = tabs[0];
                break;
            case 'End':
                next = tabs[tabs.length - 1];
                break;
            default:
                return;
        }

        event.preventDefault();
        if (next === tab) {
            return;
        }

        tabs.forEach(function (t) {
            var on = t === next;
            t.setAttribute('tabindex', on ? '0' : '-1');
            t.setAttribute('aria-selected', on ? 'true' : 'false');
        });
        next.focus();
        next.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        next.click();
    }

    // Edge fades on a tab row that scrolls sideways (phones): which ends still have tabs beyond them.
    function updateTabFades(list) {
        var bar = list.parentElement;
        if (!bar) {
            return;
        }

        var max = list.scrollWidth - list.clientWidth;
        bar.classList.toggle('is-scroll-start', list.scrollLeft > 2);
        bar.classList.toggle('is-scroll-end', max - list.scrollLeft > 2);
    }

    var fadeFrame = 0;
    function scheduleTabFades() {
        if (fadeFrame) {
            return;
        }

        fadeFrame = requestAnimationFrame(function () {
            fadeFrame = 0;
            document.querySelectorAll('.tabs-list').forEach(updateTabFades);
        });
    }

    document.addEventListener('scroll', function (event) {
        if (event.target instanceof Element && event.target.classList.contains('tabs-list')) {
            updateTabFades(event.target);
        }
    }, true);
    window.addEventListener('resize', scheduleTabFades);

    // ---- "Updated Xs ago" ----
    // Live pages stamp when their data was loaded (data-live-at). The age counts on this browser's clock
    // from the moment a new stamp arrived, so it keeps counting (and turns stale) when the server stops
    // sending updates, and a server clock that is off doesn't skew it.
    var lastLiveUpdate = null;

    function noteStamp(el) {
        var iso = el.getAttribute('data-live-at');
        if (iso && el.dataset.seenIso !== iso) {
            el.dataset.seenIso = iso;
            el.dataset.seenAt = String(Date.now());
            lastLiveUpdate = Date.now();
        }
    }

    function formatAge(seconds) {
        if (seconds < 60) {
            return seconds + 's';
        }

        var minutes = Math.floor(seconds / 60);
        return minutes < 60 ? minutes + 'm ' + (seconds % 60) + 's' : Math.floor(minutes / 60) + 'h ' + (minutes % 60) + 'm';
    }

    function updateStamps() {
        var now = Date.now();
        document.querySelectorAll('[data-live-at]').forEach(function (el) {
            noteStamp(el);
            var text = el.querySelector('[data-live-text]');
            if (!text) {
                return;
            }

            var label;
            var stale = false;
            if (!el.getAttribute('data-live-at') || !el.dataset.seenAt) {
                label = 'Loading…';
            } else {
                var age = Math.max(0, Math.round((now - Number(el.dataset.seenAt)) / 1000));
                var interval = parseInt(el.getAttribute('data-live-interval') || '5', 10) || 5;
                stale = age > interval * 2 + 2;
                label = age < 2 ? 'Updated just now' : 'Updated ' + formatAge(age) + ' ago';
                if (stale) {
                    label += ' · not refreshing';
                }
            }

            if (text.textContent !== label) {
                text.textContent = label;
            }

            el.classList.toggle('is-stale', stale);
        });
    }

    window.mirbadllmLastLiveUpdate = function () {
        return lastLiveUpdate;
    };

    var counted = new WeakSet();
    function countUpSummary() {
        document.querySelectorAll('[data-count-up] .tile-number').forEach(function (el) {
            if (counted.has(el)) return;
            counted.add(el);
            var text = el.textContent;
            var value = Number(text.replace(/,/g, ''));
            if (!Number.isFinite(value) || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
            var decimals = (text.split('.')[1] || '').length;
            var started = performance.now();
            el.setAttribute('aria-label', text);
            function frame(now) {
                if (!el.isConnected) return;
                var progress = Math.min(1, (now - started) / 320);
                el.textContent = progress === 1 ? text : (value * progress).toLocaleString('en-US', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
                if (progress < 1) requestAnimationFrame(frame);
                else el.removeAttribute("aria-label");
            }
            requestAnimationFrame(frame);
        });
    }
    countUpSummary();

    updateStamps();
    setInterval(updateStamps, 1000);

    if (document.body) {
        new MutationObserver(function (records) {
            for (var i = 0; i < records.length; i++) {
                if (records[i].type === 'attributes' && records[i].target instanceof Element) {
                    noteStamp(records[i].target);
                }
            }

            countUpSummary();
            scheduleTabFades();
            syncLayers();
        }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-live-at'] });
    }

    scheduleTabFades();

    // ---- Row action menus (Ui/RowMenu.razor) ----
    // A menu button ([data-row-menu-trigger], popovertarget) opens a native popover menu ([data-row-menu],
    // role=menu) in the top layer, so a scrolling table panel never clips it. Everything happens here, in the
    // browser: aria-expanded follows the popover, opening focuses the first item (ArrowUp on the button: the
    // last), arrows / Home / End move between items, Esc and Tab close it and focus returns to the button.
    // Where CSS anchor positioning is unsupported the menu is placed under the button's right edge by hand.
    var anchorSupported = !!(window.CSS && CSS.supports && CSS.supports('position-anchor: --a'));
    var menuFocusLast = false;

    function menuItems(menu) {
        return Array.prototype.filter.call(menu.querySelectorAll('[role=menuitem]'), function (item) {
            return !item.disabled && item.getAttribute('aria-disabled') !== 'true';
        });
    }

    function menuTrigger(menu) {
        return menu.id ? document.querySelector('[data-row-menu-trigger][popovertarget="' + menu.id + '"]') : null;
    }

    function placeMenu(menu, trigger) {
        if (anchorSupported || !trigger || window.matchMedia('(max-width: 639.98px)').matches) {
            return;
        }

        var r = trigger.getBoundingClientRect();
        var width = menu.offsetWidth;
        var height = menu.offsetHeight;
        var left = Math.max(8, Math.min(r.right - width, window.innerWidth - width - 8));
        var top = r.bottom + 4;
        if (top + height > window.innerHeight - 8 && r.top - height - 4 > 8) {
            top = r.top - height - 4;
        }

        menu.style.inset = 'auto';
        menu.style.left = left + 'px';
        menu.style.top = top + 'px';
    }

    document.addEventListener('toggle', function (event) {
        var menu = event.target;
        if (!(menu instanceof Element) || !menu.matches('[data-row-menu]')) {
            return;
        }

        var trigger = menuTrigger(menu);
        var open = event.newState === 'open';
        if (trigger) {
            trigger.setAttribute('aria-expanded', open ? 'true' : 'false');
        }

        if (open) {
            placeMenu(menu, trigger);
            var items = menuItems(menu);
            var first = menuFocusLast ? items[items.length - 1] : items[0];
            menuFocusLast = false;
            if (first) {
                first.focus();
            }
        }
    }, true);

    document.addEventListener('keydown', function (event) {
        var target = event.target instanceof Element ? event.target : null;
        if (!target || event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        var trigger = target.closest('[data-row-menu-trigger]');
        if (trigger && (event.key === 'ArrowDown' || event.key === 'ArrowUp')) {
            var targetMenu = document.getElementById(trigger.getAttribute('popovertarget'));
            if (targetMenu && typeof targetMenu.showPopover === 'function' && !targetMenu.matches(':popover-open')) {
                event.preventDefault();
                menuFocusLast = event.key === 'ArrowUp';
                targetMenu.showPopover();
            }

            return;
        }

        var menu = target.closest('[data-row-menu]');
        if (!menu) {
            return;
        }

        var items = menuItems(menu);
        var index = items.indexOf(target.closest('[role=menuitem]'));
        var next = null;
        switch (event.key) {
            case 'ArrowDown': next = items[(index + 1) % items.length]; break;
            case 'ArrowUp': next = items[(index - 1 + items.length) % items.length]; break;
            case 'Home': next = items[0]; break;
            case 'End': next = items[items.length - 1]; break;
            case 'Escape':
            case 'Tab':
                if (event.key === 'Escape') {
                    event.preventDefault();
                }

                menu.hidePopover();
                var back = menuTrigger(menu);
                if (back) {
                    back.focus();
                }

                return;
            case ' ':
                // Space activates a link item like Enter does.
                if (index >= 0) {
                    event.preventDefault();
                    items[index].click();
                }

                return;
            default:
                return;
        }

        event.preventDefault();
        if (next) {
            next.focus();
        }
    });

    // Picking an item closes the menu (a same-page link would otherwise leave it open).
    document.addEventListener('click', function (event) {
        var item = event.target instanceof Element ? event.target.closest('[data-row-menu] [role=menuitem]') : null;
        var menu = item ? item.closest('[data-row-menu]') : null;
        if (menu && menu.matches(':popover-open')) {
            menu.hidePopover();
        }
    });

    // ---- Shared by the layers and the keys ----
    function isTyping(el) {
        if (!(el instanceof Element)) {
            return false;
        }

        if (el.isContentEditable) {
            return true;
        }

        var tag = el.tagName;
        if (tag === 'TEXTAREA' || tag === 'SELECT') {
            return true;
        }

        if (tag !== 'INPUT') {
            return false;
        }

        var type = (el.getAttribute('type') || 'text').toLowerCase();
        return ['checkbox', 'radio', 'button', 'submit', 'reset', 'range', 'color', 'file'].indexOf(type) < 0;
    }

    function go(path) {
        var url = new URL(path, document.baseURI).href;
        if (window.Blazor && typeof window.Blazor.navigateTo === 'function' && !dirtyGuard()) {
            window.Blazor.navigateTo(url);
        } else {
            location.href = url;
        }
    }

    function visible(el) {
        return !!el && el.getClientRects().length > 0;
    }

    // The stops Tab makes inside a layer.
    function tabStops(root) {
        return Array.prototype.filter.call(
            root.querySelectorAll('a[href]:not([tabindex="-1"]), button:not([disabled]), input:not([disabled]), [tabindex="0"]'), visible);
    }

    function keepTabInside(root, event) {
        var stops = tabStops(root);
        if (stops.length === 0) {
            event.preventDefault();
            return;
        }

        var first = stops[0];
        var last = stops[stops.length - 1];
        var at = document.activeElement;
        if (event.shiftKey && (at === first || !root.contains(at))) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && (at === last || !root.contains(at))) {
            event.preventDefault();
            first.focus();
        }
    }

    // A dialog that holds the keyboard. The tour's card is a dialog too, but the page stays in use beside it.
    function openDialog() {
        return document.querySelector('dialog[open]:not([data-tour-card])');
    }

    // A layer closed: focus goes back to what opened it (to), or to the fallback when that is gone (Blazor replaced
    // it). With neither, or when a link was followed (to is null), the focus still leaves the closed layer: a key
    // pressed next would otherwise be typed into a hidden field.
    function leaveLayer(layer, to, fallback) {
        if (to && (to === document.body || !document.body.contains(to) || !visible(to))) {
            to = fallback ? document.querySelector(fallback) : null;
        }

        if (to && typeof to.focus === 'function') {
            to.focus();
        }

        var at = document.activeElement;
        if (layer && at && layer.contains(at) && typeof at.blur === 'function') {
            at.blur();
        }
    }

    // ---- Activity panel (Layout/ActivityPanel.razor) ----
    // The panel's lists are kept current by Blazor; whether it is open is decided here, so it opens at once and
    // works without the circuit. Open: the Activity button, the "." key, any [data-activity-open]. Close: Esc, its
    // Close button, a press outside (the scrim), following a link in it. Focus moves into the panel, Tab stays in
    // it, and focus returns to what opened it.
    var activityIsOpen = false;
    var activityOpener = null;

    function activityPanel() {
        return document.querySelector('[data-activity]');
    }

    function showActivity(open) {
        var panel = activityPanel();
        if (!panel) {
            return false;
        }

        panel.classList.toggle('c-open', open);
        if (open) {
            panel.removeAttribute('aria-hidden');
        } else {
            panel.setAttribute('aria-hidden', 'true');
        }

        var scrim = document.querySelector('[data-activity-scrim]');
        if (scrim) {
            scrim.classList.toggle('c-open', open);
        }

        document.querySelectorAll('[data-activity-open][aria-haspopup]').forEach(function (button) {
            button.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
        return true;
    }

    function openActivity(opener) {
        if (activityIsOpen || openDialog()) {
            return;
        }

        var back = findIsOpen ? findOpener : opener || document.activeElement;
        closeFind(false);
        if (!showActivity(true)) {
            return;
        }

        activityIsOpen = true;
        activityOpener = back;
        var panel = activityPanel();
        (panel.querySelector('[data-activity-close]') || panel).focus({ preventScroll: true });
    }

    function closeActivity(restoreFocus) {
        if (!activityIsOpen) {
            return;
        }

        activityIsOpen = false;
        showActivity(false);
        var opener = activityOpener;
        activityOpener = null;
        leaveLayer(activityPanel(), restoreFocus ? opener : null, '[data-activity-open]');
    }

    function toggleActivity(event) {
        event.preventDefault();
        if (activityIsOpen) {
            closeActivity(true);
        } else {
            openActivity(document.activeElement);
        }
    }

    // ---- Find (Layout/FindPalette.razor) ----
    // The lines are kept current by Blazor; opening, filtering and moving happen here. Open: Ctrl K (also while
    // typing in a field), "/" on a page without a filter, any [data-find-open]. Typing filters (every word typed
    // must be in the line), the arrow keys move, Enter opens the line, Esc or a press outside closes, and focus
    // returns to where it was. The input keeps the focus; the line the arrows are on is its aria-activedescendant.
    var findIsOpen = false;
    var findOpener = null;

    function findRoot() {
        return document.querySelector('[data-find]');
    }

    function findShown(root) {
        return Array.prototype.filter.call(root.querySelectorAll('[data-find-in]'), function (line) {
            return !line.hidden;
        }).map(function (line) {
            return line.querySelector('[role=option]');
        }).filter(Boolean);
    }

    function findActive(root) {
        return root.querySelector('[role=option].c-on');
    }

    function setFindActive(root, option) {
        root.querySelectorAll('[role=option].c-on').forEach(function (other) {
            if (other !== option) {
                other.classList.remove('c-on');
                other.setAttribute('aria-selected', 'false');
            }
        });

        var input = root.querySelector('[data-find-input]');
        if (!option) {
            if (input) {
                input.removeAttribute('aria-activedescendant');
            }

            return;
        }

        option.classList.add('c-on');
        option.setAttribute('aria-selected', 'true');
        if (input && option.id) {
            input.setAttribute('aria-activedescendant', option.id);
        }

        option.scrollIntoView({ block: 'nearest' });
    }

    function filterFind() {
        var root = findRoot();
        var input = root ? root.querySelector('[data-find-input]') : null;
        if (!input) {
            return;
        }

        var typed = input.value.trim();
        var words = typed ? typed.toLowerCase().split(/\s+/) : [];
        var groups = {};
        var any = false;
        root.querySelectorAll('[data-find-in]').forEach(function (line) {
            var option = line.querySelector('[role=option]');
            var text = option ? option.getAttribute('data-find-words') || '' : '';
            var match = words.every(function (word) { return text.indexOf(word) >= 0; });
            if (line.hidden === match) {
                line.hidden = !match;
            }

            if (match) {
                groups[line.getAttribute('data-find-in')] = true;
                any = true;
            }
        });

        root.querySelectorAll('[data-find-group]').forEach(function (heading) {
            var show = groups[heading.getAttribute('data-find-group')] === true;
            if (heading.hidden === show) {
                heading.hidden = !show;
            }
        });

        var list = root.querySelector('[data-find-list]');
        if (list && list.hidden === any) {
            list.hidden = !any;
        }

        var none = root.querySelector('[data-find-none]');
        if (none) {
            var said = none.querySelector('[data-find-typed]');
            var quoted = '“' + typed + '”';
            if (said && said.textContent !== quoted) {
                said.textContent = quoted;
            }

            if (none.hidden !== any) {
                none.hidden = any;
            }
        }

        input.setAttribute('aria-expanded', any ? 'true' : 'false');
        var active = findActive(root);
        if (!active || active.closest('[data-find-in]').hidden) {
            setFindActive(root, findShown(root)[0] || null);
        }
    }

    function openFind(opener) {
        var root = findRoot();
        if (!root || findIsOpen || openDialog()) {
            return;
        }

        var back = activityIsOpen ? activityOpener : opener || document.activeElement;
        closeActivity(false);
        findIsOpen = true;
        findOpener = back;
        root.classList.add('c-open');
        var input = root.querySelector('[data-find-input]');
        if (input) {
            input.value = '';
            filterFind();
            input.focus();
        }
    }

    function closeFind(restoreFocus) {
        if (!findIsOpen) {
            return;
        }

        findIsOpen = false;
        var root = findRoot();
        if (root) {
            root.classList.remove('c-open');
            setFindActive(root, null);
        }

        var opener = findOpener;
        findOpener = null;
        leaveLayer(root, restoreFocus ? opener : null, null);
    }

    function toggleFind(event) {
        if (openDialog()) {
            return; // a dialog holds the keyboard
        }

        event.preventDefault();
        if (findIsOpen) {
            closeFind(true);
        } else {
            openFind(document.activeElement);
        }
    }

    // Keys while Find is open. True when the key was Find's.
    function findKey(event) {
        var root = findRoot();
        if (!root) {
            return false;
        }

        var key = event.key;
        if (key === 'ArrowDown' || key === 'ArrowUp') {
            var shown = findShown(root);
            if (shown.length > 0) {
                var index = shown.indexOf(findActive(root));
                var next = key === 'ArrowDown' ? (index + 1) % shown.length : (index - 1 + shown.length) % shown.length;
                setFindActive(root, shown[next]);
            }

            event.preventDefault();
            return true;
        }

        if (key === 'Enter' && event.target instanceof Element && event.target.matches('[data-find-input]')) {
            var active = findActive(root);
            event.preventDefault();
            if (active) {
                active.click(); // a real link: Blazor follows it, and the click below closes Find
            }

            return true;
        }

        if (key === 'Tab') {
            keepTabInside(root, event);
            return true;
        }

        return false;
    }

    document.addEventListener('input', function (event) {
        if (event.target instanceof Element && event.target.matches('[data-find-input]')) {
            filterFind();
        }
    });

    // Blazor replaces a component's first markup when its circuit starts, and adds lines as the fleet changes: put the
    // open state back and filter the new lines.
    function syncLayers() {
        if (activityIsOpen) {
            var panel = activityPanel();
            if (panel && !panel.classList.contains('c-open')) {
                showActivity(true);
            }
        }

        if (findIsOpen) {
            var root = findRoot();
            if (root) {
                if (!root.classList.contains('c-open')) {
                    root.classList.add('c-open');
                    var input = root.querySelector('[data-find-input]');
                    if (input) {
                        input.focus();
                    }
                }

                filterFind();
            }
        }
    }

    document.addEventListener('click', function (event) {
        var target = event.target instanceof Element ? event.target : null;
        if (!target) {
            return;
        }

        // A link that carries a hook only opens the layer; its href is for a browser without this script.
        var opensFind = target.closest('[data-find-open]');
        if (opensFind) {
            event.preventDefault();
            openFind(opensFind);
            return;
        }

        var opensActivity = target.closest('[data-activity-open]');
        if (opensActivity) {
            event.preventDefault();
            if (activityIsOpen) {
                closeActivity(true);
            } else {
                openActivity(opensActivity);
            }

            return;
        }

        if (target.closest('[data-activity-close]') || target.closest('[data-activity-scrim]')) {
            closeActivity(true);
            return;
        }

        if (activityIsOpen && target.closest('[data-activity] a[href]')) {
            closeActivity(false); // the link is followed; the panel does not stay over the page it opens
            return;
        }

        var find = findIsOpen ? findRoot() : null;
        if (find && (target === find || target.closest('[data-find] a[href]'))) {
            closeFind(target === find);
        }
    });

    // ---- Keyboard shortcuts (listed by Layout/ShortcutsDialog.razor from Layout/Shortcuts.cs) ----
    var pendingG = 0;

    function shortcutsDialog() {
        return document.getElementById('shortcuts-dialog');
    }

    function openShortcuts() {
        var dialog = shortcutsDialog();
        if (dialog && !dialog.open && typeof dialog.showModal === 'function') {
            closeFind(true);
            closeActivity(true);
            dialog.showModal();
        }
    }

    function closeShortcuts() {
        var dialog = shortcutsDialog();
        if (dialog && dialog.open) {
            dialog.close();
        }
    }

    // Where a listed key leads: the data-href the server wrote beside it, or null. An older key that still works is
    // the data-alias of the key that replaced it ("g d" for "g o").
    function hrefOf(id) {
        var dialog = shortcutsDialog();
        if (!dialog) {
            return null;
        }

        var rows = dialog.querySelectorAll('[data-key]');
        for (var i = 0; i < rows.length; i++) {
            if (rows[i].getAttribute('data-key') === id || rows[i].getAttribute('data-alias') === id) {
                return rows[i].getAttribute('data-href');
            }
        }

        return null;
    }

    function goToKey(event, id) {
        var href = hrefOf(id);
        if (href !== null) {
            event.preventDefault();
            go(href);
        }
    }

    function startGo() {
        pendingG = Date.now();
    }

    function toggleShortcuts(event) {
        var dialog = shortcutsDialog();
        var other = openDialog();
        if ((other && other !== dialog) || activityIsOpen) {
            return;
        }

        event.preventDefault();
        if (dialog && dialog.open) {
            closeShortcuts();
        } else {
            openShortcuts();
        }
    }

    // Esc closes the layer on top. A <dialog> closes itself and the tour has its own key (js/tour.js).
    function closeTopLayer(event) {
        if (openDialog()) {
            return;
        }

        if (findIsOpen) {
            event.preventDefault();
            closeFind(true);
        } else if (activityIsOpen) {
            event.preventDefault();
            closeActivity(true);
        }
    }

    // "/": the page's filter where it has one, else Find.
    function focusFilterOrFind(event) {
        var filters = Array.prototype.filter.call(document.querySelectorAll('[data-shortcut-filter]'), visible);
        event.preventDefault();
        if (filters.length > 0) {
            filters[0].focus();
            if (typeof filters[0].select === 'function') {
                filters[0].select();
            }
        } else {
            openFind(document.activeElement);
        }
    }

    // b / t: on a model's pages, press the page's own Run benchmark / Start tuning button (which opens its
    // confirmation dialog); from another page of the same model, open its Benchmark / Tune page first. The address
    // is written beside the key only on a model's pages.
    function modelShortcut(event, id) {
        var button = document.querySelector('[data-shortcut="' + (id === 'b' ? 'benchmark' : 'tune') + '"]');
        if (visible(button)) {
            event.preventDefault();
            if (!button.disabled) {
                button.click();
            } else {
                // A button that is off takes no focus. Show it, and move to the reason written beside it
                // (aria-describedby), so a screen reader says why the key did nothing.
                var why = document.getElementById(button.getAttribute('aria-describedby') || '');
                button.scrollIntoView({ block: 'center' });
                if (why) {
                    why.setAttribute('tabindex', '-1');
                    why.focus({ preventScroll: true });
                }
            }

            return;
        }

        goToKey(event, id);
    }

    // n: a new chat. On the Playground it presses the page's own New chat button, and asks first when the
    // conversation has messages (#newchat-dialog); from another page it opens the Playground. A button that asks by
    // itself says so with data-shortcut-asks and is pressed without a second question.
    function chatIsOpen() {
        return !!document.querySelector('[data-chat-open], #chat-conversation .msg');
    }

    function newChatButton() {
        var button = document.querySelector('[data-shortcut="new-chat"]');
        return visible(button) && !button.disabled ? button : null;
    }

    function newChat(event, id) {
        var button = newChatButton();
        if (!button) {
            goToKey(event, id);
            return;
        }

        event.preventDefault();
        var ask = document.getElementById('newchat-dialog');
        if (chatIsOpen() && !button.hasAttribute('data-shortcut-asks') && ask && typeof ask.showModal === 'function') {
            ask.returnValue = '';
            ask.showModal();
        } else {
            button.click();
        }
    }

    // "close" does not bubble, so it is caught on the way down.
    document.addEventListener('close', function (event) {
        var dialog = event.target;
        if (dialog instanceof Element && dialog.id === 'newchat-dialog' && dialog.returnValue === 'confirm') {
            var button = newChatButton();
            if (button) {
                button.click();
            }
        }
    }, true);

    // Every key of the shortcuts list and what handles it. The ids are the list's data-key values; "g" stands for
    // all "g, then a letter" keys, whose addresses are in the list. ShortcutsTests compares this table with the list.
    var SHORTCUTS = {
        'g': startGo,
        'ctrl+k': toggleFind,
        'a': goToKey,
        'n': newChat,
        '.': toggleActivity,
        '?': toggleShortcuts,
        'esc': closeTopLayer,
        '/': focusFilterOrFind,
        'arrows': rovingTabs,
        'b': modelShortcut,
        't': modelShortcut
    };

    // Capture phase: the tab row moves before Blazor hears the key.
    document.addEventListener('keydown', SHORTCUTS.arrows, true);

    function shortcutId(event) {
        var key = event.key;
        if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && (key === 'k' || key === 'K')) {
            return 'ctrl+k';
        }

        if (event.ctrlKey || event.metaKey || event.altKey) {
            return null;
        }

        if (key === 'Escape') {
            return 'esc';
        }

        return key.length === 1 ? key : null;
    }

    document.addEventListener('click', function (event) {
        var target = event.target instanceof Element ? event.target : null;
        if (!target) {
            return;
        }

        if (target.closest('[data-shortcuts-open]')) {
            openShortcuts();
        } else if (target.closest('[data-shortcuts-close]')) {
            closeShortcuts();
        } else if (target === shortcutsDialog()) {
            // A click on the backdrop (the dialog element itself, outside its content) closes it.
            closeShortcuts();
        }
    });

    document.addEventListener('keydown', function (event) {
        if (event.defaultPrevented || event.isComposing) {
            return;
        }

        var id = shortcutId(event);

        // Find opens from anywhere, also while typing in a field; Esc closes the layer on top.
        if (id === 'ctrl+k' || id === 'esc') {
            pendingG = 0;
            SHORTCUTS[id](event, id);
            return;
        }

        if (findIsOpen) {
            findKey(event);
            return;
        }

        if (activityIsOpen && event.key === 'Tab' && !openDialog()) {
            keepTabInside(activityPanel(), event);
            return;
        }

        if (id === null || isTyping(event.target)) {
            pendingG = 0;
            return;
        }

        if (id === '?' || (id === '.' && activityIsOpen)) {
            pendingG = 0;
            SHORTCUTS[id](event, id);
            return;
        }

        // Nothing else while a dialog or the panel is open (the confirm dialogs keep their own keyboard).
        if (openDialog() || activityIsOpen) {
            pendingG = 0;
            return;
        }

        if (pendingG && Date.now() - pendingG < 1500) {
            pendingG = 0;
            if (/^[a-z]$/i.test(id)) {
                goToKey(event, 'g ' + id.toLowerCase());
            }

            return;
        }

        pendingG = 0;
        if (Object.prototype.hasOwnProperty.call(SHORTCUTS, id)) {
            SHORTCUTS[id](event, id);
        }
    });

    // Keep "system" users in step when the OS theme flips and nothing is stored.
    if (window.matchMedia) {
        var query = window.matchMedia('(prefers-color-scheme: light)');
        var onChange = function () {
            if (!storedTheme()) {
                applyTheme(preferredTheme());
            }
        };

        if (typeof query.addEventListener === 'function') {
            query.addEventListener('change', onChange);
        }
    }
})();
