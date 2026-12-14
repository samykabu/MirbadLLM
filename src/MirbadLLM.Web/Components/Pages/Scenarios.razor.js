// Scenarios: while the form has unsaved changes, a link of the console's bars loads its page in full instead of by
// enhanced navigation, so the browser asks before the page goes (the beforeunload question NavigationLock sets).
// Enhanced navigation does not pass through NavigationLock; data-enhance-nav="false" on an ancestor turns it off.
export function holdLinks(on) {
    if (on) {
        document.body.setAttribute('data-enhance-nav', 'false');
    } else if (document.body.getAttribute('data-enhance-nav') === 'false') {
        document.body.removeAttribute('data-enhance-nav');
    }
}
