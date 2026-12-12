// What Sign in, Admin profile and the Error page need from the browser (redesign changes.md 1.33 to 1.38). Sign in
// and Error are rendered statically and Admin profile's form is too, so nothing here waits for a circuit.
//
//   [data-countdown="48"]     the seconds left of a pause, counted down in the element's text; at zero the browser
//                             opens the address in [data-countdown-then] (the same page without the pause)
//   [data-copy="text"]        copies the text; the outcome is written into the [role=status] element right after it
//   [data-password-form]      Admin profile's form. The two new-password fields are compared while they are typed,
//                             before anything is sent. [data-password-ask] is its button: Enter in a field presses
//                             it. The button's component calls mirbadAuth.check() and mirbadAuth.send().
//   commandfor, command       the dialog buttons of Sign in, for a browser without invoker commands
//
// The passwords never leave the form: the checks read them here, and only "all good" or not goes to the server
// before the form itself is sent.
(function () {
    'use strict';

    // ---- The time left of a pause ----
    // Counted from the moment the element is first seen, on the browser's own steady clock: the server sends the
    // seconds left, never a time of day, so a browser clock that is wrong changes nothing.
    var ends = new WeakMap();

    function tick() {
        document.querySelectorAll('[data-countdown]').forEach(function (el) {
            if (!ends.has(el)) {
                ends.set(el, performance.now() + Number(el.getAttribute('data-countdown')) * 1000);
            }

            var left = Math.ceil((ends.get(el) - performance.now()) / 1000);
            if (left > 0) {
                el.textContent = left + ' s';
                return;
            }

            var then = el.getAttribute('data-countdown-then');
            el.removeAttribute('data-countdown');
            if (then !== null) {
                window.location.replace(new URL(then, document.baseURI).href);
            }
        });
    }

    tick();
    window.setInterval(tick, 1000);

    // ---- Copy ----
    // The async Clipboard API exists only in secure contexts; the console is often served over plain HTTP on the
    // LAN, where a selected temporary textarea and execCommand('copy') still work during the click (interop.js does
    // the same for the interactive pages).
    function copy(text) {
        if (window.isSecureContext && navigator.clipboard && navigator.clipboard.writeText) {
            return navigator.clipboard.writeText(text).then(function () { return true; }, function () { return select(text); });
        }

        return Promise.resolve(select(text));
    }

    function select(text) {
        var previous = document.activeElement;
        var area = document.createElement('textarea');
        area.value = text;
        area.setAttribute('readonly', '');
        area.setAttribute('aria-hidden', 'true');
        area.style.cssText = 'position:fixed;top:0;left:0;width:1px;height:1px;padding:0;border:0;opacity:0;pointer-events:none;';
        (document.querySelector('dialog[open]') || document.body).appendChild(area);
        var ok = false;
        try {
            area.focus({ preventScroll: true });
            area.select();
            ok = document.execCommand('copy');
        } catch (e) {
            ok = false;
        }

        area.remove();
        if (previous instanceof HTMLElement) {
            previous.focus({ preventScroll: true });
        }

        return ok;
    }

    document.addEventListener('click', function (event) {
        var button = event.target instanceof Element ? event.target.closest('[data-copy]') : null;
        if (!button) {
            return;
        }

        copy(button.getAttribute('data-copy')).then(function (ok) {
            var said = button.nextElementSibling;
            if (said && said.getAttribute('role') === 'status') {
                said.textContent = ok ? 'Copied' : 'Not copied: select the text and copy it';
                said.classList.toggle('c-ok', ok);
                said.classList.toggle('c-bad', !ok);
            }
        });
    });

    // ---- Admin profile: the password form ----
    function say(form, name, text) {
        var input = form.elements.namedItem(name);
        var error = form.querySelector('[data-error-for="' + name + '"]');
        input.classList.toggle('c-is-invalid', !!text);
        if (text) {
            input.setAttribute('aria-invalid', 'true');
        } else {
            input.removeAttribute('aria-invalid');
        }

        error.hidden = !text;
        error.lastElementChild.textContent = text;
    }

    // all: the button was pressed, every rule is checked and the first field at fault gets the focus.
    // Otherwise a field was typed in: its own message goes, and the confirmation is compared with what is typed so
    // far (strict: with the whole new password, once the field is left).
    function check(form, all, edited, strict) {
        var current = form.elements.namedItem('current');
        var next = form.elements.namedItem('next');
        var confirm = form.elements.namedItem('confirm');
        var differs = all || strict ? confirm.value !== next.value : next.value.indexOf(confirm.value) !== 0;
        var faults = {
            current: !current.value ? 'Enter the current password.' : '',
            next: !next.value ? 'Enter a new password of 12 to 256 characters.'
                : next.value.length < 12 ? next.value.length + ' characters. Use at least 12.'
                : next.value === current.value ? 'The same as the current password you entered. Choose a different one.' : '',
            confirm: (all || confirm.value) && differs ? 'Does not match the new password.' : ''
        };
        if (!all) {
            if (edited && edited !== 'confirm') {
                say(form, edited, '');
            }

            say(form, 'confirm', faults.confirm);
            return !faults.confirm;
        }

        var first = null;
        ['current', 'next', 'confirm'].forEach(function (name) {
            say(form, name, faults[name]);
            if (faults[name] && !first) {
                first = form.elements.namedItem(name);
            }
        });
        if (first) {
            first.focus();
        }

        return !first;
    }

    function passwordForm(target) {
        return target instanceof HTMLInputElement ? target.closest('[data-password-form]') : null;
    }

    document.addEventListener('input', function (event) {
        var form = passwordForm(event.target);
        if (form) {
            check(form, false, event.target.name, false);
        }
    });

    document.addEventListener('focusout', function (event) {
        var form = passwordForm(event.target);
        if (form && (event.target.name === 'confirm' || event.target.name === 'next') && form.elements.namedItem('confirm').value) {
            check(form, false, null, true);
        }
    });

    // The form has no submit button of its own (the change asks first), so Enter in a field presses the button.
    document.addEventListener('keydown', function (event) {
        if (event.key !== 'Enter' || !passwordForm(event.target)) {
            return;
        }

        var ask = document.querySelector('[data-password-ask]:not([disabled])');
        if (ask) {
            event.preventDefault();
            ask.click();
        }
    });

    window.mirbadAuth = {
        // True when the form may be sent. Otherwise each field at fault says why and the first one has the focus.
        check: function () {
            var form = document.querySelector('[data-password-form]');
            return !!form && check(form, true, null, true);
        },
        // Sends the form as an ordinary POST: the answer signs every session out, which needs a full page load.
        send: function () {
            document.querySelector('[data-password-form]').submit();
        }
    };

    // ---- Dialog buttons without invoker commands ----
    if (!('commandForElement' in HTMLButtonElement.prototype)) {
        document.addEventListener('click', function (event) {
            var button = event.target instanceof Element ? event.target.closest('button[commandfor]') : null;
            var dialog = button ? document.getElementById(button.getAttribute('commandfor')) : null;
            if (!(dialog instanceof HTMLDialogElement)) {
                return;
            }

            if (button.getAttribute('command') === 'show-modal') {
                dialog.showModal();
            } else {
                dialog.close();
            }
        });
    }
})();
