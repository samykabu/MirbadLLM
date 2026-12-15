// Model settings: "Go to field" of the save bar. The tab is already open (Blazor rendered it); this moves the focus to
// the field, or to the first control inside a group (GPUs, a section), and brings it into view.
export function focusField(id) {
    const target = document.getElementById(id) || document.querySelector(`[data-testid="${CSS.escape(id)}"]`);
    if (!target) {
        return;
    }

    const control = target.matches('input, select, textarea, button, [tabindex]')
        ? target
        : target.querySelector('input:not([type=hidden]):not([disabled]), select:not([disabled]), textarea:not([disabled]), button:not([disabled])');
    (control || target).scrollIntoView({ block: 'center' });
    (control || target).focus({ preventScroll: true });
}

// Settings asks before leaving with a change (LeaveGuard), but a text field tells Blazor only on "change", which Back
// or Forward in the browser never fires. Typing in a text field of the Settings form commits it at once instead.
// Number fields keep "change": committing "40." would write "40" back while the user still types.
let committing = false;
export function commitOnInput() {
    if (committing) {
        return;
    }

    committing = true;
    document.addEventListener('input', e => {
        const el = e.target;
        if (el instanceof HTMLElement && el.form?.matches('form.c-ms-form')
            && el.matches('textarea, input[type=text], input[type=search], input[type=url], input:not([type])')) {
            el.dispatchEvent(new Event('change', { bubbles: true }));
        }
    });
}
