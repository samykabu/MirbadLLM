// The log pane of the Logs page (Logs.razor): where the view stands. The page asks after each render that changed
// the lines; a scroll by hand is told to the page only when "at the end" changes, so reading costs no round trips.
const slack = 4; // px: a pane a fraction of a line above its end still counts as at the end

function atEnd(pane) {
    return pane.scrollHeight - pane.scrollTop - pane.clientHeight <= slack;
}

// What the page was last told, kept on the pane so the scroll listener and the page's own calls agree.
function read(pane) {
    const now = atEnd(pane);
    pane.dataset.logAtEnd = now ? '1' : '0';
    return now;
}

// Follows when asked to, then says whether the view is at its end.
export function sync(pane, follow) {
    if (!pane) {
        return true;
    }

    if (follow) {
        pane.scrollTop = pane.scrollHeight;
    }

    return read(pane);
}

export function watch(pane, dotnet) {
    if (!pane || pane.dataset.logWatched) {
        return;
    }

    pane.dataset.logWatched = '1';
    pane.addEventListener('scroll', () => {
        const before = pane.dataset.logAtEnd;
        const now = read(pane);
        if (before !== pane.dataset.logAtEnd) {
            dotnet.invokeMethodAsync('OnAtEnd', now).catch(() => { /* the circuit is gone */ });
        }
    }, { passive: true });
}

// Brings the match the page marked as the current one into view, then says whether the view is at its end.
export function showMatch(pane) {
    if (!pane) {
        return true;
    }

    pane.querySelector('mark[aria-current="true"]')?.scrollIntoView({ block: 'center' });
    return read(pane);
}
