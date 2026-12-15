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
